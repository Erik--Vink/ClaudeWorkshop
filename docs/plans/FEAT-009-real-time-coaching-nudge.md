# Implementation Plan: Real-Time Coaching Nudge

**Spec:** `docs/specs/009-real-time-coaching-nudge.md`
**Created:** 2026-08-20
**Status:** Draft

## Summary

Add a coaching **Nudge** that evaluates each user message — after the persona's reply is already delivered — for two independent triggers (`vastgelopen_gesprek`, `vlakke_vraag`) and, if either fires, attaches a single combined coaching message to that user turn. Evaluation runs in a **separate `POST /api/sessions/{id}/nudge` request** fired by the frontend right after the reply renders, using a **new `INudgeEvaluator` LLM seam** (Foundry + deterministic stub) that mirrors the existing `IReplyGenerator` pattern but with **no retry and silent failure** per NFR-001. The persona reply path (`/messages`) is left completely untouched, which is the strongest possible guarantee that nudge evaluation can never block or delay the reply.

## Key Design Decisions

1. **Nudge evaluation is a separate HTTP request, not part of `/messages`.** NFR-001 requires that nudge work *never block or delay the persona's reply*, and EC-3 explicitly permits the nudge to appear *shortly after* the reply. A synchronous same-request design would hold the `/messages` response open for the duration of a second LLM call, delaying the reply reaching the user. Instead, `/messages` stays byte-for-byte unchanged (zero added latency, zero new failure surface), and the frontend fires `POST /api/sessions/{id}/nudge` after it has already rendered the reply. The reply path *cannot* be affected because the evaluation is a different request. A background-job/polling mechanism is rejected as over-engineering for a same-day solo MVP.

2. **New `INudgeEvaluator` seam mirroring `IReplyGenerator`, but with silent-failure semantics.** `FoundryNudgeEvaluator` (real) + `StubNudgeEvaluator` (deterministic, no-key) registered by the same `Foundry:ApiKey` conditional DI in `Program.cs`. The endpoint calls it **once**, wrapped in a `try/catch` that swallows any exception and yields "no nudge" — deliberately **not** using `LlmRetry` (the documented divergence from ADR-002/003; see arc42 §10 Crosscutting Notes and `docs/architecture/08-cross-cutting-concepts.md`).

3. **Prompted-JSON structured output, consistent with ADR-002/003.** The evaluator asks Claude for one JSON object `{ "vastgelopen_gesprek": bool, "vlakke_vraag": bool, "uitleg": string, "tip": string }`, parsed/validated by a pure `Llm/NudgeJson` helper reusing the proven first-`{`…last-`}` extraction. Native structured output / tool-use is rejected for the same Foundry-portability reasons as ADR-002. Both-false → no nudge (null). This keeps the whole test/parse toolchain identical to persona/reply generation.

