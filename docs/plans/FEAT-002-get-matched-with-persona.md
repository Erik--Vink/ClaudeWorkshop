# Implementation Plan: Get Matched with an AI Persona

**Spec:** `docs/specs/002-get-matched-with-persona.md`
**Created:** 2026-08-20
**Status:** Draft

## Summary

Add on-the-fly AI persona generation to a practice session. When the user lands on the
session page, the frontend calls a new `POST /api/sessions/{id}/start` endpoint that generates
a context-appropriate persona via Claude-on-Foundry (ADR-001), persists it one-to-one against
the `PracticeSession`, and transitions the session `Draft → Active`. All persona traits stay
server-side and hidden by default; a `POST /api/sessions/{id}/hints` endpoint reveals trait
units one-at-a-time or all-at-once. Generation is wrapped in a shared retry-twice helper and,
when no Foundry key is configured, falls back to a deterministic stub so dev/CI/E2E run without
credentials.

## Key Design Decisions

1. **Persona generation is its own endpoint (`POST /sessions/{id}/start`), not part of session creation.**
   `POST /api/sessions` stays exactly as spec 001 shipped it (creates a fast, LLM-free `Draft`,
   returns 201) so all existing 001 endpoint/E2E tests stay green and session creation never
   blocks on the LLM. The frontend calls `start` on entering the session page and shows a
   loading state until it returns — this is where FR-005 ("persona complete before the
   conversation view") is enforced, and where EC-2 (manual retry after total failure) lives.

2. **`start` is idempotent.** A persona is generated once per session (domain rule: fresh per
   session, never regenerated on re-navigation). If the session is already `Active` with a
   persona, `start` returns the existing one without calling the LLM. This makes page refresh /
   re-entry safe and keeps SC-002-style success criteria (exactly one persona per session) true.

3. **`IPersonaGenerator` is the single test seam.** Endpoints depend on `IPersonaGenerator`, never
   on the Anthropic SDK directly. Integration tests (`WebApplicationFactory`) swap in a fake — the
   real Foundry client is never hit in tests, exactly like the existing DbContext-repointing
   pattern in `IceBreakerApiFactory`.

4. **Deterministic stub fallback when no key is configured.** DI registers `FoundryPersonaGenerator`
   when `Foundry:ApiKey` is non-empty, otherwise `StubPersonaGenerator` (a small per-context table
   of realistic Dutch personas). This lets `dotnet run`, Playwright E2E, and CI run with zero
   credentials and zero LLM flakiness, while a developer with a user-secret key exercises the real
   path. It also keeps the 001 E2E deterministic now that visiting the session page triggers
   generation.

5. **Structured output via prompted JSON + `System.Text.Json` parse/validate — not tool-use or
   `output_config.format`.** Persona generation is a small, single-shot structured task. Prompting
   Claude to return one JSON object and parsing it is provider-portable (works identically on
   Foundry, no beta headers, no availability caveats), trivially unit-testable in isolation, and
   makes EC-4 (interests < 2) a plain validation failure that feeds the same retry path as EC-1.
   Tool-use/strict-schema was considered but rejected as heavier and Foundry-availability-sensitive
   for no benefit at this size.

6. **Retry-twice is a shared, config-driven helper (`Llm/LlmRetry`), not inline.** NFR-001 (retry up
   to 2×) recurs in spec 005; per stack memory we centralize it now. `LlmRetry.ExecuteAsync` runs up
   to `MaxGenerationAttempts` (default 3 = 1 try + 2 retries), treating both transport errors and
   validation failures as retryable. No Polly dependency — a ~20-line wrapper keeps the dependency
   surface minimal and the unit test trivial.

7. **Hidden trait values never leave the server.** The API only ever serializes *revealed* trait
   units (unit + Dutch label + value). Hidden traits are omitted from every response, so the browser
   physically cannot show what hasn't been hinted (SC-003 / success criterion SC-003 by construction,
   not by frontend discipline). `revealedTraits` is authoritative on the server.

8. **Canonical reveal order for one-at-a-time.** `name → ageRange → energyLevel → mood →
   interest[0..n]`. Each interest is its own unit (FR-006 / domain model: 3 interests ⇒ 7 units).
   Reveal-one reveals the next still-hidden unit in this order; reveal-all reveals every remaining
   unit. Re-requesting a hint when nothing remains is a 200 no-op with a "nothing left" flag (EC-3).

