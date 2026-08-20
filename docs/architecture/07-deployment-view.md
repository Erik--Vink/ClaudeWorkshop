# 7. Deployment View

## Infrastructure Level 1

<!-- Overview of the deployment environment -->

```
[diagram placeholder: deployment diagram showing nodes and artifacts]
```

| Node | Description |
| ---- | ----------- |
| API host | ASP.NET Core Minimal API (.NET 10), serves `/api/*`. Holds the Foundry/Claude API key server-side (never exposed to the browser). Needs a persistent volume/path for the SQLite data file (`icebreaker.db`) — this is stateful, not ephemeral. |
| SPA host | Static hosting for the built Angular SPA. In dev, the Angular dev server proxies `/api` to the API host; in a deployed environment the SPA and API are separate hosts related via CORS (a named policy on the API host). |

## Infrastructure Level 2 (if needed)

<!-- Detailed view of individual deployment nodes -->

No production deployment exists yet; this describes the local development topology only — the only environment this project currently runs in.

Two processes run side by side on the developer's machine:

- **Backend (API host)**: `dotnet run` in `backend/IceBreaker.Api`, listening on `http://localhost:5256` (see `backend/IceBreaker.Api/Properties/launchSettings.json`, profile `http`, `ASPNETCORE_ENVIRONMENT=Development`). Reads/writes the SQLite file `icebreaker.db` via the `ConnectionStrings:IceBreaker` connection string (`Data Source=icebreaker.db`, `backend/IceBreaker.Api/appsettings.json`) — a relative path resolved from the API host's working directory, i.e. co-located on the same filesystem as the API process. The `Foundry` config section (`ApiKey`, `BaseUrl`, `Model`, `MaxGenerationAttempts`) is empty in the tracked `appsettings.json`; real Foundry/Claude credentials are only ever supplied locally via `dotnet user-secrets`, never committed.
- **Frontend (SPA host)**: `npx ng serve` in `frontend/`, listening on `http://localhost:4200`. The Angular dev server proxies any `/api/*` request to the backend using `frontend/proxy.conf.json`, which targets `http://localhost:5256` (`secure: false`). This is how the SPA reaches the API without a CORS round trip in dev — the browser only ever talks to `localhost:4200`.

Local dev startup is orchestrated via `.vscode/tasks.json`:
- `backend: run` — runs `dotnet run` in `backend/IceBreaker.Api`, watches stdout for `Now listening on...` to know it's ready.
- `frontend: run` — runs `npx ng serve` in `frontend/`, watches stdout for `Application bundle generation complete...`.
- `dev: run all` — the default build task, runs both in parallel (`dependsOrder: parallel`).

E2E tests (`e2e/playwright.config.ts`) boot both servers themselves rather than relying on ones already running, via Playwright's `webServer` array:
- `dotnet run --project ../backend/IceBreaker.Api`, readiness checked against `http://localhost:5256/api/contexts`.
- `npx ng serve --proxy-config proxy.conf.json` (cwd `../frontend`), readiness checked against `http://localhost:4200`.

Both entries set `reuseExistingServer: !process.env['CI']`, so locally Playwright will reuse servers already started (e.g. via the VS Code tasks above), while in CI it always starts fresh instances. Playwright itself (`baseURL: http://localhost:4200`) runs as a test runner on the developer machine (or CI runner) driving both hosts over HTTP — it is not part of any deployed topology.

## Mapping: Building Blocks to Infrastructure

<!-- Which building blocks run on which infrastructure nodes -->

| Building Block | Infrastructure Node |
| -------------- | ------------------- |
| API Backend (ASP.NET Core Minimal API) | API host (`http://localhost:5256` in dev) |
| Frontend SPA (Angular) | SPA host (`http://localhost:4200` in dev) |
| SQLite database (`icebreaker.db`) | API host's local filesystem — co-located with the API process, not a separate node |
| E2E test runner (Playwright) | Developer machine (or CI runner) — drives both hosts over HTTP; not deployed anywhere itself |
