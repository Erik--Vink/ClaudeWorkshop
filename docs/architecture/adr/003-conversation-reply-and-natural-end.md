# [ADR003] - Conversation Reply Generation and Natural-End Detection

- **Status**: Accepted
- **Date:** 2026-08-20

## Context

Spec 005 (Have a Practice Conversation) needs the persona to reply in character to each user message, and needs to detect when the persona's reply is a natural conversational close (a goodbye), which ends the session (spec 005 FR-005, EC-4). Spec 005 itself flagged this as an open design question (§10 Q2): does natural-end detection require a second, separate classification call, or can it ride along with the reply generation itself?

This decision also had to settle on a structured-output mechanism, mirroring the choice already made for persona generation in ADR-002 (prompted JSON vs. Anthropic's native tool-use/structured-output features).

## Considered options

### Reply + separate classifier call

Generate the in-character reply with one LLM call, then make a second call asking "is this reply a natural goodbye?". Simpler prompts per call, but doubles LLM latency and cost per turn, and adds a second failure point that must be reconciled with the first (e.g., what if the reply succeeds but the classifier call fails?).

### Reply + natural-end flag in one call (chosen)

Ask Claude, in a single call, to return one JSON object: `{ "antwoord": string, "beeindigt": boolean }` — the in-character reply text, plus whether this reply is a natural conversational close. One round trip per turn; the model that authored the reply is also best positioned to judge whether it constitutes a goodbye.

### Native structured output / tool-use for the reply shape

Rejected for the same reason as ADR-002: heavier to wire up and availability-sensitive across platforms including Foundry, for no benefit at this size over prompted JSON.

### Prompted JSON + `System.Text.Json` parse/validate (chosen)

Consistent with ADR-002's persona-generation approach. A missing/invalid `antwoord` or non-boolean `beeindigt` is a validation failure that feeds the same `LlmRetry` retry-twice path as a transport error.

## Decision

Generate each persona reply via a single prompted-JSON call to `claude-sonnet-5` over Microsoft Foundry, returning both the reply text and a natural-end flag (`{ antwoord, beeindigt }`) in one round trip, parsed and validated with `System.Text.Json`, reusing the `LlmRetry` retry-twice helper and the Foundry/stub conditional DI split established in ADR-002.

## Consequences

- One LLM call per user turn instead of two — half the latency and cost of a separate classifier call.
- The reply and the natural-end judgment can never disagree or desync, since they come from the same model output.
- The `IReplyGenerator` seam mirrors `IPersonaGenerator` exactly (real Foundry implementation + deterministic stub), so the existing test harness (fake generator, `WebApplicationFactory`, conditional DI) is reused without modification to its shape.
- The stub reply generator ends the conversation on a Dutch goodbye keyword match, making the natural-end scenario deterministically testable in credential-free CI/E2E runs, at the cost of not exercising the real model's judgment in those environments (same accepted tradeoff as ADR-002's stub persona generator).
- If a future scenario needs the reply and the end-detection to use different models or prompts (e.g., a cheaper model just for end-detection), this single-call design would need to be revisited.

## More information

- `docs/architecture/adr/001-llm-provider-for-persona-and-conversation.md`
- `docs/architecture/adr/002-persona-generation-approach.md`
- `docs/specs/005-have-a-practice-conversation.md`
- `docs/plans/FEAT-005-have-a-practice-conversation.md`
