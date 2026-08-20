# 8. Cross-cutting Concepts

## Domain Model

The domain lives in `backend/IceBreaker.Api/Domain/` and is small and deliberately closed: four entities/value types (`PracticeSession`, `Persona`, `Message`, `SocialContext`) plus a static catalog (`SocialContextCatalog`).

- **`PracticeSession`** (`Domain/PracticeSession.cs`) is the aggregate root. It owns exactly one `Persona` (1:1, attached once via `AttachPersona`) and any number of `Message`s (1:many, appended via `AddUserMessage`/`AddPersonaMessage`). A session always has a `SocialContextKey` (`Context`), assigned at creation and never changed.
- **`Persona`** (`Domain/Persona.cs`) belongs to exactly one session (`SessionId`) and is generated once, at session start (spec 002 §5.4). It carries a name, `AgeRange`, `EnergyLevel`, mood, and 2–4 interests, plus a `RevealedTraits` set that tracks which of its traits have been disclosed to the user via hints. Traits are exposed in a canonical reveal order (name → age range → energy level → mood → each interest) through `AllUnits()`/`RevealOne()`/`RevealAll()`.
- **`Message`** (`Domain/Message.cs`) is a single turn in the conversation: a `SessionId`, a `MessageSender` (`User` or `Persona`), content, and a `SentAt` timestamp. Messages are read back off the session sorted by `SentAt` (`PracticeSession.Messages`).
- **`SocialContext`** (`Domain/SocialContext.cs`) is a plain record (`Key`, `Label`, `Description`, `IsActive`) describing one of a fixed, closed set of practice scenarios. **`SocialContextCatalog`** (`Domain/SocialContextCatalog.cs`) is the single source of truth for that set (`Werkvergadering`, `Feestje`, `Netwerkevent`, `EersteWerkdag`) — it is explicitly *not* a database table (see FEAT-001 plan decision 2), just an in-memory list registered as a singleton in DI. It also owns the mapping between the internal `SocialContextKey` enum and the lowercase/snake_case "wire key" strings (`werkvergadering`, `eerste_werkdag`, …) used in the API and stored in the database.

**Shared entity convention.** Every EF Core-mapped entity (`PracticeSession`, `Persona`, `Message`) follows the same shape: a private parameterless constructor (required for EF materialization, with a comment saying so), all settable state exposed as `{ get; private set; }`, and a `public static Create...` factory method that is the *only* way application code can construct a valid instance. The factory enforces invariants and throws a dedicated typed exception on violation — e.g. `Persona.Create` throws `PersonaValidationException` if the name/mood are blank or if `interests.Count` is outside `[2, 4]`; `Message.Create` throws `MessageValidationException` on blank content; `PracticeSession.CreateDraft` simply stamps a new `Id`, the given `Context`, `Status = Draft`, and `CreatedAt = UtcNow`. This keeps invalid states unrepresentable — there is no public setter path that bypasses validation.

**Session lifecycle.** `PracticeSession.Status` is a `SessionStatus` enum state machine with three states and one-way transitions:

```
Draft --AttachPersona()--> Active --EndByUser()/EndByPersona()--> Completed
```

- `Draft`: created by `CreateDraft`, has a context but no persona yet.
- `Active`: entered via `AttachPersona(persona)`, which throws `InvalidSessionTransitionException` if the session isn't `Draft` or already has a persona. Only `Active` sessions accept user messages (`AddUserMessage` throws otherwise).
- `Completed`: entered via the private `End(SessionEndedBy)` helper (exposed as `EndByUser()`/`EndByPersona()`), which throws `InvalidSessionTransitionException` unless the session is currently `Active`. `EndedBy` and `EndedAt` are always set together, atomically, by the same call — there is no code path that sets one without the other, and no code path that transitions back out of `Completed`. The session-end endpoint is written to be idempotent: ending an already-`Completed` session just returns its current state rather than re-throwing (`SessionEndpoints.cs`, `/{id}/end`).

## Security

There is **no user authentication or authorization** in this application. It is a single-user personal practice tool with no login, no accounts, and no per-user data isolation — anyone who can reach the API can create and read any session. This is an honest current gap, not a deliberate hardening decision; if the app ever moves beyond a personal tool, an auth layer would need to be added.

The one real security-relevant concern the codebase does address is **keeping the LLM provider credential server-side only**. Per ADR 001 (`docs/architecture/adr/001-llm-provider-for-persona-and-conversation.md`), the app is a web app whose browser frontend must never call the LLM provider (Claude via Microsoft Foundry) directly — the API key must never be exposed to or used from the browser. In practice:

