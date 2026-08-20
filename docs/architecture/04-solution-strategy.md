# 4. Solution Strategy

<!-- Summary of fundamental decisions and solution strategies that shape the architecture -->

## Technology Decisions

<!-- Key technology choices and their rationale -->

- **Backend:** ASP.NET Core Minimal API, C# on .NET 10 (`net10.0`), pinned via a repo-root `global.json`. Chosen for a solo, same-day MVP: terse Minimal API surface, and it's the server-side broker ADR-001 requires (the Claude-via-Foundry key lives only in backend config, never in the browser).
- **Frontend:** Angular SPA (standalone components + signals), served as a separate deploy unit and calling the backend over HTTP (`HttpClient`).
- **Persistence:** EF Core + SQLite from day one (not deferred), so session-history/confidence-tracking features have durable storage without a later retrofit. A single `icebreaker.db` file; migrations applied automatically on startup.
- **LLM provider:** Anthropic Claude via Microsoft Foundry — see [ADR-001](adr/001-llm-provider-for-persona-and-conversation.md).
- **LLM integration pattern:** persona generation and reply generation are each hidden behind a small seam interface — `IPersonaGenerator` and `IReplyGenerator` (`backend/IceBreaker.Api/Llm/`) — with two DI-swappable implementations each: a real Foundry-backed implementation (`FoundryPersonaGenerator`, `FoundryReplyGenerator`) that calls `claude-sonnet-5` with a prompted-JSON request and parses/validates the response with `System.Text.Json`, and a deterministic no-key stub (`StubPersonaGenerator`, `StubReplyGenerator`) used whenever `Foundry:ApiKey` is unconfigured, keeping local dev, CI, and Playwright E2E runnable with zero credentials. Both real implementations share a retry-twice helper (`Llm/LlmRetry.cs`) for transport/validation failures. See [ADR-002](adr/002-persona-generation-approach.md) (persona generation, model choice) and [ADR-003](adr/003-conversation-reply-and-natural-end.md) (single-call reply + natural-end detection via `{ antwoord, beeindigt }`).

## Top-level Decomposition

<!-- How the system is broken down into components/modules -->

```
/backend    → ASP.NET Core Minimal API (IceBreaker.Api) — domain, EF Core data access, HTTP endpoints
/frontend   → Angular SPA (icebreaker-web) — UI, routing, API client
/e2e        → Playwright end-to-end tests driving both together
```

Full design rationale for the implemented vertical slices: `docs/plans/FEAT-001-choose-social-context.md`, `docs/plans/FEAT-002-get-matched-with-persona.md`, `docs/plans/FEAT-005-have-a-practice-conversation.md`.

## Approaches to Achieve Quality Goals

<!-- How key quality goals from section 1 are addressed -->

These map directly onto the three quality goals now enumerated in `docs/architecture/01-introduction-and-goals.md`.

| Quality Goal | Approach |
| ------------ | -------- |
| Believable, context-appropriate persona behavior (spec 002 FR-002/FR-004, spec 005 FR-002) | Prompted-JSON persona generation grounded in the selected `SocialContext`; generated traits (energy level, mood, interests) are persisted once at session start, plus a persisted `SystemPromptSeed` on `Persona` (`Domain/Persona.cs`) that is reused as the personality anchor for every reply prompt (`Llm/ReplyPromptBuilder.cs`), so the persona stays internally consistent across the whole conversation. See ADR-002, ADR-003. |
| Dutch-only localization | All persona content and conversation replies are generated in Dutch by prompt instruction (`PersonaPromptBuilder`, `ReplyPromptBuilder`), consistent with the project-wide localization decision applied across specs 001, 002, and 005; the same constraint is honored by both the Foundry and stub implementations so behavior doesn't diverge by environment. |
| Safe, low-stakes practice (reliable, always-runnable experience) | LLM calls never hard-fail the app: a shared retry-twice helper (`Llm/LlmRetry.cs`) absorbs transport and validation failures (spec 002 NFR-001, spec 005 NFR-001) before surfacing an error, and the Foundry/stub DI split (ADR-002) means the app, CI, and E2E tests run deterministically without any real API key or LLM flakiness. |

## Organizational Decisions

<!-- Development process, delegation, team structure decisions -->

This is a solo project (one developer, Erik Vink). Rather than team structure, the operative organizational decision is a spec-driven workflow enforced by dedicated agents/skills (see `CLAUDE.md`): Impact Map → Feature Spec → Architecture Decision Record → Implementation Plan, each stage producing a durable artifact under `docs/` before code is written. This keeps a single developer's decisions traceable and reviewable without a team to cross-check them in real time.
