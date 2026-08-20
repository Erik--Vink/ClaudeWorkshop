# 2. Architecture Constraints

## Technical Constraints

<!-- Hardware, software, infrastructure, and technology constraints -->

| Constraint | Explanation |
| ---------- | ----------- |
| Server-side LLM calls only | The Claude/Foundry API key must never be sent to or used from the browser. All LLM calls (persona generation, conversation, coaching nudges) are brokered by the backend (see ADR-001). |
| Single Dutch locale | All user-facing text (UI chrome and generated content) is in Dutch. No multi-locale framework is used for the MVP. |
| Pinned .NET SDK version | `global.json` pins the .NET SDK to `10.0.111` with `rollForward: latestFeature`, so the backend must be built with .NET 10 (`net10.0`) — no earlier SDK is supported. |
| Fixed stack: ASP.NET Core Minimal API + Angular SPA | Backend is an ASP.NET Core Minimal API on .NET 10 (C#); frontend is a separate Angular SPA project. Two independently deployed units talking over HTTP (`docs/plans/FEAT-001-choose-social-context.md`). |
| EF Core + SQLite persistence | Sessions are persisted via EF Core against SQLite (a single `icebreaker.db` file), not an in-memory store, from the very first slice (`docs/plans/FEAT-001-choose-social-context.md`). |
| LLM calls via Microsoft Foundry, not direct Anthropic API | Claude is accessed through Microsoft Foundry (billed via Microsoft Marketplace), matching Anthropic's request/response shape but not exposing Foundry-unavailable beta features (e.g. Managed Agents, Fast Mode) (ADR-001). |
| Model pinned to `claude-sonnet-5` | Persona generation (ADR-002) and conversation replies with natural-end detection (ADR-003) both call `claude-sonnet-5` over Foundry, configured via `Foundry:Model` rather than hardcoded. |
| Prompted-JSON structured output only | LLM responses are plain prompted JSON parsed/validated with `System.Text.Json`; Anthropic's native tool-use/structured-output mechanisms are deliberately not used, since their availability varies across platforms including Foundry (ADR-002, ADR-003). |
| Credential-free runnability required | The app must run without a real Foundry API key: `dotnet run`, CI, and Playwright E2E all fall back to a deterministic stub persona/reply generator when `Foundry:ApiKey` is empty (ADR-002, ADR-003). |

## Organizational Constraints

<!-- Team structure, schedule, budget, and process constraints -->

| Constraint | Explanation |
| ---------- | ----------- |
| Solo project | Built and maintained by a single person (Erik) — no team-coordination process, code-review gate, or role separation is assumed anywhere in the workflow. |
| Same-day MVP timebox | The MVP is explicitly scoped and built as a same-day effort (`docs/plans/FEAT-001-choose-social-context.md` repeatedly justifies stack/persistence choices as "appropriate for a solo, same-day MVP"), favoring zero-setup, low-ceremony choices (e.g. SQLite over a server DB) over long-term scalability. |

## Conventions

<!-- Coding standards, documentation guidelines, naming conventions -->

| Convention | Explanation |
| ---------- | ----------- |
| Spec-driven planning pipeline | Work flows Impact Map → Feature Spec → ADR → Implementation Plan, each backed by a dedicated agent/skill (`impact-mapping`, `spec`, `record-adr`, `implementation-planner`); specs describe WHAT/WHY only, never HOW (`CLAUDE.md`). |
| Spec and ADR numbering | Feature specs are numbered `FEAT-NNN-<slug>.md` under `docs/specs/`; ADRs are numbered `NNN-title-of-the-adr.md` under `docs/architecture/adr/` and every new ADR is also added to the decision log in `docs/architecture/09-architecture-decisions.md` (`CLAUDE.md`). |
| Domain entities: private constructor + static factory + guarded invariants | Domain classes such as `Persona` and `PracticeSession` (`backend/IceBreaker.Api/Domain/`) expose a private parameterless constructor (for EF Core materialization only) plus a public static `Create`/`CreateDraft` factory that validates invariants and throws a dedicated exception type (`PersonaValidationException`, `InvalidSessionTransitionException`) on violation; state changes go through guarded instance methods rather than public setters. |
| EF Core: app-generated GUID keys | Entity `Id` properties are `Guid` values generated in the domain factory method, mapped with `.ValueGeneratedNever()` in `IceBreakerDbContext` (`backend/IceBreaker.Api/Data/IceBreakerDbContext.cs`) rather than database-generated identity columns. |