- `backend/IceBreaker.Api/appsettings.json` ships with empty placeholders for the credential and endpoint (`"Foundry": { "ApiKey": "", "BaseUrl": "", "Model": "claude-sonnet-5", "MaxGenerationAttempts": 3 }`) — no real key is ever committed to the repo.
- The real key is only ever supplied locally via `dotnet user-secrets`, which stores it outside the repo tree (in the user's profile), or via environment/deployment configuration in a real deployment — never in a checked-in file.
- All LLM calls happen inside backend endpoint handlers (`Endpoints/SessionEndpoints.cs`, the `/start` and `/messages` routes) through `IPersonaGenerator`/`IReplyGenerator`, which the browser never talks to directly; the browser only ever calls the backend's own `/api/sessions/...` routes.

**CORS.** `Program.cs` registers a CORS policy named `AngularDev` that allows exactly one origin, `http://localhost:4200` (the Angular dev server), with `AllowAnyHeader()`/`AllowAnyMethod()`, and that policy is applied only `if (app.Environment.IsDevelopment())`. There is no CORS policy configured for any non-Development environment yet — this is scoped purely to local dev convenience, not a general cross-origin story for a deployed instance.

## Persistence

Persistence uses **EF Core with SQLite**, a single database file (`Data Source=icebreaker.db`, configured via the `ConnectionStrings:IceBreaker` setting in `appsettings.json`). The `DbContext` is `IceBreakerDbContext` (`backend/IceBreaker.Api/Data/IceBreakerDbContext.cs`), exposing three `DbSet`s: `Sessions`, `Personas`, `Messages`.

**Migrations run automatically on startup.** `Program.cs` calls `db.Database.Migrate()` inside a startup scope, guarded by `if (!app.Environment.IsEnvironment("Testing"))` — so every non-test run of the app brings the SQLite file up to the latest schema itself; there's no separate manual migration step in the normal dev/run flow. (Integration tests instead call `InitializeDatabaseAsync()` — see Testing below — against a fresh in-memory-connection SQLite database per test host.)

**Enum-as-string value converters.** Every enum-typed column (`SocialContextKey`/`Context`, `SessionStatus`, `SessionEndedBy`, `AgeRange`, `EnergyLevel`, `MessageSender`) is mapped through an EF Core `ValueConverter<TEnum, string>` that serializes to a lowercase (or, for `SocialContextKey`, a catalog-defined snake_case wire-key) string rather than the numeric enum ordinal. This is a deliberate readability choice — rows in `icebreaker.db` show `"active"`, `"feestje"`, `"eerste_werkdag"` etc. instead of opaque integers, which matters a lot when inspecting the SQLite file directly during development.

**`ValueGeneratedNever()` on every Guid primary key.** All three entities (`PracticeSession.Id`, `Persona.Id`, `Message.Id`) are configured with `entity.Property(x => x.Id).ValueGeneratedNever()`. The code comment on `Persona.Id` explains why: IDs are always app-generated up front by the entity's `Create`/`CreateDraft` factory (via `Guid.NewGuid()`), never left for the database to assign. Without `ValueGeneratedNever()`, EF Core's fixup-based Added/Modified detection for entities that are attached only via a navigation property (e.g. a `Persona` reached through `session.Persona`, never through an explicit `.Add()` call) can misclassify a pre-set, non-empty Guid key as "this already exists in the database" (or vice versa), causing incorrect insert/update behavior. Declaring the key as never-database-generated removes that ambiguity.

**JSON-column pattern for collection-valued fields.** `Persona.Interests` (`IReadOnlyList<string>`) and `Persona.RevealedTraits` (`ISet<string>`) are each mapped through a `ValueConverter` (serialize via `JsonSerializer.Serialize`/`Deserialize` to/from a single `TEXT` column) paired with a matching `ValueComparer` (defines equality, hash code, and snapshot/clone behavior so EF's change tracker can correctly detect mutations to the in-memory collection). This stores each persona's interests and reveal-state as one JSON array in one column rather than normalizing them into a separate join table — appropriate here because these are small, always-loaded-with-the-parent collections that are never queried independently.

Other persistence notes: `PracticeSession` 1:1-owns `Persona` and 1:many-owns `Messages`, both configured with `DeleteBehavior.Cascade` (deleting a session deletes its persona and messages); `Persona` has a unique index on `SessionId` (enforcing the 1:1 at the database level); `Message` has a composite index on `(SessionId, SentAt)` to support the sorted-messages read pattern.

## Logging and Monitoring

There is no structured logging framework, log aggregation, or monitoring/observability stack in this project — logging is exactly the ASP.NET Core default. `appsettings.json` and `appsettings.Development.json` both set:

```json
"Logging": {
  "LogLevel": {
    "Default": "Information",
    "Microsoft.AspNetCore": "Warning"
  }
}
```

This is the standard `dotnet new` console-logging configuration (application code logs at `Information` and above, ASP.NET Core's own framework logs are quieted to `Warning` and above). There is no Serilog/NLog, no correlation IDs, no request/response logging middleware, no metrics endpoint, and no APM/tracing integration anywhere in `Program.cs` or the endpoint code. If deeper observability is ever needed, it would be new work, not a gap-fill of something partially built.

## Error Handling

The dominant error-handling pattern is around **LLM call failures**, since persona generation and reply generation are the two operations that depend on an external, occasionally-flaky service (Microsoft Foundry / Claude). Both call sites in `Endpoints/SessionEndpoints.cs` (`/start` and `/messages`) wrap the actual generator call in the same shared helper, `LlmRetry.ExecuteAsync` (`backend/IceBreaker.Api/Llm/LlmRetry.cs`):

```csharp
public static async Task<T> ExecuteAsync<T>(
    Func<CancellationToken, Task<T>> operation,
    int maxAttempts,
    CancellationToken cancellationToken = default)
{
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try { return await operation(cancellationToken); }
        catch when (attempt < maxAttempts) { /* swallow and retry */ }
    }
    throw new InvalidOperationException("Unreachable: ...");
}
```

`maxAttempts` is config-driven via `Foundry:MaxGenerationAttempts` (default `3` in `appsettings.json` = 1 initial try + 2 retries). There is no backoff delay between attempts — the code comment notes attempts are cheap/fast, so immediate retry is fine. If every attempt fails, the original exception propagates out of `ExecuteAsync` on the last attempt.

Each endpoint catches that final exception and maps it to a specific `502 Bad Gateway` with a machine-readable error code:
- `/start`: catches and returns `ErrorResponse("PERSONA_GENERATION_FAILED")`.
- `/messages`: catches and returns `ErrorResponse("REPLY_GENERATION_FAILED")`.

Critically, **nothing is persisted on the failure path**. In `/messages`, `session.AddUserMessage(request.Content)` mutates the in-memory `PracticeSession` aggregate *before* the LLM call, but `repository.UpdateAsync` (which calls `SaveChanges`) is only reached inside the `try` block *after* a successful reply — so if `LlmRetry.ExecuteAsync` throws, the method returns straight to the `catch` and the in-memory user message is simply discarded with the request scope, never written to the database (spec 005 EC-2, called out explicitly in a code comment). The same shape applies to `/start`: `session.AttachPersona(persona)` and the corresponding `UpdateAsync` only happen after a successful generation.

Beyond the LLM path, domain invariant violations throw typed, dedicated exceptions — `InvalidSessionTransitionException` (`PracticeSession.cs`), `PersonaValidationException` (`Persona.cs`), `MessageValidationException` (`Message.cs`) — plus a `ReplyValidationException` type in the `Llm` namespace for malformed generator output. These exist and are used by domain factory methods/state transitions, but as of now **there is no global exception handler or middleware in `Program.cs`** mapping them to specific HTTP status codes; `Program.cs` registers no `UseExceptionHandler`, `IExceptionHandler`, or equivalent. Outside the two explicitly-caught LLM failure paths, an unhandled domain exception would currently surface as an unhandled-exception response (framework default), not a deliberately-designed error contract. Request-level validation that *is* handled explicitly returns plain `400`/`404`/`409` results with `ErrorResponse` codes such as `CONTEXT_REQUIRED`, `HINT_MODE_REQUIRED`, `MESSAGE_REQUIRED`, `SESSION_NOT_STARTED`, `SESSION_NOT_ACTIVE` — these are checked explicitly in the endpoint handlers before any domain exception would have a chance to be thrown.

## Configuration

Configuration follows standard ASP.NET Core layering (`appsettings.json` → `appsettings.{Environment}.json` → user secrets → environment variables), with one custom section:

```json
"Foundry": {
  "ApiKey": "",
  "BaseUrl": "",
  "Model": "claude-sonnet-5",
  "MaxGenerationAttempts": 3
}
```

bound to a strongly-typed `FoundryOptions` via `builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection("Foundry"))` in `Program.cs`, and consumed elsewhere as `IOptions<FoundryOptions>` (e.g. in `SessionEndpoints.cs` for `MaxGenerationAttempts`).

**Conditional DI based on whether a real key is configured.** `Program.cs` checks `builder.Configuration["Foundry:ApiKey"]` at startup:

```csharp
if (!string.IsNullOrWhiteSpace(builder.Configuration["Foundry:ApiKey"]))
{
    builder.Services.AddScoped<IPersonaGenerator, FoundryPersonaGenerator>();
    builder.Services.AddScoped<IReplyGenerator, FoundryReplyGenerator>();
}
else
{
    builder.Services.AddScoped<IPersonaGenerator, StubPersonaGenerator>();
    builder.Services.AddScoped<IReplyGenerator, StubReplyGenerator>();
}
```

This means the app is fully runnable with zero external credentials configured — with no `Foundry:ApiKey` set, it wires up deterministic, in-process stub generators instead of the real Foundry-backed ones, so a fresh clone of the repo can be built and run (`dotnet run`) without any secrets at all, just with stubbed persona/reply content instead of real LLM output.

Real credentials (`Foundry:ApiKey`, `Foundry:BaseUrl`) are never committed — `appsettings.json` only ever holds the empty-string placeholders shown above. Locally, the real values are supplied only through `dotnet user-secrets` (scoped to the developer's machine, outside the repo), keeping the committed config safe to check in and share.

## Testing

Three independent test layers exist, none of which ever calls the real Foundry API:

**Backend (`backend/IceBreaker.Api.Tests/`, xUnit).** Two kinds of tests live side by side:
- *Domain unit tests* — `PracticeSessionTests.cs`, `PersonaTests.cs`, `MessageTests.cs`, `SocialContextCatalogTests.cs`, `PersonaJsonTests.cs`, `ReplyJsonTests.cs`, `LlmRetryTests.cs`, `EfSessionRepositoryTests.cs` — exercise domain invariants and factory validation directly (no HTTP, no DI container beyond what a repository test needs).
- *Integration tests* — `SessionEndpointsTests.cs`, `SessionPersonaEndpointsTests.cs`, `ConversationEndpointsTests.cs` — spin up the whole ASP.NET Core pipeline through `WebApplicationFactory<Program>`, via a custom `IceBreakerApiFactory` (`backend/IceBreaker.Api.Tests/IceBreakerApiFactory.cs`). That factory: (a) repoints the `DbContext` at a throwaway, migrated real SQLite database — an in-memory-mode SQLite connection (`Data Source=:memory:`) kept open for the test host's lifetime rather than a fake/in-memory EF provider, so migrations and SQL behavior are exercised for real; and (b) exposes `PersonaGeneratorOverride`/`ReplyGeneratorOverride` properties that let individual tests swap in `FakePersonaGenerator`/`FakeReplyGenerator` (`FakePersonaGenerator.cs`, `FakeReplyGenerator.cs`) in place of the real Foundry-backed generators — so the real Foundry API is never invoked by any backend automated test, success and failure paths alike are fully controllable.

**Frontend (`frontend/src/app/**/*.spec.ts`, Jasmine/Karma).** Component and service specs — `app.component.spec.ts`, `pages/context-selection/context-selection.component.spec.ts`, `pages/session-started/session-started.component.spec.ts`, `pages/session-started/conversation/conversation.component.spec.ts`, `services/session-api.service.spec.ts` — use Angular's `HttpTestingController` to intercept and assert on outgoing HTTP calls instead of hitting a real backend.

**End-to-end (`e2e/tests/*.spec.ts`, Playwright).** `context-selection.spec.ts`, `persona-matching.spec.ts`, `practice-conversation.spec.ts` drive the real, running application stack: `e2e/playwright.config.ts` defines two `webServer` entries that are started together for the test run — `dotnet run --project ../backend/IceBreaker.Api` (real backend on `http://localhost:5256`) and `npx ng serve --proxy-config proxy.conf.json` (real Angular dev server on `http://localhost:4200`) — and tests interact with the app through a real Chrome browser (`channel: 'chrome'`) against that pair. Unlike the backend integration tests, E2E runs against whatever the backend's own startup DI configuration resolves to, so a comment in `playwright.config.ts` notes that E2E tests will trigger *real* Foundry/Claude calls if Foundry credentials happen to be configured locally when the suite runs (hence `workers: 3` — kept low to avoid hammering the real API when that's the case).

## Build and Deployment

There is **no CI/CD pipeline** — no `.github/workflows/` directory exists in this repository. All building, testing, and running is manual today:

- **Backend**: `dotnet build` / `dotnet test` from `backend/` (or the solution root), against `backend/IceBreaker.Api` (app) and `backend/IceBreaker.Api.Tests` (xUnit tests).
- **Frontend**: `ng build` / `ng test` from `frontend/` (Angular CLI build and Karma/Jasmine unit tests).
- **End-to-end**: `npx playwright test` from `e2e/`, which — per `e2e/playwright.config.ts` — launches `dotnet run --project ../backend/IceBreaker.Api` and `npx ng serve --proxy-config proxy.conf.json` itself as `webServer` processes (reusing an already-running server locally via `reuseExistingServer: !process.env['CI']`, i.e. it would only force a fresh server start in a CI environment, even though no such CI environment is wired up yet).

There is no build artifact packaging, containerization (no `Dockerfile`), or deployment target defined anywhere in the repo at this time — running the app means running `dotnet run` and `ng serve`/`ng build` locally.
