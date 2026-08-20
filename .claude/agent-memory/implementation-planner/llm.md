# icebreaker — LLM (Claude via Foundry) integration pattern

Established in the FEAT-002 plan (`docs/plans/FEAT-002-get-matched-with-persona.md`, 2026-08-20),
the first slice that actually calls the LLM. Specs 005 (conversation) and 009 (coaching nudge)
should reuse these seams rather than re-inventing them. Verify against actual code once 002 is built.

## Provider / SDK
- Package: **`Anthropic.Foundry`** NuGet (transitive `Anthropic`). Client
  `AnthropicFoundryClient` + `AnthropicFoundryApiKeyCredentials` (namespace `Anthropic.Foundry`).
  Confirm exact constructor via `strings ~/.nuget/packages/.../*.dll | grep -i foundry` + compiler —
  do NOT hand-fabricate. Same `Messages.Create` surface as first-party SDK.
- **Foundry-hosted Claude does NOT support** server-side refusal fallbacks, and beta structured-output
  (`output_config.format`)/strict tool-use availability is uncertain — so DON'T rely on them; use
  prompted-JSON instead (below).
- Config lives in the `Foundry` appsettings section (`ApiKey`, `BaseUrl`, `Model`, +
  `MaxGenerationAttempts`), bound to a typed `Llm/FoundryOptions`. Real key is in `dotnet user-secrets`
  only, never committed.

## Model choice — OPEN DECISION POINT
- ADR-001 says "Claude via Foundry" generically, NOT a specific model. Model is **config-driven**
  (`Foundry:Model`), never hardcoded. FEAT-002 recommends **`claude-haiku-4-5`** (small structured task,
  fast/cheap) but flags it as unconfirmed — must be confirmed by Erik + recorded in **ADR-002**.
  When planning 005/009, treat the model as a config value and reference ADR-002; don't silently pick.

## Structured-output pattern (persona gen, reusable)
- **Prompt Claude to return one JSON object, parse with `System.Text.Json`, validate, retry on invalid.**
  Chosen over tool-use/strict-schema for Foundry portability, no beta headers, easy unit testing.
  Invalid output (e.g. bad enum, wrong list size) = a validation exception feeding the same retry path
  as a transport error.
- Split into pure helpers: `Llm/PersonaPromptBuilder` (build prompt) + `Llm/PersonaJson` (parse+validate),
  unit-tested with no network.

## Seams & DI (the testability backbone)
- Domain-specific generator interface (`Llm/IPersonaGenerator`, single attempt). Endpoints depend on
  the interface, NEVER the SDK directly.
- **Conditional DI:** register `FoundryXxxGenerator` when `Foundry:ApiKey` non-empty, else a
  deterministic `StubXxxGenerator`. Lets `dotnet run` / CI / Playwright E2E run with zero credentials
  and zero LLM flakiness. Reuse this stub-vs-real split for 005/009.
- **Integration tests** swap the interface via `services.RemoveAll<IPersonaGenerator>()` + a
  `FakeXxxGenerator` (configurable succeed / fail-N-then-succeed / always-fail), mirroring the
  DbContext-repointing in `IceBreakerApiFactory`. Real Foundry is never hit in tests.

## Retry-twice (NFR shared across 002 & 005)
- `Llm/LlmRetry.ExecuteAsync<T>(op, maxAttempts, ct)` — small custom wrapper (no Polly), config-driven
  `MaxGenerationAttempts` default 3 (1 try + 2 retries). Treats transport + validation failures as
  retryable. Test it directly AND end-to-end (fail-twice-then-succeed through the endpoint).
- On exhausted failure: endpoint returns **502 + `ErrorResponse`**, leaves entity in its pre-call state
  so the user can manually retry (spec-002 EC-2). Frontend shows error + manual retry button.

## Request-flow rule (persona ready before conversation view — FR-005)
- Session creation (`POST /api/sessions`) stays LLM-free/fast (spec 001, returns Draft 201).
  A separate **`POST /api/sessions/{id}/start`** does the generation, attaches the entity, transitions
  Draft→Active, and is **idempotent** (returns existing if already Active — generate once per session).
  Frontend calls start on entering the session page, shows a loader until it resolves.
- **Hidden LLM-generated content never leaves the server**: API serializes only revealed/allowed fields.
  Same principle as the API key staying server-side (ADR-001).
