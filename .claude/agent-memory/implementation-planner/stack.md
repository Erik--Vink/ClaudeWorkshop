# icebreaker — Tech Stack & Conventions

Chosen stack for this project, confirmed by the user and recorded in the first plan
(`docs/plans/FEAT-001-choose-social-context.md`, 2026-08-20).
NOTE: An earlier draft of this file proposed Next.js/React — that was REJECTED by the user. The
real stack is C# ASP.NET Core Minimal API + Angular, two separate projects. Verify against the actual
repo before relying on these — as of 2026-08-20 NO app code was scaffolded yet; grep/ls to confirm.

## Chosen stack (two separate projects/deploy units)
- **Backend:** ASP.NET Core Minimal API in **C# on .NET 10** (`net10.0`, TargetFramework). Pin the SDK via a
  repo-root `global.json` (`10.0.x`, `rollForward: latestFeature`); test projects also target `net10.0`.
  Terse `MapGet`/`MapPost` endpoints grouped with `app.MapGroup(...)`; can use .NET 10's built-in Minimal API
  request validation. This is the server-side broker for Claude-via-Foundry per ADR-001 — the Foundry key lives
  only in backend config (`Foundry` section / user-secrets), never in the browser.
- **Frontend:** **Angular SPA** — standalone components (no NgModules) + signals, SCSS, Angular Router, `HttpClient`.
- **Database:** **EF Core + SQLite** from day one (file `icebreaker.db`, provider `UseSqlite`). Chosen for zero-setup,
  file-based, trivial local dev on a same-day solo MVP. Set up NOW (not deferred) because stories 012–014
  (session history + confidence tracking) need durable storage soon — the user wants the DB wired up rather than
  retrofitted. Swap to Npgsql/SqlServer only for a hosted deploy; the DbContext + repository abstraction contains the change.
- The two talk over HTTP: dev uses an Angular proxy (`/api` → backend); deployed they are separate hosts, so a
  named backend **CORS** policy allows the SPA origin (config-driven per environment).
- **Tests:** xUnit + `WebApplicationFactory` (backend, DbContext repointed to a throwaway SQLite DB — use REAL SQLite
  `:memory:`/temp file, not the EF in-memory provider), Jasmine/Karma + `HttpTestingController` (Angular unit,
  CLI default), Playwright (E2E, one test per Dutch Gherkin `SC-*` scenario).

## Solution layout
```
/backend   IceBreaker.Api (Minimal API) + IceBreaker.Api.Tests (xUnit)
/frontend  icebreaker-web (Angular CLI)
/e2e       Playwright acceptance tests
```

## Backend conventions
- `Domain/` — enums + `record` entities + factories/invariants (e.g. `SocialContext`, `PracticeSession`, `SocialContextCatalog`).
- `Data/` — `IceBreakerDbContext` (EF Core) + `Data/Migrations/*` (committed). Enums stored as strings
  (`.HasConversion<string>()`). Migrations applied on startup via `db.Database.Migrate()`. `SocialContext` is NOT a
  table — it's the in-code catalog (fixed closed list per spec 001 §5.4); `PracticeSession.Context` is a validated enum column.
- `Repositories/` — `ISessionRepository` (async) interface + `EfSessionRepository` (uses the DbContext), registered
  **scoped**. Extend the same DbContext for later entities: 002 `Persona`, 005 `Message` (+ session status/endedBy/endedAt),
  each via a new EF migration — interface and call sites stay stable.
- `Contracts/` — DTO `record`s (requests/responses); enum keys serialize to snake_case strings
  (`werkvergadering, feestje, netwerkevent, eerste_werkdag`) via `JsonStringEnumConverter`.
- `Endpoints/` — one static class per resource exposing an extension method that maps a `MapGroup("/api/...")`.
- Reserved LLM seam: a `Llm/` folder + typed options bound to the `Foundry` config section (created in 002, not 001).

## Frontend conventions
- Standalone components under `src/app/pages/<feature>/`; services under `src/app/services/`; DTO interfaces under `src/app/models/`.
- Providers via `app.config.ts` (`provideRouter`, `provideHttpClient`). Routes in `app.routes.ts`.
- Dutch path segments (e.g. `oefensessie/nieuw`, `oefensessie/:id`).
- UI chrome strings in `src/app/i18n/nl.ts`; no i18n framework (single locale MVP).

## Project-wide rules
- **All user-facing text is Dutch** (specs 001/002/005/009). Context labels/descriptions are Dutch DATA from the API;
  UI chrome from the `nl` constants file.
- **Server-side validation is the source of truth** (e.g. FR-002: POST rejects missing/invalid contextKey with 400,
  independent of the disabled-button UX).
- **Static/lookup data has no DB** — served from an in-memory catalog service (meets "no external service" NFRs).
- **Auto-retry-twice on LLM generation failure** recurs in specs 002 & 005 — spec 005 recommends centralizing it in
  arc42 §8. Plan one shared helper (backend Polly or a small wrapper) when 002 is built.
- `appsettings` reserves a `Foundry` section (`ApiKey`, `BaseUrl`, `Model`), unused until 002.

## Entity evolution (do not rebuild — extend)
- `PracticeSession`: 001 = `Id, Context, Status(Draft/Active/Completed), CreatedAt` — EF-mapped, persisted to SQLite from 001.
  002 adds `Persona`. 005 adds `EndedBy, EndedAt`, fully uses `Status`, introduces `Message` (new DbSet, one-to-many).
  Each = a new EF migration on the existing DbContext.
- `SocialContext`: fixed closed enum (`werkvergadering, feestje, netwerkevent, eerste_werkdag`), `IsActive` flag for hiding.
