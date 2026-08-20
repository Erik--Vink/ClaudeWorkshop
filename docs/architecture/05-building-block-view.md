# 5. Building Block View

## Level 1: Overall System

The system is a single practice-conversation app: an Angular SPA talks to an ASP.NET Core
minimal-API backend over HTTP/JSON; the backend persists session state in SQLite via EF Core
and delegates persona/reply generation to a swappable LLM integration layer. Playwright E2E
tests drive the whole stack (frontend + backend) end to end.

```
+-------------------------+        HTTP/JSON        +--------------------------------------+
|   Frontend SPA          |  ---------------------> |   API Backend (ASP.NET Core Minimal   |
|   (Angular, frontend/)  |  <---------------------  |   API, backend/IceBreaker.Api/)        |
+-------------------------+                          +----------------+-----------------------+
                                                                       |
                                                     +-----------------+-----------------+
                                                     |                                   |
                                          +----------v----------+           +------------v-------------+
                                          |  Persistence          |           |  LLM Integration Layer    |
                                          |  (SQLite via EF Core, |           |  (Llm/, Foundry/Claude or  |
                                          |  Data/)               |           |  deterministic stub)       |
                                          +-----------------------+           +---------------------------+

                     [E2E Tests (Playwright, e2e/) drive both Frontend SPA and API Backend]
```

| Building Block | Description |
| -------------- | ----------- |
| Frontend SPA (`frontend/src/app/`) | Angular standalone-component SPA with two routed pages (context selection, session-started) plus an embedded conversation component; talks to the backend exclusively through `services/session-api.service.ts`. |
| API Backend (`backend/IceBreaker.Api/`) | ASP.NET Core minimal-API app exposing `/api/contexts` and the full `/api/sessions` lifecycle (create, get, start, hints, messages, end); composition root is `Program.cs`. |
| Domain / Session Aggregate (`backend/IceBreaker.Api/Domain/`) | The `PracticeSession` aggregate root (Draft → Active → Completed) plus its owned `Persona` and `Message` entities and the fixed, in-code `SocialContextCatalog`. |
| LLM Integration Layer (`backend/IceBreaker.Api/Llm/`) | Abstracts persona/reply generation behind `IPersonaGenerator`/`IReplyGenerator`, with a real Claude-via-Foundry implementation and a deterministic no-key stub implementation selected at startup. |
| Persistence (`backend/IceBreaker.Api/Data/`) | EF Core `IceBreakerDbContext` over SQLite, with enum-as-string value converters and app-generated (`ValueGeneratedNever()`) Guid primary keys; schema evolves via 3 migrations under `Data/Migrations/`. |
| E2E Tests (`e2e/`) | Playwright test suite (`tests/*.spec.ts`, one file per feature) whose `playwright.config.ts` boots both the `dotnet run` backend and the Angular dev server as `webServer` entries. |

## Level 2: Component Details

### Session Aggregate: `Domain/` + `Endpoints/SessionEndpoints.cs`

**Purpose.** Owns the entire lifecycle of a practice conversation: creating a session against a
fixed social context, generating/attaching a persona, revealing persona traits as hints,
exchanging chat messages, and ending the session (by user or by the persona itself).

**Interfaces.** `SessionEndpoints.MapSessionEndpoints` maps `/api/sessions` as a minimal-API
group:
- `POST /api/sessions` — create a Draft session for a validated `SocialContextKey` (`Contracts/Contracts.cs` DTOs; `ErrorResponse("CONTEXT_REQUIRED")` on an invalid/unknown context key).
- `GET /api/sessions/{id}` — fetch current session state.
- `POST /api/sessions/{id}/start` — idempotent: generates and attaches a `Persona` via `IPersonaGenerator` if one isn't already attached; transitions Draft → Active.
- `POST /api/sessions/{id}/hints` — reveals one (`mode: "one"`) or all (`mode: "all"`) remaining persona traits; requires a persona to already exist (409 `SESSION_NOT_STARTED` otherwise).
- `POST /api/sessions/{id}/messages` — appends a user message, calls `IReplyGenerator` for the persona's reply, appends it, and ends the session if the reply signals `EndsConversation`; requires an Active session (409 `SESSION_NOT_ACTIVE`).
- `POST /api/sessions/{id}/end` — idempotent terminal transition to Completed, `EndedBy = User`.

