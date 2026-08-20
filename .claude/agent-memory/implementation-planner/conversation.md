# icebreaker — Conversation / Message layer (from FEAT-005 plan)

Established in `docs/plans/FEAT-005-have-a-practice-conversation.md` (2026-08-20). Specs 009
(coaching nudges) and 012–014 (history/confidence) build on this. Verify against actual code once
005 is built — as of writing, 005 is planned, not yet implemented.

## Message entity shape
- `Domain/Message.cs`: EF-mapped, own `Messages` table (real one-to-many, NOT a JSON column like
  `Persona.RevealedTraits`). Fields: `Id` (Guid, app-generated, `ValueGeneratedNever`),
  `SessionId` (FK), `Sender` (`enum MessageSender { User, Persona }`, stored as lowercase string),
  `Content` (string, required non-empty), `SentAt` (`DateTimeOffset`, UTC stamp, ordering key).
  Static `Message.Create(sessionId, sender, content)` factory guards empty content.
- `PracticeSession` owns `IReadOnlyList<Message> Messages` (backing `List`, field access mode),
  ordered by `SentAt`; index `(SessionId, SentAt)`. Repo `FindByIdAsync` must `.Include(s => s.Messages)`.

## PracticeSession completion (fully uses Status now)
- Added `EndedBy` (`enum SessionEndedBy { User, Persona }`, nullable) + `EndedAt` (nullable DateTimeOffset).
- Transition methods on the aggregate: `AddUserMessage` (guards Active — backs SC-007),
  `AddPersonaMessage`, `EndByUser`, `EndByPersona`. Invariant: Status→Completed sets EndedBy+EndedAt
  TOGETHER; terminal, never reverts. Second end call throws.

## Conversation-reply LLM approach (natural-end detection)
- **One LLM call per user message returns BOTH reply text AND the natural-end signal**, as prompted
  JSON `{ "antwoord": string, "beeindigt": boolean }`. No separate classifier call. `beeindigt==true`
  → add reply first, then `EndByPersona()` (EC-4: goodbye is the last visible message). This resolves
  spec-005 Open Question #2 and should be captured in **ADR-003**.
- Mirrors the persona prompted-JSON pattern exactly (see [[llm]] / ADR-002): `Llm/ReplyPromptBuilder`
  (pure, builds Dutch system instruction from `Persona.SystemPromptSeed` + maps history to
  user/assistant turns) + `Llm/ReplyJson` (pure parse/validate, reuses `ExtractJsonObject` first-`{`…last-`}`
  tolerance). Validation failure feeds the same `LlmRetry` path as transport failure.

## Seams & DI (reuse the persona pattern verbatim — see [[llm]])
- `Llm/IReplyGenerator` (single attempt) → `Task<GeneratedReply> GenerateAsync(persona, history, userMessage, ct)`,
  `record GeneratedReply(string Content, bool EndsConversation)`. Endpoints depend on the interface.
- Conditional DI in `Program.cs` on the same `Foundry:ApiKey` check: `FoundryReplyGenerator` vs
  `StubReplyGenerator`. Stub ends conversation on a Dutch goodbye keyword (dag/doei/tot ziens/tot later)
  → makes SC-005 (natural end) deterministic in keyless CI/E2E.
- Tests: `FakeReplyGenerator` (FailuresBeforeSuccess/AlwaysFails/EndsConversation/CallCount) swapped via
  `IceBreakerApiFactory.ReplyGeneratorOverride` + `RemoveAll<IReplyGenerator>()`.
- Model unchanged: `claude-sonnet-5` via `Foundry:Model` config (ADR-001/002 already cover conversation).

## Endpoints (added to the `/api/sessions` group)
- `POST /{id}/messages` `{content}` → runs one retried reply call, transactional: build user msg +
  persona reply in memory, single `SaveChanges` only on success. Failure after retries → `502
  REPLY_GENERATION_FAILED` with **nothing persisted** (session stays Active — EC-2, mirrors persona pre-call
  rule). `409 SESSION_NOT_ACTIVE` if not Active (covers not-started + completed → SC-007). `400
  MESSAGE_REQUIRED` empty backstop (EC-3).
- `POST /{id}/end` → `EndByUser`; idempotent (already-completed returns 200 current state).
- Both return the full updated `SessionResponse` (now includes `EndedBy`, `EndedAt`, `Messages` list),
  so the frontend re-renders the whole session from one object. `GET /{id}` also returns the full log
  (SC-006 read-only reload).

## Frontend
- Chat lives on the existing `oefensessie/:id` (`SessionStartedComponent`) page. New standalone
  `pages/session-started/conversation/ConversationComponent` embedded once status==ready; owns message
  list + composer + send/end + failed-retry (EC-2) + completed read-only state. Persona-hint UI untouched.
- New `conversation` section in `i18n/nl.ts`. New `models/message.ts`.

## Spec 009 (coaching) is OUT OF SCOPE for 005
- No hooks added speculatively. 009 will observe the already-persisted `Message` history and the
  `IReplyGenerator` call site — both exist after 005, so no extra scaffolding needed now (per spec-005 §1.3).