4. **Stall detection is a holistic LLM judgment over the recent conversation history — not a code-side length/sentiment heuristic** (resolves spec §10 Open Question 3). The evaluator is handed the conversation history (including the persona's just-generated reply) plus the current user message, with explicit Dutch definitions of both triggers in the prompt. Rationale: the model already has full context and is far better at judging "short *and* disengaged relative to prior turns" than a brittle length threshold (a short "Haha, echt?" is engaged; a long deflection is not). This mirrors ADR-003's reasoning that the model is best positioned to judge conversational state, and avoids building/testing a separate heuristics layer. For the very first user message (EC-2) there are no prior exchanges to compare against, so the prompt instructs that `vastgelopen_gesprek` only fires when prior persona turns exist.

5. **The Nudge is persisted, attached 1:0..1 to its user `Message`, and rides back on the `MessageDto`.** A new `Nudges` table (FK + unique index on `MessageId`) enforces the "user messages only, at most one nudge" invariant. `SessionResponse.Messages[].Nudge` carries it, so `GET /{id}` rehydrates the full conversation *with* nudges on reload (SC-003 durability) and story 011's end-of-session aggregation has a clean read model already in place.

6. **The nudge endpoint returns the full `SessionResponse`, matching the existing convention.** Like `/messages` and `/end`, `POST /{id}/nudge` returns the whole updated session (`200`), so the frontend re-renders from one object. It is **idempotent**: if the latest user message already has a nudge, the existing one is returned unchanged (no duplicate on retry/double-fire).

7. **The stub keys both triggers off the *user* message text** (deterministic Dutch keyword lists), so credential-free CI/E2E can exercise every scenario — including both-at-once (EC-4) — by typing specific messages. This is the same accepted stub/real tradeoff as the ADR-002/003 keyword stubs.

8. **Record ADR-004** for the real-time conversational-quality-detection approach (silent-failure divergence + separate-endpoint timing + prompted-JSON classification + holistic stall detection), as spec §9.3 anticipates. Add its row to the decision log in `docs/architecture/09-architecture-decisions.md`.

## Open Decision (needs Erik's confirmation before Phase 2, like spec-002's model choice)

**Which model does the nudge evaluation call use?** ADR-002 fixed persona/reply generation to `claude-sonnet-5` via the config-driven `Foundry:Model`. Nudge evaluation is a *classification-shaped* task, and a reasonable implementer could pick a cheaper/faster model (e.g. a Haiku-class model) for it. Because the evaluation now runs off the reply path (Decision 1), latency pressure is low, so there is no forcing reason to diverge.

- **Recommended default (unblocks implementation):** reuse the existing `Foundry:Model` (`claude-sonnet-5`) — no new config, one model to reason about.
- **Alternative:** introduce an optional `Foundry:NudgeModel` and fall back to `Foundry:Model` when unset.

This is the *only* point flagged for confirmation. Confirm the model, and it gets recorded in ADR-004. Everything else in this plan is decided. (NFR-001's silent-failure pattern is **not** flagged — the spec is explicit and the design in Decision 2 is unambiguous.)

## Implementation Steps

### Phase 1: Database & Backend Model

1. **`backend/IceBreaker.Api/Domain/Nudge.cs` (new).** EF-mapped entity following the shared convention (private parameterless ctor, `{ get; private set; }`, static factory). Fields: `Id` (Guid, app-generated), `MessageId` (FK), `TriggerTypes` (`IReadOnlyList<string>` — wire keys, JSON column), `Explanation` (string), `Suggestion` (string), `CreatedAt` (`DateTimeOffset`). Expose the two wire-key constants and a factory:
   ```csharp
   public const string VastgelopenGesprek = "vastgelopen_gesprek";
   public const string VlakkeVraag = "vlakke_vraag";
   public static Nudge Create(Guid messageId, IReadOnlyCollection<string> triggerTypes, string explanation, string suggestion);
   ```
   `Create` throws a new `NudgeValidationException` if `triggerTypes` is empty, contains a value outside `{VastgelopenGesprek, VlakkeVraag}`, has duplicates, or if `explanation`/`suggestion` are blank. No enum type — the two string constants are the whole vocabulary, and storing wire strings lets us reuse the existing `stringListConverter`/`stringListComparer` verbatim.

2. **`backend/IceBreaker.Api/Domain/Message.cs` (modify).** Add `public Nudge? Nudge { get; private set; }` navigation and a guarded method:
   ```csharp
   public Nudge AttachNudge(IReadOnlyCollection<string> triggerTypes, string explanation, string suggestion)
   ```
   Throws `InvalidSessionTransitionException` (or a new `MessageValidationException`) if `Sender != MessageSender.User` (domain rule: user messages only) or if `Nudge is not null` (single-nudge invariant — backs idempotency and the "one combined nudge on dual trigger" rule). Returns the created `Nudge`.

3. **`backend/IceBreaker.Api/Data/IceBreakerDbContext.cs` (modify).** Add `public DbSet<Nudge> Nudges => Set<Nudge>();` and a `modelBuilder.Entity<Nudge>` block: `ToTable("Nudges")`, `HasKey(n => n.Id)`, `Property(n => n.Id).ValueGeneratedNever()` (same fixup reasoning as the other entities), `Explanation`/`Suggestion` required, `TriggerTypes` mapped with the existing `stringListConverter` + `stringListComparer`, `CreatedAt` required. Wire the 1:0..1 relationship on the `Message` entity block: `entity.HasOne(m => m.Nudge).WithOne().HasForeignKey<Nudge>(n => n.MessageId).OnDelete(DeleteBehavior.Cascade);` and add a unique index on `Nudge.MessageId` (enforces at-most-one nudge per message at the DB level, matching the `Persona`/`SessionId` unique-index pattern).

4. **Create migration `AddNudges`.** Run `dotnet ef migrations add AddNudges` (from `backend/IceBreaker.Api`). Expected `Up`: create `Nudges` table (`Id` TEXT PK, `MessageId` TEXT FK → `Messages` cascade, `TriggerTypes` TEXT, `Explanation` TEXT, `Suggestion` TEXT, `CreatedAt` TEXT) + unique index `IX_Nudges_MessageId`. Commit the generated migration + updated `IceBreakerDbContextModelSnapshot.cs`. (Migrations apply automatically on startup via `db.Database.Migrate()`; tests migrate via `InitializeDatabaseAsync`.)

5. **`backend/IceBreaker.Api/Repositories/EfSessionRepository.cs` (modify).** In `FindByIdAsync`, extend the include chain so nudges load with the session: `.Include(s => s.Messages).ThenInclude(m => m.Nudge)`. `ISessionRepository` interface is unchanged.

### Phase 2: LLM Seam & API Layer

6. **`backend/IceBreaker.Api/Llm/INudgeEvaluator.cs` (new).**
   ```csharp
   public record NudgeEvaluation(IReadOnlyList<string> TriggerTypes, string Explanation, string Suggestion);

   public interface INudgeEvaluator
   {
       // Single attempt, no retry. Returns null when no trigger fires.
       Task<NudgeEvaluation?> EvaluateAsync(
           Persona persona, IReadOnlyList<Message> history, string userMessage,
           CancellationToken cancellationToken = default);
   }
   ```

7. **`backend/IceBreaker.Api/Llm/NudgePromptBuilder.cs` (new, pure).** `BuildSystemInstruction()` returns a Dutch instruction defining both triggers precisely (`vastgelopen_gesprek` = the persona has become short/disengaged relative to earlier turns — only when earlier persona turns exist; `vlakke_vraag` = the user's message is a flat/closed/generic question), requiring one JSON object `{ "vastgelopen_gesprek": bool, "vlakke_vraag": bool, "uitleg": string (Nederlands), "tip": string (Nederlands) }`, with `uitleg`/`tip` covering *both* triggers when both are true (single combined nudge). Reuse `ReplyPromptBuilder.MapHistory` to turn history into user/assistant turns; append the current user message as the final `user` turn.

8. **`backend/IceBreaker.Api/Llm/NudgeJson.cs` (new, pure).** `Parse(string rawText) : NudgeEvaluation?` reusing the `ExtractJsonObject` (first-`{`…last-`}`) tolerance and `System.Text.Json`. Read the two booleans; if both false → return `null`. If either true → require non-empty string `uitleg` and `tip` (else `NudgeValidationException`), and build `TriggerTypes` from the true flags using `Nudge.VastgelopenGesprek`/`Nudge.VlakkeVraag`. Malformed/missing JSON → `NudgeValidationException` (which the endpoint silently swallows — no retry).

9. **`backend/IceBreaker.Api/Llm/FoundryNudgeEvaluator.cs` (new).** Mirrors `FoundryReplyGenerator`: constructs `AnthropicFoundryClient`, calls `Messages.Create` with `Model = _options.Model` (per the Open Decision — swap to `_options.NudgeModel ?? _options.Model` only if Erik picks the alternative), `MaxTokens` ~256, `System = NudgePromptBuilder.BuildSystemInstruction()`, the mapped turns, concatenates text blocks, and returns `NudgeJson.Parse(text)`. Single attempt.

10. **`backend/IceBreaker.Api/Llm/StubNudgeEvaluator.cs` (new).** Deterministic, no-network. Keys **both** triggers off the (lowercased, trimmed) user message so credential-free E2E can drive every scenario:
    - `vlakke_vraag` when the message contains a generic/closed-question keyword: e.g. `["hoe gaat het", "alles goed", "lekker weer", "en jij"]`.
    - `vastgelopen_gesprek` when the message is a low-effort turn that predictably stalls: e.g. `["ok", "oké", "ja", "nee", "hmm", "weet niet", "boeiend"]`.
    - Neither → return `null`. Both → return both trigger types with a combined Dutch `uitleg`/`tip`. Explanation/suggestion are fixed Dutch strings per trigger, concatenated when both fire.

11. **`backend/IceBreaker.Api/Program.cs` (modify).** In both branches of the `Foundry:ApiKey` conditional, register the evaluator: `AddScoped<INudgeEvaluator, FoundryNudgeEvaluator>()` (key present) / `AddScoped<INudgeEvaluator, StubNudgeEvaluator>()` (no key).

12. **`backend/IceBreaker.Api/Contracts/Contracts.cs` (modify).** Add `record NudgeDto(IReadOnlyList<string> TriggerTypes, string Explanation, string Suggestion, DateTimeOffset CreatedAt);` and extend `MessageDto` to `MessageDto(string Sender, string Content, DateTimeOffset SentAt, NudgeDto? Nudge)`.

13. **`backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs` (modify).**
    - Update `ToResponse`'s message projection to include the nudge: `new MessageDto(sender, content, sentAt, m.Nudge is null ? null : new NudgeDto(m.Nudge.TriggerTypes, m.Nudge.Explanation, m.Nudge.Suggestion, m.Nudge.CreatedAt))`.
    - Add `group.MapPost("/{id:guid}/nudge", ...)` depending on `INudgeEvaluator` (no `IOptions`/`LlmRetry`). Logic:
      1. Load session (`FindByIdAsync`); `null` → `404`.
      2. `target = session.Messages.LastOrDefault(m => m.Sender == MessageSender.User)`. If none → return `Ok(ToResponse(session))` (nothing to evaluate).
      3. If `target.Nudge is not null` → idempotent: return `Ok(ToResponse(session))` unchanged.
      4. `NudgeEvaluation? eval;` — `try { eval = await evaluator.EvaluateAsync(session.Persona!, session.Messages, target.Content, ct); } catch { eval = null; }` (silent failure, single attempt — NFR-001/EC-1).
      5. If `eval is not null`: `target.AttachNudge(eval.TriggerTypes, eval.Explanation, eval.Suggestion); await repository.UpdateAsync(...);`.
      6. Always return `Ok(ToResponse(session))`. `/messages` is **not modified**.

### Phase 3: Frontend

14. **`frontend/src/app/models/message.ts` (modify).** Add an optional nudge:
    ```ts
    export interface Nudge { triggerTypes: string[]; explanation: string; suggestion: string; createdAt: string; }
    export interface Message { sender: 'user' | 'persona'; content: string; sentAt: string; nudge?: Nudge; }
    ```

15. **`frontend/src/app/services/session-api.service.ts` (modify).** Add `evaluateNudge(id: string): Observable<PracticeSession> { return this.http.post<PracticeSession>(`/api/sessions/${id}/nudge`, null); }`.

16. **`frontend/src/app/pages/session-started/conversation/conversation.component.ts` (modify).** In `dispatchSend`'s `next` handler — *after* messages/status/draft/sendPending are already updated from the reply response (reply is on screen) — fire nudge evaluation without blocking:
    ```ts
    this.sessionApi.evaluateNudge(this.sessionId()).subscribe({
      next: (session) => { this.messages.set(session.messages); this.status.set(session.status); },
      error: () => { /* silent — NFR-001 */ },
    });
    ```
    No new pending flag: the composer is already re-enabled by the reply; the nudge simply pops in when its response arrives (EC-3).

17. **`frontend/src/app/pages/session-started/conversation/conversation.component.html` (modify).** Inside the `@for` over messages, after the message `<li>`, render the coaching card when `message.nudge` exists — a distinct block (e.g. `<div class="nudge-card">`) showing `text.nudgeTitle`, the `explanation`, and the `suggestion`, visually separate from persona bubbles so SC-003's "aparte coaching-nudge" is unmistakable.

18. **`frontend/src/app/pages/session-started/conversation/conversation.component.scss` (modify).** Add `.nudge-card` styling clearly distinct from `.message--user`/`.message--persona`.

19. **`frontend/src/app/i18n/nl.ts` (modify).** Add to the `conversation` section: `nudgeTitle: 'Coaching-tip'` (and any label strings the card needs). All Dutch.

### Phase 4: Tests

20. **`backend/IceBreaker.Api.Tests/NudgeTests.cs` (new).** Domain unit tests: `Nudge.Create` rejects empty/unknown/duplicate triggers and blank explanation/suggestion; `Message.AttachNudge` throws on a persona-sender message and on a second attach; dual-trigger produces one nudge carrying both trigger types (EC-4, domain rule §5.4).

21. **`backend/IceBreaker.Api.Tests/NudgeJsonTests.cs` (new).** Both-false → `null` (SC-005); one-true → evaluation with that trigger + text; both-true → both trigger types; trigger-true-but-missing-`uitleg`/`tip` → `NudgeValidationException`; malformed JSON → exception; prose-wrapped JSON extraction tolerance.

22. **`backend/IceBreaker.Api.Tests/FakeNudgeEvaluator.cs` (new).** Configurable double: `TriggersToReturn` (list, empty = no nudge), `Explanation`/`Suggestion`, `AlwaysFails`, `CallCount`. Never touches Foundry.

23. **`backend/IceBreaker.Api.Tests/IceBreakerApiFactory.cs` (modify).** Add `INudgeEvaluator? NudgeEvaluatorOverride { get; set; }` and, when set, `services.RemoveAll<INudgeEvaluator>(); services.AddScoped(_ => NudgeEvaluatorOverride);` — same shape as the reply/persona overrides.

24. **`backend/IceBreaker.Api.Tests/NudgeEndpointsTests.cs` (new).** Integration tests via `WebApplicationFactory` with fake reply + fake nudge evaluators (`ConversationEndpointsTests` is the template). Cover:
    - Triggered → `200`; latest user message's `Nudge` has the expected trigger types + explanation + suggestion (SC-001/SC-002/SC-004).
    - Not triggered → `200`; no nudge on the message (SC-005).
    - Dual trigger → exactly one nudge with two trigger types (EC-4).
    - Evaluator throws → `200`; **no nudge, nothing persisted, messages/reply unchanged**, and `CallCount == 1` (proves silent-failure + no retry — NFR-001/EC-1/QS-005).
    - Idempotent: two `POST /nudge` calls → one nudge, evaluator not re-invoked on the second (`CallCount` stays 1).
    - `GET /{id}` after a nudge → nudge present on the message DTO (SC-003 reload durability).
    - Multiple flat questions in a row, each evaluated → each user message gets its own nudge (SC-006).
    - `/nudge` before any user message → `200`, no nudge.

25. **`frontend/src/app/services/session-api.service.spec.ts` (modify).** Assert `evaluateNudge` POSTs to `/api/sessions/:id/nudge` with a `null` body.

26. **`frontend/src/app/pages/session-started/conversation/conversation.component.spec.ts` (modify).** After `send()`, assert `evaluateNudge` is called; when its response carries a message with a `nudge`, the `.nudge-card` renders; when there's no nudge, no card renders; a nudge-call error is swallowed (no thrown error, reply still shown).

27. **`e2e/tests/coaching-nudge.spec.ts` (new).** One Playwright test per Dutch Gherkin scenario SC-001…SC-006, driving the stub-backed stack: typing a flat-question keyword shows a nudge card; a low-effort/stall message shows a stall nudge; a good open question shows none; a message hitting both keyword lists shows one combined nudge; several flat questions each yield a nudge. (Mirrors `e2e/tests/practice-conversation.spec.ts`.)

### Phase 5: Architecture Docs

28. **Create `docs/architecture/adr/004-conversational-quality-nudge-detection.md`** (via the `record-adr` skill) capturing: separate-endpoint timing, silent-failure/no-retry divergence, prompted-JSON classification, holistic LLM stall detection, and the confirmed model choice. **Add its row to the decision log** in `docs/architecture/09-architecture-decisions.md`.
29. **Update `docs/architecture/06-runtime-view.md`** with a "Scenario 5: Evaluate a coaching nudge" flow, and flip the "NOT YET IMPLEMENTED" note for spec-009 in `docs/architecture/10-quality-requirements.md` (QS-005) once built. (These arc42 edits can also be regenerated later via the `update-arc42` skill.)

## File Inventory

### New Files

- `backend/IceBreaker.Api/Domain/Nudge.cs` — Nudge entity + factory + `NudgeValidationException` + wire-key constants.
- `backend/IceBreaker.Api/Data/Migrations/<ts>_AddNudges.cs` (+ `.Designer.cs`) — `Nudges` table + unique index.
- `backend/IceBreaker.Api/Llm/INudgeEvaluator.cs` — seam interface + `NudgeEvaluation` record.
- `backend/IceBreaker.Api/Llm/NudgePromptBuilder.cs` — pure Dutch prompt builder.
- `backend/IceBreaker.Api/Llm/NudgeJson.cs` — pure parse/validate (`null` on no-trigger).
- `backend/IceBreaker.Api/Llm/FoundryNudgeEvaluator.cs` — real Foundry-backed evaluator (single attempt).
- `backend/IceBreaker.Api/Llm/StubNudgeEvaluator.cs` — deterministic keyword-driven stub.
- `backend/IceBreaker.Api.Tests/FakeNudgeEvaluator.cs` — configurable test double.
- `backend/IceBreaker.Api.Tests/NudgeTests.cs` — domain unit tests.
- `backend/IceBreaker.Api.Tests/NudgeJsonTests.cs` — parser unit tests.
- `backend/IceBreaker.Api.Tests/NudgeEndpointsTests.cs` — endpoint integration tests.
- `e2e/tests/coaching-nudge.spec.ts` — SC-001…SC-006 acceptance.
- `docs/architecture/adr/004-conversational-quality-nudge-detection.md` — new ADR.

### Modified Files

- `backend/IceBreaker.Api/Domain/Message.cs` — `Nudge?` navigation + guarded `AttachNudge`.
- `backend/IceBreaker.Api/Data/IceBreakerDbContext.cs` — `Nudges` DbSet + entity config + 1:0..1 relationship/unique index.
- `backend/IceBreaker.Api/Repositories/EfSessionRepository.cs` — `.ThenInclude(m => m.Nudge)`.
- `backend/IceBreaker.Api/Program.cs` — conditional DI for `INudgeEvaluator`.
- `backend/IceBreaker.Api/Contracts/Contracts.cs` — `NudgeDto` + `MessageDto.Nudge`.
- `backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs` — `POST /{id}/nudge` + nudge in `ToResponse` (`/messages` untouched).
- `backend/IceBreaker.Api.Tests/IceBreakerApiFactory.cs` — `NudgeEvaluatorOverride`.
- `frontend/src/app/models/message.ts` — `Nudge` interface + optional `nudge`.
- `frontend/src/app/services/session-api.service.ts` — `evaluateNudge`.
- `frontend/src/app/pages/session-started/conversation/conversation.component.ts` — fire nudge after reply (silent).
- `frontend/src/app/pages/session-started/conversation/conversation.component.html` — nudge card.
- `frontend/src/app/pages/session-started/conversation/conversation.component.scss` — nudge card styling.
- `frontend/src/app/i18n/nl.ts` — `conversation.nudgeTitle` (+ any card labels).
- `frontend/src/app/services/session-api.service.spec.ts` — `evaluateNudge` test.
- `frontend/src/app/pages/session-started/conversation/conversation.component.spec.ts` — nudge-render tests.
- `docs/architecture/09-architecture-decisions.md` — ADR-004 log row.
- `docs/architecture/06-runtime-view.md`, `docs/architecture/10-quality-requirements.md` — nudge scenario + QS-005 status.

## Testing Strategy

- **Domain unit (xUnit):** `Nudge.Create` / `Message.AttachNudge` invariants — user-only, single-nudge, non-empty triggers/text, one-nudge-two-triggers. No HTTP/DI.
- **Parser unit (xUnit):** `NudgeJson.Parse` boolean matrix (both-false→null through both-true), missing-text-when-triggered, malformed JSON, prose-wrapped extraction — mirrors `ReplyJsonTests`.
- **Endpoint integration (xUnit + `WebApplicationFactory` + real in-memory SQLite):** swap `FakeNudgeEvaluator`/`FakeReplyGenerator` via the factory overrides; assert persistence, idempotency, reload, SC-006 per-message nudging, and — the critical NFR — that an evaluator exception yields a `200` with nothing persisted and **exactly one** evaluator call (no retry). Real Foundry is never hit.
- **Frontend unit (Jasmine/Karma + spies):** service URL/body; component fires `evaluateNudge` after send, renders the card when a nudge is present, renders nothing otherwise, and silently ignores nudge errors.
- **E2E (Playwright, stub-backed):** one test per Dutch Gherkin scenario, triggering nudges via the stub's keyword lists.
- **Edge cases explicitly covered:** EC-1 (silent failure, no error, no persistence), EC-2 (first message → only flat-question possible; stall requires prior turns), EC-3 (nudge appears after the reply — inherent to the two-request design), EC-4 (dual trigger → one combined nudge).

## Migration Notes

- Additive, backwards-compatible: `AddNudges` only creates a new table + index; existing sessions/messages are untouched and simply have no nudges. `MessageDto.Nudge` is nullable, so older/unnudged messages serialize with `nudge: null` and the frontend renders no card.
- No feature flag needed. With no `Foundry:ApiKey`, the stub evaluator runs, so a fresh clone works end-to-end with zero credentials (consistent with the rest of the app).
- No data backfill: nudges only ever exist for messages evaluated *after* this ships (spec §5.4 "evaluate every time, record only on trigger").
- Story 011 (wrap-up review) can read `Message.Nudge` across a session directly — no additional model work anticipated there.