9. **Model choice is deferred to config + a new ADR — recommend `claude-haiku-4-5`.** ADR-001 says
   "Claude via Foundry" without naming a model, and the user has not confirmed one. Persona
   generation is a small structured-output task, so the fast/cheap tier is the right default:
   **recommended `claude-haiku-4-5`**. It is set via `Foundry:Model` config (never hardcoded), so it
   is swappable without a code change. **This must be confirmed with the user and recorded in
   ADR-002 before merge** (see Open Decisions). Do not silently bake a model into code.

10. **FR-004 (trait-consistent conversational behavior) is realized in spec 005, not here.** Spec 002
    only generates and persists internally-consistent traits and seeds a persona `SystemPromptSeed`
    string that 005's conversation endpoint will use. SC-004 / SC-004b (reply tone) are conversation
    scenarios and are explicitly deferred to 005; this plan stores the traits that make them possible.

## Implementation Steps

### Phase 1: Database & Backend Model

1. **Add the `Anthropic.Foundry` NuGet package** to `backend/IceBreaker.Api/IceBreaker.Api.csproj`
   (pulls transitive `Anthropic`). Confirm the exact `AnthropicFoundryClient` /
   `AnthropicFoundryApiKeyCredentials` constructor signature against the installed package with
   `strings ~/.nuget/packages/anthropic.foundry/*/lib/*/*.dll | grep -i foundry` and let the compiler
   confirm — do not hand-fabricate constructor args.

2. **`Domain/Persona.cs`** — new EF-mapped entity mirroring the `PracticeSession` style (private
   setters, static factory, guarded invariants):
   - Enums `AgeRange { Twintiger, Dertiger, Veertiger, Vijftiger, Zestigplus }` and
     `EnergyLevel { Laag, Gemiddeld, Hoog }`.
   - Properties: `Id (Guid)`, `SessionId (Guid)`, `Name (string)`, `AgeRange`, `EnergyLevel`,
     `Mood (string)`, `Interests (IReadOnlyList<string>)`, `RevealedTraits (ISet<string>)`,
     `SystemPromptSeed (string)` (a short Dutch description consumed by spec 005).
   - Factory `Persona.Create(Guid sessionId, string name, AgeRange, EnergyLevel, string mood,
     IReadOnlyList<string> interests, string systemPromptSeed)` — validates `interests.Count` in
     2..4 and non-empty name/mood, throws `PersonaValidationException` otherwise (this is what
     EC-4 trips). `RevealedTraits` starts empty.
   - Methods: `IReadOnlyList<TraitUnit> AllUnits()` (canonical order), `RevealAll()`,
     `RevealOne()` (returns the newly revealed unit or null if none left), `IsFullyRevealed`.
     A `TraitUnit` value record: `(string Unit, string Value)` where `Unit` ∈
     `{name, age_range, energy_level, mood, interest}` and interests carry an index internally
     (`interest:0`…) so reveal is deterministic and idempotent.

