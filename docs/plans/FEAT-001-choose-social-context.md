# Implementation Plan: Choose a Social Context

**Spec:** `docs/specs/001-choose-social-context.md`
**Created:** 2026-08-20
**Status:** Draft

## Summary

Feature 001 lets a user pick one of four fixed, Dutch-labelled social contexts and start a practice session with it. This is the very first code in the `icebreaker` repo, so this plan also establishes the project's tech stack: a **two-project setup — an ASP.NET Core (C#) Minimal API backend and a separate Angular SPA frontend**. The backend owns the fixed context list, session creation, and (per ADR-001) will later broker Claude-via-Foundry calls server-side; the Angular SPA renders the Dutch selection screen and calls the API over HTTP. Sessions are persisted to a real database from day one — **EF Core with SQLite** — so stories 012–014 (session history, confidence tracking over time) have durable storage already in place rather than a later retrofit. Spec 001 needs no LLM; it builds the vertical slice (context data → persisted session-create API → selection UI → tests) plus just enough scaffolding that specs 002/005/009/012–014 slot in without rework.

## Key Design Decisions

1. **Stack = ASP.NET Core Minimal API on .NET 10 (C#) backend + Angular SPA frontend, two separate projects/deploy units.** A conventional split — Angular SPA served independently, talking to a stateless Web API — chosen for a solo, same-day MVP. The backend targets **.NET 10** (`net10.0`, the current LTS), so use the .NET 10 SDK and the latest ASP.NET Core Minimal API surface. The backend is the server-side broker ADR-001 requires (the Foundry/Anthropic key lives only in backend config, never in the browser). Minimal APIs keep the backend terse; Angular gives a batteries-included SPA with first-class HttpClient, routing, and testing.
2. **`SocialContext` stays a hardcoded catalog, NOT a DB table.** Spec 001 §5.4 makes the context set a fixed, closed, system-defined list — modelling it as an enum + in-code `SocialContextCatalog` is the honest representation and keeps it a compile-time-checked single source of truth (a `PracticeSession.Context` foreign-key-style value is validated against the catalog, not a join). It stays in one C# service, exposed via `GET /api/contexts` returning only active contexts. This satisfies NFR-002 (no external dependency for the list) and NFR-001 (<100ms — served from memory, no query); the Angular route can resolve it before rendering so the list is present on first paint. Persisting it as reference data would add a seed/migration burden for zero benefit given the closed set.
3. **Sessions are persisted to a real database from the start: EF Core + SQLite.** Rather than an in-memory dictionary, `PracticeSession` is stored via an EF Core `DbContext` behind the same `ISessionRepository` interface. **Why now:** stories 012–014 (session history + confidence tracking over time) need durable storage soon, and the user wants the DB wired up now instead of retrofitting it — a `PracticeSession` written today is a row those stories can query later. **Why SQLite:** zero server setup, a single file (`icebreaker.db`), trivial local dev on any machine, and fully supported by EF Core + migrations — ideal for a same-day solo MVP. SQL Server/Postgres would add a server/container dependency with no MVP benefit; the EF Core `DbContext` + repository abstraction makes a later provider swap (if ever needed for a hosted deploy) a one-line configuration change plus a fresh migration. Note: this changes EC-1's mechanism — the session row is durable server-side, but nothing is persisted *client-side*, so a fresh visit still starts with no context pre-selected, satisfying EC-1's user-visible intent.
4. **"Start a session" = POST creates a `draft` session with the chosen context, then the SPA navigates to a handoff route.** Activation (draft → active) requires a persona per spec 002's invariant, which is out of scope here, so 001 stops at a placeholder session screen that displays the chosen context. This is the clean hand-off point for 002.
5. **Server-side validation is the source of truth for FR-002.** The confirm button is disabled until a context is selected (UX), but `POST /api/sessions` independently rejects a missing/invalid `contextKey` with `400` (SC-003, EC-2), so double-taps and client bypass can't create partial sessions.
6. **Single-locale Dutch.** Context labels/descriptions are Dutch data returned by the API; Angular UI chrome strings live in one `nl` constants file (no ngx-translate — overkill for a single locale in an MVP).
7. **Reserved LLM seam, but no LLM code in 001.** The backend is the designated home for the future Foundry broker (a `Llm/` folder + a typed options class bound to config). No placeholder LLM classes are created in 001 — the seam is the architecture (server-only endpoints + backend config) plus reserved config keys, documented here and in planner memory.
8. **Test stack = xUnit (backend) + Jasmine/Karma (Angular unit, the CLI default) + Playwright (E2E acceptance).** Playwright E2E maps 1:1 to the Dutch Gherkin scenarios SC-001–SC-006; xUnit covers domain invariants and the endpoints via `WebApplicationFactory`; Angular component/service specs use the CLI-default Jasmine/Karma. This is the conventional, low-friction setup for each side.

## Solution Layout

```
/backend    → ASP.NET Core Minimal API (IceBreaker.Api)  + IceBreaker.Api.Tests (xUnit)
/frontend   → Angular SPA (icebreaker-web)
```

Backend dev server: `dotnet run` (Kestrel, e.g. https://localhost:5001).
Frontend dev server: `ng serve` (e.g. http://localhost:4200), proxied to the API.

## Implementation Steps

### Phase 0: Project Scaffold (one-time, establishes the stack)

- **Backend:** requires the **.NET 10 SDK** installed. `dotnet new webapi --use-minimal-apis -f net10.0 -o backend/IceBreaker.Api`; set `<TargetFramework>net10.0</TargetFramework>` in the `.csproj` and pin the SDK with a `global.json` (`"sdk": { "version": "10.0.x", "rollForward": "latestFeature" }`) at the repo root so all machines build on .NET 10. Trim the template: keep `Program.cs`, remove the weather sample. Enable nullable + implicit usings. Add a test project `dotnet new xunit -f net10.0 -o backend/IceBreaker.Api.Tests` referencing the API project and `Microsoft.AspNetCore.Mvc.Testing` (10.0.x). Minimal API validation of the request DTO can use the built-in endpoint validation available in .NET 10 rather than a third-party validator.
- **Frontend:** `ng new icebreaker-web` in `frontend/` — **standalone components** (no NgModules), routing enabled, SCSS. Set `lang="nl"` on the root `index.html`. Configure a dev **proxy** (`frontend/proxy.conf.json`) mapping `/api` → the backend origin so the SPA calls a same-origin `/api` in dev.
- **CORS (backend):** register a named CORS policy allowing the Angular dev origin (`http://localhost:4200`) with the needed methods/headers, gated to Development; call `app.UseCors(...)`. The Angular proxy handles dev, but the explicit policy documents the cross-origin contract for deployed environments where the SPA and API are separate hosts.
- **Database packages (backend):** add `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.EntityFrameworkCore.Design` (10.0.x) to the API project, and install the EF CLI (`dotnet tool install --global dotnet-ef --version 10.*`) for migrations. Add a `ConnectionStrings:IceBreaker` entry (`Data Source=icebreaker.db`) to `appsettings.json`/`appsettings.Development.json`.
- **Config seam:** add reserved (unused in 001) keys to `appsettings.json` under a `Foundry` section (`ApiKey`, `BaseUrl`, `Model`) plus `appsettings.Development.json`; do not bind or read them yet. Ensure secrets stay out of git (user-secrets/`.env`, not committed).
- **Test tooling:** add Playwright (`frontend/e2e` via `@playwright/test`, or a top-level `e2e/` project) with base URL to `ng serve`. Add `Microsoft.EntityFrameworkCore.Sqlite` to the test project so integration tests run against a real (throwaway) SQLite DB. Add solution-level scripts/README notes for `dotnet test`, `ng test`, and `npx playwright test`.

### Phase 1: Backend Domain & Model

- **`backend/IceBreaker.Api/Domain/SocialContext.cs`** — `enum SocialContextKey { Werkvergadering, Feestje, Netwerkevent, EersteWerkdag }` and a `record SocialContext(SocialContextKey Key, string Label, string Description, bool IsActive)`. Keys serialize to the spec's snake_case strings (`werkvergadering`, `feestje`, `netwerkevent`, `eerste_werkdag`) via a `JsonStringEnumConverter` + naming policy (or an explicit string `Key` on the DTO). Descriptions ≤150 chars, Dutch (FR-001, FR-005).
- **`backend/IceBreaker.Api/Domain/SocialContextCatalog.cs`** — Singleton service holding the frozen list of the four `SocialContext` records with Dutch labels/descriptions; `GetActive()` filters `IsActive`; `IsValidKey(string)` for endpoint validation. Single source of truth.
- **`backend/IceBreaker.Api/Domain/PracticeSession.cs`** — `enum SessionStatus { Draft, Active, Completed }` and an **EF Core-mapped entity** `PracticeSession` with `Guid Id`, `SocialContextKey Context`, `SessionStatus Status`, `DateTimeOffset CreatedAt`. Use a class (not a positional `record`) with a private parameterless ctor for EF plus a static `CreateDraft(SocialContextKey)` factory that sets `Guid.NewGuid()`, `Status = Draft`, `CreatedAt = now` and enforces spec 001's "context required" invariant (factory only accepts a valid key). Setters are `private`/`init` so status transitions go through methods later (002/005), keeping the entity the guardian of its invariants.

### Phase 1b: Database (EF Core + SQLite)

- **`backend/IceBreaker.Api/Data/IceBreakerDbContext.cs`** — `DbContext` with `DbSet<PracticeSession> Sessions`. In `OnModelConfiguring`/`OnModelCreating`: map `PracticeSession` (Guid PK), store `Context` and `Status` enums **as strings** (`.HasConversion<string>()`) so DB rows are human-readable and stable (`werkvergadering`, `draft`, …). No `SocialContext` table — the context set is the in-code catalog (decision 2); `Context` is just a validated string/enum column.
- **`backend/IceBreaker.Api/Repositories/ISessionRepository.cs` + `EfSessionRepository.cs`** — Interface (`Task<PracticeSession> CreateAsync(...)`, `Task<PracticeSession?> FindByIdAsync(Guid)`); implementation uses the injected `IceBreakerDbContext` (`Add` + `SaveChangesAsync`, `FindAsync`). Registered **scoped** (matching the `DbContext` lifetime — replaces the earlier singleton in-memory design).
- **Initial migration:** `dotnet ef migrations add InitialCreate` produces `Data/Migrations/*` (the `PracticeSessions` table). **Apply at startup** via `db.Database.Migrate()` in `Program.cs` (guarded so tests can opt out) so a fresh clone gets a ready `icebreaker.db` with no manual step — appropriate for a solo MVP. Add `icebreaker.db` (and `-wal`/`-shm`) to `.gitignore`.

### Phase 2: API Layer

- **`backend/IceBreaker.Api/Contracts/`** — DTO `record`s: `SocialContextDto(string Key, string Label, string Description)`, `CreateSessionRequest(string? ContextKey)`, `SessionResponse(Guid Id, string Context, string Status, DateTimeOffset CreatedAt)`.
- **`backend/IceBreaker.Api/Endpoints/ContextEndpoints.cs`** — Extension method mapping a **route group** `app.MapGroup("/api/contexts")`: `MapGet("/")` returns `SocialContextCatalog.GetActive()` mapped to `SocialContextDto[]` (FR-001, FR-005). Returns an empty array cleanly when none active (supports EC-3 empty-state on the client).
- **`backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs`** — Route group `app.MapGroup("/api/sessions")`: `MapPost("/")` async handler takes `CreateSessionRequest`; if `ContextKey` is null or `!catalog.IsValidKey`, return `Results.BadRequest(new { error = "CONTEXT_REQUIRED" })` (FR-002, SC-003, EC-2); else `PracticeSession.CreateDraft`, persist via `await ISessionRepository.CreateAsync(...)` (writes a DB row), return `Results.Created($"/api/sessions/{id}", sessionResponse)` (201). `MapGet("/{id:guid}")` async-loads the session via `FindByIdAsync` and returns it or `404` (backs the placeholder screen lookup).
- **`Program.cs`** — Register services: `SocialContextCatalog` (singleton — immutable in-code data), `IceBreakerDbContext` via `AddDbContext(o => o.UseSqlite(connectionString))`, `ISessionRepository` → `EfSessionRepository` (**scoped**). Configure JSON enum serialization, add the CORS policy, run `db.Database.Migrate()` on startup, and call the two endpoint-mapping extension methods. All endpoints are server-only, establishing the broker pattern for future LLM routes.

### Phase 3: Frontend (Angular SPA)

- **`frontend/src/app/i18n/nl.ts`** — Central Dutch UI-string constants (screen title, confirm button "Sessie starten", validation message "Kies eerst een context om te starten", empty-state message for EC-3, session-started heading).
- **`frontend/src/app/models/`** — TypeScript interfaces mirroring the DTOs (`SocialContext`, `PracticeSession`, `CreateSessionRequest`).
- **`frontend/src/app/services/session-api.service.ts`** — Injectable service using `HttpClient`: `getContexts()` → `GET /api/contexts`; `createSession(contextKey)` → `POST /api/sessions`. Provide `HttpClient` via `provideHttpClient()` in `app.config.ts`.
- **`frontend/src/app/pages/context-selection/context-selection.component.ts`** — **Standalone component** using **signals**: loads contexts on init (via the service, or a route resolver), holds `selectedKey` as a signal, renders each context as a selectable radio-card showing label + description (FR-001, FR-005, SC-006). Changing selection before confirm just updates the signal (FR-004, SC-005). "Sessie starten" button disabled until a selection exists and while a request is in flight (guards EC-2). On confirm: `createSession`, then `router.navigate(['/oefensessie', id])` (SC-002). Shows the validation message on a 400. Renders the empty-state message when the contexts list is empty (EC-3).
- **`frontend/src/app/pages/session-started/session-started.component.ts`** — **Standalone** placeholder "sessie gestart" screen: takes the `:id` route param, fetches the session via the service, shows the chosen context label. Documented hand-off point for spec 002 (persona) and 005 (chat). Shows a not-found state if the id is unknown.
- **`frontend/src/app/app.routes.ts`** — Routes: `''` → redirect to `oefensessie/nieuw`; `oefensessie/nieuw` → `ContextSelectionComponent`; `oefensessie/:id` → `SessionStartedComponent`. Wired through `provideRouter` in `app.config.ts`.

### Phase 4: Tests

- **`backend/IceBreaker.Api.Tests/SocialContextCatalogTests.cs`** (xUnit) — Exactly four contexts with the required keys/labels; every description ≤150 chars; `GetActive` filters `IsActive`; `IsValidKey` accepts/rejects correctly.
- **`backend/IceBreaker.Api.Tests/PracticeSessionTests.cs`** (xUnit) — `CreateDraft` produces `Status = Draft`, a non-empty `Guid`, a `CreatedAt`, and the given context.
- **`backend/IceBreaker.Api.Tests/EfSessionRepositoryTests.cs`** (xUnit) — Round-trips a `PracticeSession` through `EfSessionRepository` backed by a **real SQLite connection** (`Data Source=:memory:` kept open for the test, or a temp file). Asserts `CreateAsync` persists and `FindByIdAsync` reads back the same context/status, and that enums are stored as strings. Real SQLite (not the EF in-memory provider) is chosen so tests exercise the actual SQL/relational behavior the app ships with — simpler to trust for a same-day MVP than reasoning about in-memory-provider quirks.
- **`backend/IceBreaker.Api.Tests/SessionEndpointsTests.cs`** (xUnit + `WebApplicationFactory`) — Custom factory overrides the `DbContext` registration to point at a throwaway SQLite DB (open in-memory connection or temp file), migrated per test run. `POST /api/sessions` with a valid key → 201 + a persisted draft session (assert the row exists / is fetchable via `GET`); with missing/invalid key → 400 and no row written (FR-002, SC-003, EC-2). `GET /api/contexts` → the four Dutch contexts.
- **`frontend/src/app/services/session-api.service.spec.ts`** (Jasmine/Karma + `HttpTestingController`) — Verifies request URLs/bodies and response mapping for `getContexts` and `createSession` (incl. 400 handling).
- **`frontend/src/app/pages/context-selection/context-selection.component.spec.ts`** (Jasmine/Karma) — Button disabled with no selection; selecting updates the signal; confirm calls the service and navigates; empty list shows the empty-state (EC-3).
- **`e2e/context-selection.spec.ts`** (Playwright) — One test per Gherkin scenario:
  - SC-001: list shows the four Dutch contexts.
  - SC-002: select "Feestje" + confirm → navigates to a started session showing "Feestje".
  - SC-003: confirm with nothing selected → blocked + validation message shown, no navigation.
  - SC-005: select "Netwerkevent" then "Eerste werkdag" before confirm → selection updates, no session started.
  - SC-006: each context row shows its example description.
  - (SC-004 is owned by spec 002 — note it as out of scope here.)
- **`e2e/empty-state.spec.ts`** (Playwright, optional) — With all contexts inactive (via a test config/flag on the backend), the empty-state message renders instead of a blank screen (EC-3).

## File Inventory

### New Files

**Backend scaffold / config**
- `global.json` — pins the .NET 10 SDK for reproducible builds.
- `backend/IceBreaker.Api/IceBreaker.Api.csproj` — API project (`TargetFramework net10.0`).
- `backend/IceBreaker.Api/Program.cs` — DI registration, CORS, JSON config, endpoint mapping.
- `backend/IceBreaker.Api/appsettings.json`, `appsettings.Development.json` — config incl. reserved (unused) `Foundry` section.
- `backend/IceBreaker.Api.Tests/IceBreaker.Api.Tests.csproj` — xUnit test project.

**Backend domain / data / repositories**
- `backend/IceBreaker.Api/Domain/SocialContext.cs` — key enum + record.
- `backend/IceBreaker.Api/Domain/SocialContextCatalog.cs` — singleton catalog + helpers (single source of truth; not a DB table).
- `backend/IceBreaker.Api/Domain/PracticeSession.cs` — EF-mapped session entity, status enum, `CreateDraft` factory + invariant.
- `backend/IceBreaker.Api/Data/IceBreakerDbContext.cs` — EF Core DbContext (`DbSet<PracticeSession>`, enum-as-string mapping).
- `backend/IceBreaker.Api/Data/Migrations/*` — EF Core `InitialCreate` migration (generated; `PracticeSessions` table).
- `backend/IceBreaker.Api/Repositories/ISessionRepository.cs` — async repository interface (swappable seam).
- `backend/IceBreaker.Api/Repositories/EfSessionRepository.cs` — EF Core/SQLite-backed impl (scoped).

**Backend API**
- `backend/IceBreaker.Api/Contracts/` — DTO records (`SocialContextDto`, `CreateSessionRequest`, `SessionResponse`).
- `backend/IceBreaker.Api/Endpoints/ContextEndpoints.cs` — `GET /api/contexts` route group.
- `backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs` — `POST /api/sessions`, `GET /api/sessions/{id}` route group.

**Frontend**
- `frontend/` — Angular CLI scaffold (`angular.json`, `package.json`, `tsconfig*.json`, `src/index.html` with `lang="nl"`, `src/main.ts`, `src/app/app.config.ts`).
- `frontend/proxy.conf.json` — dev proxy `/api` → backend.
- `frontend/src/app/i18n/nl.ts` — Dutch UI strings.
- `frontend/src/app/models/*.ts` — DTO interfaces.
- `frontend/src/app/services/session-api.service.ts` — HttpClient API service.
- `frontend/src/app/pages/context-selection/context-selection.component.{ts,html,scss}` — selection screen.
- `frontend/src/app/pages/session-started/session-started.component.{ts,html,scss}` — placeholder started screen (hand-off to 002/005).
- `frontend/src/app/app.routes.ts` — routes.

**Tests**
- `backend/IceBreaker.Api.Tests/SocialContextCatalogTests.cs`
- `backend/IceBreaker.Api.Tests/PracticeSessionTests.cs`
- `backend/IceBreaker.Api.Tests/EfSessionRepositoryTests.cs`
- `backend/IceBreaker.Api.Tests/SessionEndpointsTests.cs`
- `frontend/src/app/services/session-api.service.spec.ts`
- `frontend/src/app/pages/context-selection/context-selection.component.spec.ts`
- `e2e/context-selection.spec.ts`
- `e2e/empty-state.spec.ts`

### Modified Files

- `.gitignore` — Ignore `bin/`, `obj/`, `frontend/node_modules/`, `frontend/dist/`, `.angular/`, Playwright `test-results/`/`playwright-report/`, local secrets/`appsettings.*.local.json`, and the SQLite DB files (`icebreaker.db`, `icebreaker.db-wal`, `icebreaker.db-shm`). Migration source files under `Data/Migrations/` are committed.
- `docs/architecture/04-solution-strategy.md` — Record the chosen stack (ASP.NET Core Minimal API + Angular, two projects; EF Core + SQLite persistence) and top-level decomposition.
- `docs/architecture/02-architecture-constraints.md` — Add the Dutch-localization and server-side-LLM-broker constraints (referenced by specs, not duplicated).
- `docs/architecture/07-deployment-view.md` — Note the two deploy units (SPA host + API host), the CORS relationship, and the API's SQLite data file (a stateful volume/path the API host must persist).
- *(Recommended follow-up, not blocking 001)* create ADRs for the stack choice, the EF Core + SQLite persistence choice, and Dutch localization (spec 001 open question #1), then log all three in `docs/architecture/09-architecture-decisions.md`.

## Testing Strategy

- **Backend domain (xUnit):** Pure logic — fast, no mocks. Assert the fixed context set, ≤150-char descriptions, active-filtering, key validation, and the session factory/invariant (spec 001 §5.4).
- **Backend persistence (xUnit + real SQLite):** `EfSessionRepositoryTests` round-trips a session through a throwaway SQLite DB (open `:memory:` connection or temp file), asserting the row persists and enums store as strings. Real SQLite over the EF in-memory provider so tests match shipped relational behavior.
- **Backend endpoints (xUnit + WebApplicationFactory):** In-process host with the `DbContext` repointed to a throwaway migrated SQLite DB. Assert 201/400 and that a row is written on success / no row on invalid input (fresh DB per test host).
- **Angular unit (Jasmine/Karma):** `HttpTestingController` for the API service; component specs for selection state, disabled-button logic, navigation on confirm, and the empty-state.
- **E2E (Playwright):** Drive the real `ng serve` + `dotnet run` pair; each Dutch Gherkin scenario becomes one test, asserting on Dutch text so localization regressions fail loudly. Traceable to SC-001–SC-006.
- **Edge cases:** EC-2 (double-tap start) — button disabled in-flight plus server-side 400; EC-3 (all contexts inactive) — empty-state E2E; EC-1 (no cross-visit *client* persistence) — the session row is durable server-side, but nothing is persisted client-side and no session is auto-restored, so a fresh visit starts with no context pre-selected.
- **Out of scope here:** SC-004 (persona behaviour) belongs to spec 002; no persona/LLM tests in this slice.

## Migration Notes

- **Persistence:** EF Core + SQLite is set up from 001 so stories 012–014 (history, confidence tracking) have durable storage without a retrofit. Later specs extend the same `DbContext`: 002 adds a `Persona` (owned/related entity + `PracticeSession.PersonaId`), 005 adds a `Message` entity (`DbSet<Message>`, one-to-many to `PracticeSession`) and session-status/`endedBy`/`endedAt` columns. Each change is a new EF migration (`dotnet ef migrations add ...`) applied on startup — the `ISessionRepository` interface and existing call sites stay stable; add a `MessageRepository` alongside for 005. If a hosted deploy ever needs a server DB, swap `UseSqlite` → `UseNpgsql`/`UseSqlServer` and regenerate migrations; the repository/DbContext abstraction contains the blast radius.
- **LLM broker:** Specs 002/005/009 add backend endpoints that call Claude via Foundry using a `Llm/` folder + typed options bound to the reserved `Foundry` config section (`ApiKey`/`BaseUrl`/`Model`). Use the official Anthropic .NET path/HTTP client; the key stays backend-only per ADR-001 — no client-side LLM calls, ever.
- **Localization:** Single Dutch locale via the `nl` constants file + Dutch API content. If multi-locale is ever required, migrate to Angular i18n or ngx-translate; until then, no framework overhead. Recording the Dutch-UI decision as a formal ADR resolves spec 001 open question #1.
- **CORS/deploy:** Dev uses the Angular proxy; deployed, the SPA and API are separate hosts, so keep the named CORS policy and drive allowed origins from config per environment.
- **Backwards compatibility / feature flags:** None needed — greenfield. `SocialContext.IsActive` already provides a data-level switch to hide a context without a code change or migration.