**Contained building blocks.**
- `Domain/PracticeSession.cs` — the aggregate root; a plain EF-mapped class (not just a DTO) that guards its own invariants in code (e.g. `AttachPersona` throws `InvalidSessionTransitionException` unless `Status == Draft`; `AddUserMessage`/`AddPersonaMessage` require `Status == Active`). Tracks `Status` (Draft/Active/Completed), `EndedBy` (User/Persona), `EndedAt`, and owns its `Persona` and `_messages` collection.
- `Domain/Persona.cs` — the generated persona (name, age range, energy level, mood, 2–4 interests) plus a `RevealedTraits` hint-reveal state machine (see Level 3).
- `Domain/Message.cs` — a single chat turn (`User` or `Persona` sender, content, timestamp); validates non-empty content.
- `Domain/SocialContext.cs` / `SocialContextCatalog.cs` — a fixed, closed set of 4 Dutch social contexts (Werkvergadering, Feestje, Netwerkevent, Eerste werkdag) held as an in-code list, deliberately *not* a database table (see FEAT-001 plan decision 2); provides wire-key parsing/validation used by the endpoints.
- `Repositories/ISessionRepository` + `EfSessionRepository` — the single repository abstraction over the whole aggregate (`CreateAsync`/`FindByIdAsync`/`UpdateAsync`); `FindByIdAsync` eagerly includes `Persona` and `Messages`.
- Persistence failure handling: on `/messages`, if `IReplyGenerator` throws, nothing is persisted because `UpdateAsync` (i.e. `SaveChanges`) is never called — the in-memory user message is discarded with the request scope.

### LLM Integration Layer: `Llm/`

**Purpose.** Decouples the session domain from any specific LLM provider, and makes the whole
app runnable without credentials (dev/CI/E2E) via a deterministic stub.

**The Foundry/stub seam.** `Program.cs` wires the DI registration conditionally at startup:
if `Foundry:ApiKey` is configured, `FoundryPersonaGenerator`/`FoundryReplyGenerator` (real Claude
calls via Microsoft Foundry, per ADR-001/ADR-002) are registered against `IPersonaGenerator`/
`IReplyGenerator`; otherwise `StubPersonaGenerator`/`StubReplyGenerator` are registered instead.
Callers (the session endpoints) only ever depend on the two interfaces, so no endpoint code
branches on which implementation is active.

**Interfaces.**
- `IPersonaGenerator.GenerateAsync(sessionId, context, ct) -> Persona` — single attempt; retry is the caller's job.
- `IReplyGenerator.GenerateAsync(persona, history, userMessage, ct) -> GeneratedReply` — `GeneratedReply` carries `Content` plus an `EndsConversation` flag the reply generator can set to naturally end the conversation (ADR-003).

**Contained building blocks.**
- `FoundryPersonaGenerator` / `FoundryReplyGenerator` — build a prompt (`PersonaPromptBuilder`/`ReplyPromptBuilder`), call Claude through `AnthropicFoundryClient`, and parse the JSON response back into domain objects (`PersonaJson`/`ReplyJson`).
- `StubPersonaGenerator` / `StubReplyGenerator` — deterministic, no-network implementations; the persona stub returns one fixed, hand-written Dutch persona per social context (e.g. "Daan" for Werkvergadering, "Sanne" for Feestje).
- `LlmRetry.ExecuteAsync` — shared retry-twice-and-give-up helper (no backoff) used by both `/start` and `/messages` endpoint handlers, configured via `FoundryOptions.MaxGenerationAttempts` (default 3).
- `FoundryOptions` — bound from the `Foundry` configuration section (`ApiKey`, `BaseUrl`, `Model`, `MaxGenerationAttempts`); an empty/missing `ApiKey` is exactly the switch that selects the stub path in `Program.cs`.
- On generation failure after retries, endpoints return 502 with `ErrorResponse("PERSONA_GENERATION_FAILED")` or `ErrorResponse("REPLY_GENERATION_FAILED")`.

