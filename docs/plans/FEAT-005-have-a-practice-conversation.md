# Implementation Plan: Have a Practice Conversation

**Spec:** `docs/specs/005-have-a-practice-conversation.md`
**Created:** 2026-08-20
**Status:** Draft

## Summary

Add a back-and-forth chat loop to an active practice session: the user sends a
text message, the backend generates one in-character persona reply via Claude (Foundry),
and the full conversation is rendered chronologically. The persona can end the conversation
naturally (a goodbye), which — together with a manual "end session" action — transitions the
session to `completed`, after which the log becomes read-only. Natural-end detection is done in
the **same LLM call** that produces the reply: the model returns a small JSON object
`{ "antwoord": string, "beeindigt": boolean }` (prompted-JSON, exactly like persona generation
in ADR-002), so no second classifier call is needed. All infrastructure from spec 002 —
`LlmRetry`, the conditional Foundry/stub DI split, the `WebApplicationFactory` + fake-generator
test harness — is reused verbatim, with a new `IReplyGenerator` seam mirroring `IPersonaGenerator`.

## Key Design Decisions

1. **Natural-end detection rides on the reply call (resolves spec Open Question #2).**
   One `POST /messages` triggers exactly one LLM call returning `{ antwoord, beeindigt }`. The
   reply text is added to the log first, then if `beeindigt == true` the session is completed
   with `endedBy = persona` — this is precisely EC-4 ("goodbye is the last visible message, then
   the session ends"). A single call (vs. reply-then-separate-classify) halves latency/cost and
   is simpler to make transactional. This warrants a new **ADR-003** (see Open Decisions).

2. **Reuse the prompted-JSON pattern from ADR-002, do not invent structured output.** Foundry's
   beta structured-output/tool-use is unreliable (per `llm.md`); we ask Claude in the prompt for
   one JSON object and parse/validate with `System.Text.Json`. A parse/validation failure feeds the
   same `LlmRetry` path as a transport failure — identical to persona generation.

3. **`Message` is a real one-to-many child table, not a JSON column.** Unlike `Persona.RevealedTraits`
   (a serialized set on a single row), messages grow unbounded and must be ordered by `sentAt`, so
   they get their own `Messages` table with an FK `SessionId`. This is also what stories 012–014
   (history) will query directly.

4. **The `/messages` endpoint is a single transactional unit; nothing persists on failure.** The
   user message + persona reply are built in memory and committed with one `SaveChanges` only after
   the reply succeeds. If generation fails after retries, `SaveChanges` is never called — the session
   stays exactly as it was (Active, no orphaned user message), the endpoint returns `502`, and the
   frontend keeps the typed message in a local "failed to send" state with a manual retry button.
   This mirrors spec 002's "leave the entity in its pre-call state" rule (EC-2 for both specs).

5. **New `IReplyGenerator` seam, structurally identical to `IPersonaGenerator`.** Endpoints depend
   on the interface, never the SDK. `FoundryReplyGenerator` (real) + `StubReplyGenerator` (no-key
   fallback) are registered conditionally in `Program.cs` on the same `Foundry:ApiKey` check.
   Integration tests swap in a configurable `FakeReplyGenerator`. Real Foundry is never hit in tests.

6. **The stub ends the conversation on a goodbye keyword — deterministically drivable in E2E.**
   `StubReplyGenerator` returns a canned in-character reply and sets `beeindigt = true` when the
   user's message contains a Dutch farewell ("dag", "doei", "tot ziens", "tot later"). This lets the
   credential-free E2E run exercise SC-005 (persona natural end) deterministically, exactly as the
   persona stub keeps spec 002 runnable without a key.

7. **Manual end is a separate idempotent endpoint (`POST /end`).** Ending is not an LLM operation,
   so it is fast and key-free; calling it on an already-completed session returns `200` with the
   current state (never reverts — terminal-state invariant).

8. **Model unchanged: `claude-sonnet-5` via `Foundry:Model` config.** ADR-001 already covers
   conversation; Sonnet's in-character nuance is exactly what FR-002 needs. Model stays config-driven,
   never hardcoded. No `appsettings` change required.

9. **Chat lives on the existing session page as an isolated child component.** Route `oefensessie/:id`
   (`SessionStartedComponent`) already loads context + persona and owns "generating/ready/error"
   states. A new standalone `ConversationComponent` is embedded once the session is `ready`; it owns
   the message list, composer, send/end actions and its own API calls, so the chat loop is unit-testable
   in isolation without re-driving persona/context loading. The spec-002 persona-hint UI is untouched.

10. **Coaching nudges (spec 009) are explicitly out of scope and need no hooks now.** Per spec 005
    §1.3, nudges/hints on what to say belong to stories 009–011. The seams 009 will need already exist
    after this slice — persisted `Message` history and the `IReplyGenerator` call site — so no extra
    scaffolding is added speculatively.

## Implementation Steps

### Phase 1: Database & Backend Model

1. **`Domain/Message.cs` (new)** — EF-mapped entity mirroring `Persona`'s style
   (private ctor, app-generated `Id` with `ValueGeneratedNever`, static factory):
   - `enum MessageSender { User, Persona }`.
   - Properties: `Guid Id`, `Guid SessionId`, `MessageSender Sender`, `string Content`,
     `DateTimeOffset SentAt`.
   - `static Message Create(Guid sessionId, MessageSender sender, string content)` — throws a
     `MessageValidationException` on empty/whitespace content; stamps `SentAt = DateTimeOffset.UtcNow`.

2. **`Domain/PracticeSession.cs` (modify)** — extend, do not rebuild:
   - Add `enum SessionEndedBy { User, Persona }` (top of file, next to `SessionStatus`).
   - Add properties: `SessionEndedBy? EndedBy`, `DateTimeOffset? EndedAt`, and a backing
     `List<Message> _messages = new()` exposed as `IReadOnlyList<Message> Messages` ordered by `SentAt`.
   - `AddUserMessage(string content)`: guard `Status == Active` (throw `InvalidSessionTransitionException`
     otherwise — this backs SC-007); append `Message.Create(Id, User, content)`; return it.
   - `AddPersonaMessage(string content)`: append `Message.Create(Id, Persona, content)`; return it.
     (No status guard — always called immediately after a validated user turn, before completion.)
   - `EndByUser()` / `EndByPersona()`: guard `Status == Active`; set `Status = Completed`,
     `EndedBy`, and `EndedAt = DateTimeOffset.UtcNow` **together** (invariant §5.4); make
     re-entry a no-op-safe throw. Terminal: never revert.

3. **`Data/IceBreakerDbContext.cs` (modify)**:
   - Add `public DbSet<Message> Messages => Set<Message>();`.
   - In the `PracticeSession` builder, map the one-to-many:
     `entity.HasMany(s => s.Messages).WithOne().HasForeignKey(m => m.SessionId).OnDelete(DeleteBehavior.Cascade);`
     and configure the `Messages` backing field access
     (`entity.Navigation(s => s.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);`).
   - Map `EndedBy` with a nullable string value converter (reuse the `.ToString().ToLowerInvariant()` /
     `Enum.Parse` pattern already used for `Status`/`AgeRange`); `EndedAt` as a plain nullable column.
   - Add a `Message` entity block: `ToTable("Messages")`, `HasKey(m => m.Id)`,
     `Property(m => m.Id).ValueGeneratedNever()` (same fixup reason documented on `Persona.Id`),
     `Sender` via string converter, `Content` required, `SentAt` required,
     `HasIndex(m => new { m.SessionId, m.SentAt })` for ordered retrieval.

4. **New EF migration `AddMessagesAndSessionEnd`** — generate with
   `dotnet ef migrations add AddMessagesAndSessionEnd --project backend/IceBreaker.Api`. It must
   create the `Messages` table and add nullable `EndedBy`/`EndedAt` columns to `PracticeSessions`.
   Commit the generated `*.cs`, `*.Designer.cs`, and the updated `IceBreakerDbContextModelSnapshot.cs`.
   Applied automatically on startup via the existing `db.Database.Migrate()`. Backwards compatible:
   existing sessions get `NULL` end fields and an empty message list.

5. **`Repositories/EfSessionRepository.cs` (modify)** — add
   `.Include(s => s.Messages)` to `FindByIdAsync` alongside the existing `.Include(s => s.Persona)`,
   so the endpoints and the read-only reload (SC-006) get the full ordered log. No interface change.

### Phase 2: API Layer

6. **`Llm/IReplyGenerator.cs` (new)** — mirrors `IPersonaGenerator` (single attempt, retry is the
   caller's job):
   `Task<GeneratedReply> GenerateAsync(Persona persona, IReadOnlyList<Message> history, string userMessage, CancellationToken ct = default)`.
   Add `public record GeneratedReply(string Content, bool EndsConversation);`.

7. **`Llm/ReplyPromptBuilder.cs` (new, pure/no-I/O)** — builds the Dutch instruction/system text from
   `Persona.SystemPromptSeed` (+ name, mood, energy for grounding). Instruction: reply in character in
   one short conversational turn, and respond **only** with one JSON object
   `{ "antwoord": string, "beeindigt": boolean }`, where `beeindigt` is `true` only when this reply is a
   natural goodbye/close. Expose a helper that maps `history` to alternating role turns
   (user → `"user"`, persona → `"assistant"`). Unit-tested with no network.

8. **`Llm/ReplyJson.cs` (new, pure/no-I/O)** — parse+validate the model's JSON via `System.Text.Json`,
   reusing the `ExtractJsonObject` "first `{` … last `}`" tolerance from `PersonaJson`. Require a
   non-empty `antwoord` string and a boolean `beeindigt` (default `false` if absent). Throw a
   `ReplyValidationException` on invalid output so it feeds the same retry path. Returns `GeneratedReply`.

9. **`Llm/FoundryReplyGenerator.cs` (new)** — same shape as `FoundryPersonaGenerator`: construct
   `AnthropicFoundryClient` from `FoundryOptions`, build the prompt via `ReplyPromptBuilder`, call
   `client.Messages.Create` with `Model = _options.Model`, the persona instruction as `System`, and the
   mapped history + new user turn as `Messages`, then `ReplyJson.Parse(text)`. Confirm the `System`
   property / assistant role names against the compiler + package (do **not** hand-fabricate — same
   caution as `llm.md`).

10. **`Llm/StubReplyGenerator.cs` (new)** — deterministic, no network. Returns a short canned
    in-character reply that references the persona name; sets `EndsConversation = true` when the user
    message (lowercased) contains any of `dag`, `doei`, `tot ziens`, `tot later`. Keeps dev/CI/E2E
    runnable and makes SC-005 deterministic without a key.

11. **`Program.cs` (modify)** — register the reply generator with the **same** conditional check used
    for the persona generator: `FoundryReplyGenerator` when `Foundry:ApiKey` is non-empty, else
    `StubReplyGenerator` (both `AddScoped`).

12. **`Contracts/Contracts.cs` (modify)**:
    - `record SendMessageRequest(string? Content);`
    - `record MessageDto(string Sender, string Content, DateTimeOffset SentAt);`
    - Extend `SessionResponse` with `string? EndedBy`, `DateTimeOffset? EndedAt`, and
      `IReadOnlyList<MessageDto> Messages`. Both `/messages` and `/end` return this same shape so the
      frontend re-renders the whole session from one object (new user + persona messages both appear).

13. **`Endpoints/SessionEndpoints.cs` (modify)** — two new routes in the existing `/api/sessions` group,
    plus extend the `ToResponse` mapper to include messages + end fields:
    - **`POST /{id:guid}/messages`** (inject `ISessionRepository`, `IReplyGenerator`,
      `IOptions<FoundryOptions>`):
      - `404` if session not found.
      - `400 ErrorResponse("MESSAGE_REQUIRED")` if `Content` null/whitespace (server-side backstop for EC-3).
      - `409 ErrorResponse("SESSION_NOT_ACTIVE")` if `Status != Active` (covers not-started and
        already-completed → backs SC-007 / EC-4 terminal rule).
      - Build the user message in-memory (`session.AddUserMessage`), then
        `var reply = await LlmRetry.ExecuteAsync(ct => generator.GenerateAsync(session.Persona!, session.Messages, content, ct), foundryOptions.Value.MaxGenerationAttempts, ct);`
      - On success: `session.AddPersonaMessage(reply.Content)`; if `reply.EndsConversation`
        `session.EndByPersona()`; **then** `await repository.UpdateAsync(...)` (single SaveChanges).
        Return `200` + `ToResponse(session)`.
      - On exception from the retry: return `502 ErrorResponse("REPLY_GENERATION_FAILED")` **without**
        calling `UpdateAsync` — nothing persists, session stays Active (EC-2). Build the user message
        only in memory before the try so the un-saved change is discarded with the request scope.
    - **`POST /{id:guid}/end`** (inject `ISessionRepository`):
      - `404` if not found. If already `Completed`, return `200` + current `ToResponse` (idempotent).
      - Else `session.EndByUser()`, `UpdateAsync`, return `200` + `ToResponse`.
    - Extend `ToResponse` to serialize `session.EndedBy?.ToString().ToLowerInvariant()`, `EndedAt`, and
      `session.Messages` (already ordered) → `MessageDto` list.

### Phase 3: Frontend

14. **`models/practice-session.ts` (modify)** — add `endedBy?: string`, `endedAt?: string`,
    `messages: Message[]` to `PracticeSession`. Add `models/message.ts` (new):
    `export interface Message { sender: 'user' | 'persona'; content: string; sentAt: string; }`.

15. **`services/session-api.service.ts` (modify)** — add
    `sendMessage(id, content): Observable<PracticeSession>` → `POST /api/sessions/{id}/messages`
    body `{ content }`, and `endSession(id): Observable<PracticeSession>` → `POST /api/sessions/{id}/end`.

16. **`pages/session-started/conversation/conversation.component.ts` (new, standalone)** — owns the
    chat loop, embedded by the session page:
    - Inputs: `sessionId` (string), `initialMessages` (Message[]), `initialStatus` (string).
    - Signals: `messages`, `status`, `draft` (composer text), `sendPending`, `failedContent`
      (the message that failed to send, for EC-2 retry).
    - `send()`: client-side guard — ignore empty/whitespace `draft` (EC-3, nothing added). Set
      `sendPending`; call `sessionApi.sendMessage`; on success replace `messages`+`status` from the
      returned session and clear `draft`/`failedContent`; on error set `failedContent = draft` (keep it
      visible with a "opnieuw versturen" button) and clear `sendPending`.
    - `retryFailed()`: re-runs `send()` with `failedContent`.
    - `end()`: call `sessionApi.endSession`; update `status`+`messages` from the result.
    - Derived: composer is disabled/hidden when `status() === 'completed'`; show the "sessie beëindigd"
      notice and keep the full log visible read-only (FR-006 / SC-006).
    - Template: chronological message list (`.message--user` / `.message--persona` classes for E2E and
      styling), a composer (`<textarea>` + "Versturen" button + "Sessie beëindigen" button), the failed
      state, and the ended notice.

17. **`pages/session-started/session-started.component.ts` + `.html` (modify)** — once `status() === 'ready'`,
    render `<app-conversation [sessionId]="sessionId" [initialMessages]="session.messages"
    [initialStatus]="session.status">` below the persona block. Capture the full session object from
    `startSession` (currently only `persona` is stored) so `messages`/`status` are available. The
    persona-hint UI is unchanged.

18. **`i18n/nl.ts` (modify)** — add a `conversation` section: `composerPlaceholder` ("Typ je bericht…"),
    `sendButton` ("Versturen"), `endButton` ("Sessie beëindigen"), `endedNotice`
    ("De sessie is beëindigd. Je kunt geen nieuwe berichten meer versturen."), `sendFailed`
    ("Versturen mislukt."), `retryButton` ("Opnieuw versturen"), `emptyConversation`
    ("Stuur het eerste bericht om het gesprek te starten.").

### Phase 4: Tests

19. **Backend domain unit tests** — `PracticeSessionTests.cs` (extend) and new `MessageTests.cs`:
    - `AddUserMessage` throws when not Active; appends with `Sender.User`.
    - `EndByUser`/`EndByPersona` set `Status/EndedBy/EndedAt` together; second call throws (terminal).
    - `Message.Create` rejects empty content; stamps `SentAt`.

20. **`Llm/ReplyJson` + `ReplyPromptBuilder` unit tests (new `ReplyJsonTests.cs`)** — mirror
    `PersonaJsonTests`: valid `{antwoord,beeindigt}`; JSON wrapped in prose (extraction); missing/empty
    `antwoord` throws; absent `beeindigt` defaults `false`; invalid JSON throws `ReplyValidationException`.

21. **`FakeReplyGenerator.cs` (new test double)** — mirror `FakePersonaGenerator`: `FailuresBeforeSuccess`,
    `AlwaysFails`, `EndsConversation` flag, `CallCount`, configurable reply text. Add
    `ReplyGeneratorOverride` to `IceBreakerApiFactory.cs` and wire the `RemoveAll<IReplyGenerator>()`
    swap next to the existing persona override.

22. **`ConversationEndpointsTests.cs` (new integration tests)** — using the factory + fake generator,
    one test per acceptance scenario:
    - SC-001: `POST /messages` on an active session returns `200` with the user message appended.
    - SC-002/EC-4: with `EndsConversation=true`, response has the persona reply as the last message and
      `status == "completed"`, `endedBy == "persona"`.
    - SC-003/SC-006: `GET /{id}` after several exchanges returns messages in `sentAt` order, still after
      completion.
    - SC-004: `POST /end` → `status == "completed"`, `endedBy == "user"`; idempotent second call still `200`.
    - SC-007: `POST /messages` on a completed session → `409 SESSION_NOT_ACTIVE`; session unchanged.
    - EC-1: `FailuresBeforeSuccess = 2` → still `200`, `CallCount == 3`.
    - EC-2: `AlwaysFails = true` → `502 REPLY_GENERATION_FAILED`, and a subsequent `GET` shows **no**
      user message persisted and `status == "active"` (nothing committed).
    - EC-3 backstop: empty `content` → `400 MESSAGE_REQUIRED`.
    - `POST /messages` before `/start` (no persona / Draft) → `409 SESSION_NOT_ACTIVE`.

23. **Frontend unit test `conversation.component.spec.ts` (new)** — Jasmine/Karma + `HttpTestingController`,
    mirroring `session-api.service.spec.ts` style: sending posts to `/api/sessions/:id/messages` and
    renders both messages; empty draft sends no request (EC-3); a `502` leaves a failed state with a retry
    button that re-posts (EC-2); a `completed` response hides the composer and shows the ended notice
    (SC-006). Add `sendMessage`/`endSession` cases to `session-api.service.spec.ts`.

24. **E2E `e2e/tests/practice-conversation.spec.ts` (new)** — one test per `SC-*`, driven against the
    **stub** generator path (dev server may use real Foundry, so keep assertions tolerant):
    - SC-001/SC-003: start a session, send a message, assert the user message and a persona reply appear
      in order.
    - SC-004: click "Sessie beëindigen", assert composer is gone and the ended notice shows.
    - SC-005/EC-4: send a message containing "tot ziens", assert a final persona reply appears and the
      session shows the ended state (deterministic via the stub goodbye keyword).
    - SC-007: after ending, assert no composer/send affordance exists.
    - Use `{ timeout: 20_000 }` on reply-dependent assertions (real Claude latency) and assert on
      presence/roles/`.message--persona` count rather than exact reply text — same tolerance the
      spec-002 E2E tests use. Do **not** touch the known-flaky spec-002 hint-reveal tests.

## File Inventory

### New Files

- `backend/IceBreaker.Api/Domain/Message.cs` — `Message` entity + `MessageSender` enum + factory/validation.
- `backend/IceBreaker.Api/Data/Migrations/<timestamp>_AddMessagesAndSessionEnd.cs` (+ `.Designer.cs`) — EF migration.
- `backend/IceBreaker.Api/Llm/IReplyGenerator.cs` — reply generator seam + `GeneratedReply` record.
- `backend/IceBreaker.Api/Llm/ReplyPromptBuilder.cs` — pure Dutch conversation-prompt builder.
- `backend/IceBreaker.Api/Llm/ReplyJson.cs` — pure prompted-JSON parse/validate → `GeneratedReply`.
- `backend/IceBreaker.Api/Llm/FoundryReplyGenerator.cs` — real Claude-via-Foundry reply generator.
- `backend/IceBreaker.Api/Llm/StubReplyGenerator.cs` — deterministic no-key reply generator (goodbye-keyword end).
- `backend/IceBreaker.Api.Tests/FakeReplyGenerator.cs` — configurable test double.
- `backend/IceBreaker.Api.Tests/ConversationEndpointsTests.cs` — endpoint integration tests (SC-001–007, EC-1–4).
- `backend/IceBreaker.Api.Tests/ReplyJsonTests.cs` — reply parse/prompt unit tests.
- `backend/IceBreaker.Api.Tests/MessageTests.cs` — `Message` domain unit tests.
- `frontend/src/app/models/message.ts` — `Message` interface.
- `frontend/src/app/pages/session-started/conversation/conversation.component.ts` (+ `.html`, `.scss`, `.spec.ts`) — chat loop component.
- `e2e/tests/practice-conversation.spec.ts` — E2E scenarios for spec 005.
- `docs/architecture/adr/003-conversation-reply-and-natural-end.md` — new ADR (see Open Decisions).

### Modified Files

- `backend/IceBreaker.Api/Domain/PracticeSession.cs` — add `SessionEndedBy`, `EndedBy`/`EndedAt`, `Messages` nav, `AddUserMessage`/`AddPersonaMessage`/`EndByUser`/`EndByPersona`.
- `backend/IceBreaker.Api/Data/IceBreakerDbContext.cs` — `Messages` DbSet, one-to-many mapping, `EndedBy`/`EndedAt` columns, `Message` entity config.
- `backend/IceBreaker.Api/Repositories/EfSessionRepository.cs` — `.Include(s => s.Messages)` in `FindByIdAsync`.
- `backend/IceBreaker.Api/Contracts/Contracts.cs` — `SendMessageRequest`, `MessageDto`, extend `SessionResponse`.
- `backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs` — `POST /messages`, `POST /end`, extend `ToResponse`.
- `backend/IceBreaker.Api/Program.cs` — conditional `IReplyGenerator` registration.
- `backend/IceBreaker.Api.Tests/IceBreakerApiFactory.cs` — `ReplyGeneratorOverride` + DI swap.
- `backend/IceBreaker.Api.Tests/PracticeSessionTests.cs` — messaging/end transition tests.
- `frontend/src/app/models/practice-session.ts` — `messages`, `endedBy`, `endedAt`.
- `frontend/src/app/services/session-api.service.ts` (+ `.spec.ts`) — `sendMessage`, `endSession`.
- `frontend/src/app/pages/session-started/session-started.component.ts` + `.html` — embed `<app-conversation>`.
- `frontend/src/app/i18n/nl.ts` — `conversation` section.
- `docs/architecture/09-architecture-decisions.md` — add ADR-003 row to the decision log.
- `docs/architecture/08-concepts.md` — document the shared retry-twice pattern once (spec §9.2), referenced not duplicated.

## Testing Strategy

- **Domain layer:** pure xUnit tests on `PracticeSession`/`Message` transitions and invariants — no DB,
  no network. Assert the terminal-state and "endedBy+endedAt set together" invariants directly (Success
  Criteria SC-002/SC-003).
- **LLM parsing:** `ReplyJson`/`ReplyPromptBuilder` are pure and fully unit-tested (valid JSON, prose-wrapped
  JSON, missing/empty fields, `beeindigt` default) with zero network — same approach as `PersonaJsonTests`.
- **API layer:** `WebApplicationFactory` against a throwaway migrated SQLite DB, with `FakeReplyGenerator`
  swapped in (real Foundry never hit). Cover every SC and EC, especially EC-2's "nothing persisted on
  failure" by asserting a follow-up `GET` shows no user message and `status == "active"`, and EC-1's
  retry count via `CallCount == 3`.
- **Frontend:** Jasmine/Karma + `HttpTestingController` unit test for the conversation component (send,
  empty-guard, failed-retry, completed read-only) and service methods.
- **E2E:** Playwright, one test per SC, tolerant of real-model latency/variability (20s timeouts,
  role/class-based assertions, no exact reply text). The stub's goodbye keyword makes SC-005 deterministic.
  Leave the known-flaky spec-002 hint tests alone.
- **Edge cases to cover explicitly:** empty message (EC-3 client + server backstop), all-retries-fail
  (EC-2), goodbye-as-reply (EC-4), send-after-completed (SC-007), send-before-start (409).

## Migration Notes

- The `AddMessagesAndSessionEnd` migration is additive and backwards compatible: existing rows get `NULL`
  `EndedBy`/`EndedAt` and an empty `Messages` set; no data backfill needed. Applied automatically on
  startup via the existing `db.Database.Migrate()`.
- No feature flag required — the new endpoints are inert until the frontend calls them, and the session
  page only renders the chat once a persona exists (`status == active`).
- No `appsettings` change: conversation reuses the existing `Foundry` section and `MaxGenerationAttempts`.
  The stub/Foundry split means credential-free environments (CI, keyless dev) automatically use the stub
  reply generator — same operational profile as spec 002.

## Open Decisions (resolve before/at implementation)

1. **Record ADR-003 — "Conversation reply generation and natural-end detection".** Decision to capture:
   single prompted-JSON call returning `{ antwoord, beeindigt }` (reply + natural-end in one call, over a
   separate second classifier call), reusing `LlmRetry` and the Foundry/stub split, with the stub ending on
   a goodbye keyword. This resolves spec Open Question #2. Owner: Erik. Model reaffirmed as `claude-sonnet-5`
   (config-driven) — no new model decision, ADR-001/002 already cover it.
2. **Centralize the retry-twice pattern in arc42 §8** (spec §9.2 constraint) as a one-time write-up
   referenced by future specs, rather than re-describing it per spec.
3. **Latency target (spec Open Question #1) remains undefined** — not a blocker for this slice; the UI shows
   a pending state while the reply is generated. Flag for Erik if a hard target is later required.
