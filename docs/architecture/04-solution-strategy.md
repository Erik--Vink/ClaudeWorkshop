# 4. Solution Strategy

<!-- Summary of fundamental decisions and solution strategies that shape the architecture -->

## Technology Decisions

<!-- Key technology choices and their rationale -->

- **Backend:** ASP.NET Core Minimal API, C# on .NET 10 (`net10.0`), pinned via a repo-root `global.json`. Chosen for a solo, same-day MVP: terse Minimal API surface, and it's the server-side broker ADR-001 requires (the Claude-via-Foundry key lives only in backend config, never in the browser).
- **Frontend:** Angular SPA (standalone components + signals), served as a separate deploy unit and calling the backend over HTTP (`HttpClient`).
- **Persistence:** EF Core + SQLite from day one (not deferred), so session-history/confidence-tracking features have durable storage without a later retrofit. A single `icebreaker.db` file; migrations applied automatically on startup.
- **LLM provider:** Anthropic Claude via Microsoft Foundry — see [ADR-001](adr/001-llm-provider-for-persona-and-conversation.md).

## Top-level Decomposition

<!-- How the system is broken down into components/modules -->

```
/backend    → ASP.NET Core Minimal API (IceBreaker.Api) — domain, EF Core data access, HTTP endpoints
/frontend   → Angular SPA (icebreaker-web) — UI, routing, API client
/e2e        → Playwright end-to-end tests driving both together
```

Full design rationale for feature 001 (the first vertical slice): `docs/plans/FEAT-001-choose-social-context.md`.

## Approaches to Achieve Quality Goals

<!-- How key quality goals from section 1 are addressed -->

| Quality Goal | Approach |
| ------------ | -------- |
|              |          |

## Organizational Decisions

<!-- Development process, delegation, team structure decisions -->