### Frontend Page Structure: `frontend/src/app/`

**Purpose.** A small, two-route Angular SPA (standalone components, no NgModules) that walks
the user through picking a context, watching persona generation, and holding a chat
conversation.

**Routing** (`app.routes.ts`): `''` redirects to `oefensessie/nieuw`; `oefensessie/nieuw` →
`ContextSelectionComponent`; `oefensessie/:id` → `SessionStartedComponent`.

**Contained building blocks.**
- `pages/context-selection/` — loads `GET /api/contexts`, lets the user pick one, and calls `createSession` on confirm, navigating to `/oefensessie/{id}` on success (client-side validation error if nothing is selected).
- `pages/session-started/` — on init, calls `startSession` (triggers persona generation server-side) and `getContexts` in parallel via `forkJoin`; drives a `generating` / `ready` / `error` / `notFound` view-state signal; owns the persona-hint UI (`openHintChoices`/`requestHint`, mirroring the `/hints` endpoint's `all`/`one` modes) and embeds the conversation component, passing it the session's initial messages/status.
- `pages/session-started/conversation/` — the chat loop: message list, a composer bound to a `draft` signal, `send()`/`retryFailed()` around `sendMessage`, and `end()` around `endSession`; tracks `sendPending` and a `failedContent` signal so a failed send can be retried without retyping.
- `services/session-api.service.ts` — the single HTTP client wrapping every backend endpoint (`getContexts`, `createSession`, `getSession`, `startSession`, `requestHint`, `sendMessage`, `endSession`); every page/component goes through this service, never `HttpClient` directly.
- `models/` — TS interfaces (`social-context.ts`, `practice-session.ts`, `persona.ts`, `message.ts`) mirroring the backend's `Contracts/Contracts.cs` DTOs.
- `i18n/nl.ts` — all Dutch UI strings centralized in one file; there is no i18n framework, single locale only.

Note: `docs/specs/009-real-time-coaching-nudge.md` exists as a spec but has no corresponding
implementation anywhere in `frontend/` or `backend/` — it is not yet built.

## Level 3: Internal Structure (if needed)

### Persona trait-reveal state machine (`Domain/Persona.cs`)

A persona's traits are revealed progressively as hints rather than all at once, and the reveal
state is itself part of the persisted entity (`RevealedTraits: ISet<string>`), so it survives
across requests.

- `AllUnits()` returns the canonical, fixed reveal order: `name` → `age_range` → `energy_level`
  → `mood` → one `interest:{index}` unit per interest (2–4 of them). Each unit is a
  `TraitUnit(Unit, Value)` record; unit keys are stable string constants (`Persona.NameUnit`,
  `AgeRangeUnit`, `EnergyLevelUnit`, `MoodUnit`, `InterestUnitPrefix`).
- `RevealOne()` walks `AllUnits()` in order and reveals (adds to `RevealedTraits`) the first
  unit not yet revealed, returning it — or `null` if everything is already revealed. This is
  what backs the `/api/sessions/{id}/hints` endpoint's `mode: "one"`.
- `RevealAll()` reveals every unit at once, backing `mode: "all"`.
- `IsFullyRevealed` / `RevealedUnits()` derive read-only views from `RevealedTraits` vs.
  `AllUnits()`; the `/hints` endpoint uses these to compute `remainingHiddenCount` and the
  `nothingLeft` flag (true once nothing new was revealed by this call and nothing remains
  hidden), and `SessionEndpoints.LabelFor` maps each unit key to a Dutch display label
  (e.g. `AgeRangeUnit` → "Leeftijd") for the API response.
- Persistence: `RevealedTraits` is stored as a JSON-serialized string column via a dedicated
  EF Core `ValueConverter`/`ValueComparer` pair in `IceBreakerDbContext.OnModelCreating`, since
  EF has no native `ISet<string>` column mapping.
