# 10. Quality Requirements

Project-wide non-functional requirements live here rather than in individual feature specs. Specs reference these (or their own feature-specific NFR IDs) instead of restating them — see `docs/specs/001-choose-social-context.md` §6, `docs/specs/002-get-matched-with-persona.md` §6, `docs/specs/005-have-a-practice-conversation.md` §6, and `docs/specs/009-real-time-coaching-nudge.md` §6.

## Quality Tree

<!-- Hierarchical breakdown of quality goals into concrete scenarios -->

```
Quality
├── Reliability (LLM-dependent features degrade gracefully)
│   ├── Persona generation retries up to 2x before surfacing an error (spec 002 NFR-001)
│   ├── Persona reply generation retries up to 2x before surfacing an error (spec 005 NFR-001)
│   └── Coaching nudge evaluation fails silently, no retry, never blocks/delays the reply (spec 009 NFR-001 — NOT YET IMPLEMENTED, planned divergent pattern)
├── Performance / Responsiveness
│   ├── Social context list renders in <100ms, served from local/static memory (spec 001 NFR-001)
│   ├── Persona generation latency — NO target defined yet (open, spec 002 §10 Q1)
│   ├── Persona reply generation latency — NO target defined yet (open, spec 005 §10 Q1)
│   └── Nudge evaluation latency — NO target defined yet (open, spec 009 §10 Q2)
├── Availability / Independence from external services
│   └── Social context list must not depend on any external service (spec 001 NFR-002)
└── Localization Correctness
    └── All user-facing text (labels, persona content, chat, nudges) is in Dutch (specs 001, 002, 005, 009 §9)
```

## Crosscutting Notes

- **Retry pattern (Reliability)**: Persona generation (spec 002) and persona reply generation (spec 005) both follow the same convention — automatic retry up to 2 times on LLM failure before surfacing an error to the user. This is a project-wide resilience pattern, not something to redefine per feature (spec 005 §9.2 explicitly flags this for centralization here).
- **Deliberate divergence**: Coaching nudge evaluation (spec 009) intentionally does **not** follow the retry pattern above — on failure or timeout it fails silently (no retry, no user-facing error) and must never block or delay the persona's in-character reply. This is a conscious exception, not an oversight, because a missed nudge is low-stakes while a delayed reply would break the core conversation loop. Story 009 itself is still in the Draft/planned stage and not yet implemented.
- **Open latency targets**: No generation-latency quality target has been set for persona generation, persona reply generation, or nudge evaluation. These are recorded as open questions in their respective specs, not filled in with invented numbers.

## Quality Scenarios

<!-- Concrete, measurable quality scenarios -->

| ID     | Quality Goal                | Scenario                                                                 | Expected Response                                                                                          | Priority |
| ------ | ---------------------------- | ------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------- | -------- |
| QS-001 | Performance                  | User opens context selection                                              | Context list renders in <100ms; served from memory/static data, no network round-trip (spec 001 NFR-001) | Must     |
| QS-002 | Availability                 | Any external service (e.g. LLM provider) is unreachable                   | Context list is still shown — it has no dependency on external services (spec 001 NFR-002)                | Must     |
| QS-003 | Reliability                  | Persona generation call to the LLM fails                                  | System automatically retries up to 2 times before surfacing an error to the user (spec 002 NFR-001)       | Must     |
| QS-004 | Reliability                  | Persona reply generation call to the LLM fails                            | System automatically retries up to 2 times before surfacing an error, same pattern as QS-003 (spec 005 NFR-001) | Must     |
| QS-005 | Reliability                  | Coaching nudge evaluation fails or times out (feature not yet implemented) | Fails silently — no retry, no error shown, never blocks/delays the persona's reply (spec 009 NFR-001)      | Must (planned) |
| QS-006 | Performance (open)           | Persona generation is requested                                           | Not yet defined — see spec 002 §10 Q1 (no latency target set)                                              | Open     |
| QS-007 | Performance (open)           | Persona reply generation is requested                                     | Not yet defined — see spec 005 §10 Q1 (no latency target set)                                              | Open     |
| QS-008 | Performance (open)           | Coaching nudge evaluation runs (feature not yet implemented)               | Not yet defined — see spec 009 §10 Q2 (no latency target set)                                              | Open     |
| QS-009 | Localization                 | Any user-facing text is rendered (context labels, persona traits, chat, nudges) | Text is in Dutch, per the project-wide localization decision (specs 001/002/005/009)                  | Must     |