3. **`Domain/PracticeSession.cs`** — extend (do NOT rebuild):
   - Add `public Persona? Persona { get; private set; }` navigation.
   - Add `void AttachPersona(Persona persona)` that sets the persona and transitions
     `Draft → Active` (guards: throws if not `Draft` or persona already set — enforces "generated
     once, at session start").

4. **`Data/IceBreakerDbContext.cs`** — add `DbSet<Persona> Personas` and configure:
   - `AgeRange`/`EnergyLevel` via string `ValueConverter` (same pattern as `SessionStatus`, stored
     as the Dutch wire tokens `twintiger`, `laag`, …).
   - `Interests` and `RevealedTraits` persisted as JSON `string` columns via a `ValueConverter` +
     `ValueComparer` (serialize with `System.Text.Json`). Keeps it single-table, no join needed.
   - One-to-one `PracticeSession` → `Persona` (`HasOne(s => s.Persona).WithOne().HasForeignKey<Persona>("SessionId")`).

5. **EF migration** — `dotnet ef migrations add AddPersona` (produces
   `Data/Migrations/<timestamp>_AddPersona.cs` + snapshot update). Applied automatically on startup
   by the existing `db.Database.Migrate()` in `Program.cs`. No data backfill needed (existing draft
   sessions simply have no persona until started).

6. **`Repositories/ISessionRepository.cs` / `EfSessionRepository.cs`** — keep the interface stable;
   ensure `FindByIdAsync` eager-loads the persona (`.Include(s => s.Persona)`), and add
   `Task UpdateAsync(PracticeSession session, CancellationToken)` (just `SaveChangesAsync`) so the
   `start`/`hints` endpoints can persist reveal-set and status changes.

### Phase 2: API Layer (persona generation + endpoints)

7. **`Llm/FoundryOptions.cs`** — typed options bound to the existing `Foundry` config section
   (`ApiKey`, `BaseUrl`, `Model`, plus new `int MaxGenerationAttempts = 3`). Bind in `Program.cs`
   with `builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection("Foundry"))`.

8. **`Llm/IPersonaGenerator.cs`** — `Task<Persona> GenerateAsync(Guid sessionId, SocialContextKey
   context, CancellationToken ct)`. Single attempt; throws on transport error or invalid output.

9. **`Llm/PersonaPromptBuilder.cs` + `Llm/PersonaJson.cs`** — pure, side-effect-free helpers:
   - `PersonaPromptBuilder.Build(SocialContext context)` returns the system + user prompt asking
     Claude, **in Dutch**, to invent one realistic person appropriate to the given context and
     return **only** a JSON object: `{ "naam", "leeftijdscategorie" (enum), "energieniveau" (enum),
     "stemming", "interesses" (2–4), "gedragsbeschrijving" }`. It injects the context label +
     description from `SocialContextCatalog` (FR-001) and enumerates the allowed enum tokens.
   - `PersonaJson.Parse(string json, Guid sessionId)` extracts the JSON object (tolerant of
     surrounding prose), validates enum tokens + interest count, and returns a `Persona` via the
     domain factory. Throws `PersonaValidationException` on any deviation (EC-4). Fully unit-testable
     with no network.

10. **`Llm/FoundryPersonaGenerator.cs`** — implements `IPersonaGenerator`: constructs
    `AnthropicFoundryClient` from `FoundryOptions`, calls `Messages.Create` with `Model =
    options.Model`, `MaxTokens ≈ 1024`, the built prompt, extracts the text block, delegates to
    `PersonaJson.Parse`. No retry here (that is the decorator's job). Uses adaptive thinking defaults
    per the SDK; no beta features.

11. **`Llm/StubPersonaGenerator.cs`** — implements `IPersonaGenerator` with a small deterministic
    per-context table of Dutch personas (2–4 interests each), context-appropriate (e.g. `Feestje` →
    high energy). Used when no key is configured; also handy as a fixture reference.

12. **`Llm/LlmRetry.cs`** — `static Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> op,
    int maxAttempts, CancellationToken ct)`: try up to `maxAttempts`, swallow+retry on exception,
    rethrow the last exception when exhausted. Shared with spec 005.

13. **`Program.cs` DI wiring** — register generator conditionally:
    ```
    if (!string.IsNullOrWhiteSpace(builder.Configuration["Foundry:ApiKey"]))
        builder.Services.AddScoped<IPersonaGenerator, FoundryPersonaGenerator>();
    else
        builder.Services.AddScoped<IPersonaGenerator, StubPersonaGenerator>();
    ```
    Register `FoundryOptions`. (Tests override `IPersonaGenerator` regardless.)

14. **`Contracts/Contracts.cs`** — add DTOs:
    - `PersonaSummaryDto(int TotalTraitUnits, int RemainingHiddenCount, IReadOnlyList<RevealedTraitDto> Revealed)`
    - `RevealedTraitDto(string Unit, string Label, string Value)` — `Label` is the Dutch label
      (`Naam`, `Leeftijd`, `Energieniveau`, `Stemming`, `Interesse`).
    - Extend `SessionResponse` with `PersonaSummaryDto? Persona`.
    - `HintRequest(string? Mode)` — `"all"` | `"one"`.
    - `HintResponse(IReadOnlyList<RevealedTraitDto> Revealed, IReadOnlyList<RevealedTraitDto> NewlyRevealed, int RemainingHiddenCount, bool NothingLeft)`.

15. **`Endpoints/SessionEndpoints.cs`** — add two routes to the existing `/api/sessions` group and a
    mapper `ToPersonaSummary(Persona)` that emits only revealed units:
    - `POST /{id:guid}/start` → load session (404 if missing). If already `Active` with persona,
      return `200` with existing summary (idempotent). Else call
      `LlmRetry.ExecuteAsync(ct => generator.GenerateAsync(id, session.Context, ct),
      options.MaxGenerationAttempts, ct)`; on success `session.AttachPersona(persona)`,
      `UpdateAsync`, return `200` `SessionResponse`. On exhausted failure return `502`
      `ErrorResponse("PERSONA_GENERATION_FAILED")` and leave the session `Draft` (EC-2 — user can
      retry).
    - `POST /{id:guid}/hints` → load session (404). If no persona/not `Active`, `409`
      `ErrorResponse("SESSION_NOT_STARTED")`. Parse `Mode` (`400 HINT_MODE_REQUIRED` if invalid).
      `all` → `RevealAll()`; `one` → `RevealOne()`. Persist. Return `200 HintResponse`
      (`NothingLeft = true`, empty `NewlyRevealed` when already fully revealed — EC-3).
    - Extend `ToResponse` to include the persona summary.

### Phase 3: Frontend

16. **`src/app/models/persona.ts`** — `RevealedTrait { unit; label; value }`,
    `PersonaSummary { totalTraitUnits; remainingHiddenCount; revealed: RevealedTrait[] }`,
    `HintResponse { revealed; newlyRevealed; remainingHiddenCount; nothingLeft }`. Add
    `persona?: PersonaSummary` to `PracticeSession` in `models/practice-session.ts`.

17. **`src/app/services/session-api.service.ts`** — add:
    - `startSession(id): Observable<PracticeSession>` → `POST /api/sessions/{id}/start`.
    - `requestHint(id, mode: 'all' | 'one'): Observable<HintResponse>` → `POST /api/sessions/{id}/hints`.

18. **`src/app/pages/session-started/`** — extend the existing page (keep the route
    `oefensessie/:id` and the `Sessie gestart` heading + context label so the spec-001 E2E stays
    green). New behavior with signals:
    - `status = signal<'generating' | 'ready' | 'error' | 'notFound'>('generating')`.
    - On init: resolve id → `startSession(id)`. While pending show a Dutch "persona wordt
      gegenereerd…" loader (FR-005). On success store `persona` signal (`ready`). On error →
      `error` state with a **manueel opnieuw proberen** button that re-calls `startSession` (EC-2).
    - Persona block: with no revealed traits, render the "onzichtbaar aanwezige persona" state — a
      hint button `Vraag een hint` (FR-003 / SC-003) and nothing else.
    - Hint control: on click, present the two choices **Alles onthullen** / **Eén onthullen**;
      each calls `requestHint`. Append `newlyRevealed` to the displayed list; when `nothingLeft`
      show the Dutch "er is niets meer te onthullen" message (EC-3 / SC-008). Hide the hint action
      when `remainingHiddenCount === 0`.

19. **`src/app/i18n/nl.ts`** — extend `sessionStarted` (or add a `persona` block) with:
    `generating`, `generationError`, `retry`, `hintButton`, `revealAll`, `revealOne`,
    `nothingLeft`, and the trait labels `Naam / Leeftijd / Energieniveau / Stemming / Interesse`
    (labels are also sent by the API; keep the frontend copy for the hint-choice UI chrome only).

20. **Routing** — no route change (still `oefensessie/:id`). No new route needed for spec 002.

### Phase 4: Tests

21. **Backend unit tests (xUnit):**
    - `PersonaTests` — reveal ordering, reveal-one idempotence, single-interest reveal, unit
      counting (2–4 interests ⇒ 6–8 units), `revealedTraits` empty by default, one-directional
      reveal, `AttachPersona` guards (only from `Draft`, only once).
    - `PersonaJsonTests` — valid JSON → persona; interests < 2 / bad enum / missing field →
      `PersonaValidationException` (EC-4); tolerant of surrounding prose.
    - `LlmRetryTests` — fails twice then succeeds ⇒ succeeds in 3 attempts; always fails ⇒ throws
      after `maxAttempts`; succeeds first try ⇒ 1 attempt.

22. **Backend integration tests (`WebApplicationFactory`, real SQLite, fake `IPersonaGenerator`):**
    Add a `FakePersonaGenerator` (configurable: succeed / fail N-then-succeed / always-fail) and a
    `SessionPersonaEndpointsTests` class following `SessionEndpointsTests` conventions, registering
    the fake via `services.RemoveAll<IPersonaGenerator>()`:
    - `start` success ⇒ 200, session `active`, persona present, **zero revealed traits**, correct
      `totalTraitUnits`.
    - `start` fail-twice-then-succeed ⇒ 200 (retry helper works end-to-end).
    - `start` always-fail ⇒ 502 `PERSONA_GENERATION_FAILED`, session stays `draft` (EC-2).
    - `start` twice ⇒ second call returns the same persona, generator invoked once (idempotence).
    - `hints` `all` ⇒ every unit revealed; `one` ⇒ exactly one, in canonical order, single interest.
    - `hints` when fully revealed ⇒ 200 `nothingLeft`, empty `newlyRevealed` (EC-3).
    - `hints` before `start` ⇒ 409 `SESSION_NOT_STARTED`.
    - `GET /sessions/{id}` after partial reveal ⇒ only revealed values serialized.

23. **Frontend unit tests (Jasmine/Karma + `HttpTestingController`):**
    - service: `startSession` / `requestHint` hit the right URLs + methods.
    - component: `generating → ready` transition; hint-all reveals all; hint-one appends one;
      `nothingLeft` message; error state renders retry and re-calls `startSession`.

24. **E2E (Playwright, `e2e/tests/persona-matching.spec.ts`, one test per Dutch `SC-*`, stub
    generator active):**
    - SC-003: on the session page no trait values are visible; a hint action is required.
    - SC-006: choosing **Alles onthullen** shows all trait units.
    - SC-007: choosing **Eén onthullen** shows exactly one more unit; a revealed interest shows one
      interest, not the list.
    - SC-008: requesting a hint when everything is revealed shows the "niets meer te onthullen"
      message.
    - SC-005: the loader appears then the matched view renders (persona ready before content).
    - SC-001 is asserted indirectly (a persona/hint affordance exists for the chosen context).
      SC-004 / SC-004b (reply tone) are deferred to spec 005 and noted in the spec file as
      out-of-scope here.
    - Keep the existing `e2e/tests/context-selection.spec.ts` green (session page still shows
      `Sessie gestart` + the context label).

## File Inventory

### New Files

- `backend/IceBreaker.Api/Domain/Persona.cs` — Persona entity, `AgeRange`/`EnergyLevel` enums, `TraitUnit`, reveal logic, validation exception.
- `backend/IceBreaker.Api/Llm/FoundryOptions.cs` — typed options for the `Foundry` config section.
- `backend/IceBreaker.Api/Llm/IPersonaGenerator.cs` — generation seam.
- `backend/IceBreaker.Api/Llm/FoundryPersonaGenerator.cs` — Claude-via-Foundry implementation.
- `backend/IceBreaker.Api/Llm/StubPersonaGenerator.cs` — deterministic no-key fallback.
- `backend/IceBreaker.Api/Llm/PersonaPromptBuilder.cs` — builds the Dutch generation prompt.
- `backend/IceBreaker.Api/Llm/PersonaJson.cs` — parse + validate JSON → Persona.
- `backend/IceBreaker.Api/Llm/LlmRetry.cs` — shared retry-twice helper (reused by spec 005).
- `backend/IceBreaker.Api/Data/Migrations/<timestamp>_AddPersona.*` — EF migration + snapshot.
- `backend/IceBreaker.Api.Tests/PersonaTests.cs` — domain reveal/invariant tests.
- `backend/IceBreaker.Api.Tests/PersonaJsonTests.cs` — parser/validation tests.
- `backend/IceBreaker.Api.Tests/LlmRetryTests.cs` — retry-helper tests.
- `backend/IceBreaker.Api.Tests/SessionPersonaEndpointsTests.cs` — start/hints endpoint tests.
- `backend/IceBreaker.Api.Tests/FakePersonaGenerator.cs` — test double for `IPersonaGenerator`.
- `frontend/src/app/models/persona.ts` — persona/hint DTO interfaces.
- `e2e/tests/persona-matching.spec.ts` — Playwright SC-* scenarios for spec 002.
- `docs/architecture/adr/002-persona-generation-approach.md` — **new ADR** (see Open Decisions).

### Modified Files

- `backend/IceBreaker.Api/IceBreaker.Api.csproj` — add `Anthropic.Foundry` package reference.
- `backend/IceBreaker.Api/Domain/PracticeSession.cs` — add `Persona` nav + `AttachPersona`.
- `backend/IceBreaker.Api/Data/IceBreakerDbContext.cs` — `DbSet<Persona>` + mapping (enum + JSON converters, one-to-one).
- `backend/IceBreaker.Api/Repositories/ISessionRepository.cs` / `EfSessionRepository.cs` — include persona on load, add `UpdateAsync`.
- `backend/IceBreaker.Api/Endpoints/SessionEndpoints.cs` — `POST /start`, `POST /hints`, persona summary in `ToResponse`.
- `backend/IceBreaker.Api/Contracts/Contracts.cs` — persona/hint DTOs, extend `SessionResponse`.
- `backend/IceBreaker.Api/Program.cs` — bind `FoundryOptions`, conditional `IPersonaGenerator` registration.
- `backend/IceBreaker.Api/appsettings.json` — add `Foundry:Model` default + `Foundry:MaxGenerationAttempts` (real key stays in user-secrets — do NOT commit it).
- `frontend/src/app/services/session-api.service.ts` — `startSession`, `requestHint`.
- `frontend/src/app/models/practice-session.ts` — add optional `persona`.
- `frontend/src/app/pages/session-started/session-started.component.ts` / `.html` / `.scss` — generation loader, persona/hint UI, error+retry.
- `frontend/src/app/i18n/nl.ts` — persona/hint Dutch chrome + trait labels.
- `docs/architecture/09-architecture-decisions.md` — add the ADR-002 row.
- `docs/architecture/08-cross-cutting-concepts.md` — document the LLM call + retry-twice convention (referenced by spec 005).

## Testing Strategy

- **Isolate the LLM behind `IPersonaGenerator`.** Every integration test swaps a `FakePersonaGenerator`
  in via `services.RemoveAll<IPersonaGenerator>()`, exactly mirroring the DbContext-repointing already
  in `IceBreakerApiFactory`. The real Foundry client is never called in any automated test.
- **Test the three risky pieces in isolation, at unit level:** JSON parsing/validation (`PersonaJson`),
  the retry helper (`LlmRetry`), and the reveal state machine (`Persona`). These are pure and fast.
- **Test the retry path end-to-end** with a fake that fails twice then succeeds, so the endpoint +
  helper wiring is proven, not just the helper.
- **Persistence uses real SQLite** (`:memory:` per host) per stack convention — never the EF in-memory
  provider — so the JSON-column converters and one-to-one mapping are genuinely exercised.
- **E2E runs against the stub generator** (no key in CI) for deterministic, context-appropriate
  personas; one Playwright test per Dutch `SC-*` scenario.
- **Edge cases to cover:** EC-1/EC-4 (invalid or failed generation → retry), EC-2 (all retries fail →
  502 + frontend manual retry, session stays Draft), EC-3 (hint when fully revealed → no-op),
  idempotent `start`, `hints` before `start` (409), and the "hidden values never serialized" guarantee.

## Migration Notes

- **DB:** additive migration only (`AddPersona` — new `Personas` table + one-to-one FK). No backfill;
  pre-existing `Draft` sessions simply carry no persona until started. Applied on startup by the
  existing `Migrate()` call.
- **Backwards compatibility:** `POST /api/sessions` and `GET /api/sessions/{id}` keep their spec-001
  contracts (the new `persona` field is nullable/additive). Existing 001 endpoint + E2E tests remain
  valid; the session page keeps its `Sessie gestart` heading + context label.
- **Secrets:** the real Foundry key lives only in `dotnet user-secrets` (never in tracked
  appsettings). `appsettings.json` gains a `Foundry:Model` default and `MaxGenerationAttempts` only.
  With an empty key the app auto-uses `StubPersonaGenerator`, so the repo builds and runs for anyone
  without credentials.
- **No feature flag needed** — the stub/Foundry split is driven purely by presence of the key.

## Open Decisions (resolve before/at implementation)

1. **Claude model id (owner: Erik).** Recommended default **`claude-haiku-4-5`** — persona generation
   is a small structured-output task where the fast/cheap tier is appropriate; it is config-driven
   (`Foundry:Model`) and swappable without code. **Confirm with the user** and record in
   **ADR-002** (persona-generation approach: prompted-JSON + validate + retry-twice, stub fallback,
   chosen model). This is the only decision that should block merge.
2. **Persona generation latency target** is still open in the spec (§10 Q1). Not blocking for this
   slice; the retry helper + loader tolerate multi-second generation. Revisit when 005 adds turn-by-turn latency budgets.
