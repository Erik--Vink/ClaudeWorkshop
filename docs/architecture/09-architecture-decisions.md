# 9. Architecture Decisions

<!-- Important, expensive, large-scale, or risky architecture decisions.
     Individual ADRs are stored in docs/architecture/decisions/ -->

## Decision Log

| ID  | Decision | Status | Date |
| --- | -------- | ------ | ---- |
| [ADR001](adr/001-llm-provider-for-persona-and-conversation.md) | Use Anthropic's Claude models, accessed via Microsoft Foundry, as the LLM provider for persona generation, conversation, and coaching nudges | Accepted | 2026-08-20 |
| [ADR002](adr/002-persona-generation-approach.md) | Generate personas via prompted-JSON calls to `claude-sonnet-5` over Foundry, parsed/validated with System.Text.Json, with a retry-twice helper and a deterministic no-key stub fallback | Accepted | 2026-08-20 |
| [ADR003](adr/003-conversation-reply-and-natural-end.md) | Generate each persona reply and its natural-end detection in a single prompted-JSON call (`{ antwoord, beeindigt }`), reusing the retry-twice helper and Foundry/stub split from ADR-002 | Accepted | 2026-08-20 |
| [ADR004](adr/004-real-time-coaching-nudge-evaluation.md) | Evaluate every user message for coaching-nudge triggers via a single prompted-JSON call, run synchronously after the persona's reply succeeds, with failures silently swallowed (no retry) per NFR-001 | Accepted | 2026-08-20 |

See [decisions/](adr/) for full Architecture Decision Records.
