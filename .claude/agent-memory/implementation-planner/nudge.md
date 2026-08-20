---
name: nudge
description: Coaching-nudge evaluation pattern — separate-endpoint timing, silent-failure INudgeEvaluator seam, Nudge entity (from FEAT-009 plan)
metadata:
  type: reference
---

# icebreaker — Coaching Nudge / conversational-quality evaluation (from FEAT-009 plan)

Established in `docs/plans/FEAT-009-real-time-coaching-nudge.md` (2026-08-20). Spec 009
attaches a coaching Nudge to a user Message when the message stalls the conversation
(`vastgelopen_gesprek`) or is a flat/weak question (`vlakke_vraag`). Verify against actual code
once 009 is built. Builds on [[conversation]] and reuses the [[llm]] seam pattern.

## Timing decision — the key one (NFR-001)
- Nudge eval is a **SEPARATE endpoint** `POST /api/sessions/{id}/nudge`, NOT part of `/messages`.
  Reason: NFR-001 says nudge work must NEVER block/delay the persona reply; a same-request 2nd LLM
  call would hold the `/messages` response open. So `/messages` stays byte-for-byte unchanged; the
  frontend fires `/nudge` AFTER the reply renders (EC-3 allows the nudge to appear shortly after).
  NO background-job/polling (over-engineering for solo MVP). This is the strongest NFR-001 guarantee.
- Endpoint returns the full `SessionResponse` (same convention as `/messages`, `/end`); idempotent —
  if the latest user Message already has a Nudge, returns it unchanged (guards duplicate on re-fire).
- Endpoint calls `INudgeEvaluator` ONCE inside try/catch that swallows to "no nudge" — deliberately
  NOT `LlmRetry`. This is the documented DIVERGENCE from the retry-twice pattern (arc42 §10 QS-005).

## Seam (mirror IReplyGenerator, but silent/no-retry)
- `Llm/INudgeEvaluator` → `Task<NudgeEvaluation?> EvaluateAsync(persona, history, userMessage, ct)`;
  `record NudgeEvaluation(IReadOnlyList<string> TriggerTypes, string Explanation, string Suggestion)`;
  null = no trigger. Real `FoundryNudgeEvaluator` + deterministic `StubNudgeEvaluator`, conditional DI
  on `Foundry:ApiKey` (same as persona/reply). Tests: `FakeNudgeEvaluator` + factory
  `NudgeEvaluatorOverride` + `RemoveAll<INudgeEvaluator>()`.
- Structured output: **prompted-JSON** (consistent w/ ADR-002/003), one object
  `{ vastgelopen_gesprek: bool, vlakke_vraag: bool, uitleg: string, tip: string }`. Pure
  `NudgePromptBuilder` + `NudgeJson.Parse` (reuse `ExtractJsonObject` first-{…last-} tolerance; both
  bools false → null). Reuse `ReplyPromptBuilder.MapHistory`.
- **Stall detection = holistic LLM judgment over recent history** (resolved spec §10 Q3), NOT a
  code-side length/sentiment heuristic. Prompt gives explicit Dutch trigger definitions; stall only
  fires when prior persona turns exist (EC-2 first message → only flat-question possible).
- **Stub keys BOTH triggers off the USER message** (Dutch keyword lists: flat-question phrases /
  low-effort turns) so credential-free CI/E2E can drive every scenario incl. both-at-once (EC-4).

## Domain / persistence
- `Domain/Nudge.cs`: EF entity, `MessageId` FK, `TriggerTypes` (`IReadOnlyList<string>` wire keys,
  JSON column via existing `stringListConverter`/`Comparer`), `Explanation`, `Suggestion`, `CreatedAt`.
  Two wire-key string CONSTANTS (`vastgelopen_gesprek`, `vlakke_vraag`) — no enum needed.
  `NudgeValidationException` on empty/unknown/dup triggers or blank text.
- `Message` gets `Nudge? Nudge` navigation + guarded `AttachNudge(...)` (throws if Sender!=User or
  Nudge already set — enforces "user messages only" + single-combined-nudge invariants §5.4).
- New `Nudges` table (`AddNudges` migration), unique index on `MessageId` (1:0..1, like Persona/SessionId).
  Repo `FindByIdAsync` adds `.Include(s => s.Messages).ThenInclude(m => m.Nudge)`.
- DTO: `NudgeDto` + `MessageDto` gains nullable `Nudge` → rides back on every SessionResponse, so
  `GET /{id}` rehydrates nudges on reload; story 011 wrap-up can aggregate `Message.Nudge` directly.

## Open decision flagged for Erik (like spec-002's model choice)
- Which model for the nudge classification call: reuse `Foundry:Model` (claude-sonnet-5, recommended
  default, no new config) vs a cheaper `Foundry:NudgeModel`. To be confirmed + recorded in **ADR-004**
  (new ADR for real-time conversational-quality detection, per spec §9.3). Only this one point flagged;
  the NFR-001 silent-failure design is NOT ambiguous, so not flagged.
