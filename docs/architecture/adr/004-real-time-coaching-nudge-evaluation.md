# [ADR004] - Real-Time Coaching Nudge Evaluation

- **Status**: Accepted
- **Date:** 2026-08-20

## Context

Spec 009 (Real-Time Coaching Nudge) needs to evaluate every user message for two independent quality signals — a stalled conversation (`vastgelopen_gesprek`) and a flat/generic question (`vlakke_vraag`) — and, when either fires, attach one combined coaching Nudge to that message without ever altering or delaying the persona's own in-character reply (FR-005, NFR-001). Unlike persona generation (ADR-002) and reply generation (ADR-003), nudge evaluation must fail **silently**: no retry, no error surfaced, and it must never block or delay the reply it accompanies.

This needed two decisions: where nudge evaluation fits in the request flow relative to reply generation, and how failures are handled given the "never block the reply" requirement.

## Considered options

### Separate endpoint / async delivery (e.g. background job, polling, or a second round trip)

Would decouple nudge timing from the reply entirely, guaranteeing the reply is never technically delayed by nudge evaluation. Rejected as over-engineering for a solo, same-day MVP: this codebase has no background-job infrastructure anywhere, and introducing one (a queue, a poll-for-nudge endpoint, or a push channel) for a single low-stakes feature isn't justified when the simpler option satisfies the actual requirement.

### Synchronous call in the same `POST /messages` request, after the reply succeeds (chosen)

Evaluate the nudge as an additional LLM call inside the same request handler, but only *after* the persona's reply has already been generated and appended. The evaluation is wrapped in a try/catch that swallows every exception — a failure here never affects the already-successful reply, and both are persisted and returned together in one response.

### Retry-on-failure, matching `LlmRetry` (ADR-002/003)

Rejected per spec 009 NFR-001, which explicitly diverges from the retry-twice convention: nudge evaluation must fail silently, once, with no retry — a missed nudge is low-stakes, so spending extra latency retrying a coaching aside isn't worth it.

### No retry — a single attempt, swallow any exception (chosen)

`INudgeEvaluator.EvaluateAsync` is called once, directly (not through `LlmRetry`), inside its own try/catch inside the `/messages` handler. Any exception — transport failure, timeout, or malformed JSON — results in no Nudge being attached, with no error surfaced and no effect on the reply already computed.

### Structured output approach

Same choice as ADR-002/003: prompted JSON (`{ vastgelopen_gesprek, vlakke_vraag, uitleg, advies }`) parsed with `System.Text.Json`, not native tool-use/structured-output — consistent with the rest of the codebase, portable across Foundry.

## Decision

Evaluate every user message for coaching-nudge triggers via a single prompted-JSON call to `claude-sonnet-5` over Microsoft Foundry (`INudgeEvaluator`, mirroring the `IPersonaGenerator`/`IReplyGenerator` seam with a real Foundry implementation and a deterministic stub), executed synchronously within the same `POST /api/sessions/{id}/messages` request immediately after the persona's reply already succeeded, with the call wrapped in a try/catch that silently swallows any failure — no retry, no error surfaced, and no effect on the reply.

## Consequences

- A single request/response still returns both the persona's reply and any resulting nudge together — no new endpoint, no background infrastructure, consistent with every other flow in this codebase.
- Because evaluation runs strictly after the reply is already computed and appended, a nudge failure can never prevent, alter, or delay the reply itself from being correct and persisted.
- The nudge evaluation call does add to the overall HTTP response latency perceived by the user (it's sequential within the same request), which is a real, accepted tradeoff for this MVP rather than a fully decoupled/async delivery model — revisit if nudge evaluation latency ever becomes noticeable enough to matter (see spec 009 §10 Q2, still open).
- The `INudgeEvaluator` seam mirrors the existing generator pattern exactly, so the same test harness (fake evaluator swapped in via `IceBreakerApiFactory`, conditional Foundry/stub DI in `Program.cs`) is reused without new test infrastructure.
- The stub evaluator uses simple deterministic heuristics (a fixed list of flat Dutch phrases; a short-reply word-count threshold for stalling) rather than real judgment, so credential-free dev/CI/E2E runs are deterministic but don't exercise the real model's nuance — same accepted tradeoff as the persona/reply stubs (ADR-002/003).

## More information

- `docs/architecture/adr/001-llm-provider-for-persona-and-conversation.md`
- `docs/architecture/adr/002-persona-generation-approach.md`
- `docs/architecture/adr/003-conversation-reply-and-natural-end.md`
- `docs/specs/009-real-time-coaching-nudge.md`
