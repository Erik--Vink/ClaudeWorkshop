# [ADR002] - Persona Generation Approach and Model Choice

- **Status**: Accepted
- **Date:** 2026-08-20

## Context

ADR-001 established that persona generation, conversation, and coaching nudges use Anthropic Claude via Microsoft Foundry, but deliberately left two things unresolved: which specific Claude model to call, and how to get structured persona data (name, age range, energy level, mood, interests) out of a single generation call.

Spec 002 (Get Matched with an AI Persona) needs both answered to implement `POST /api/sessions/{id}/start`. It also needs the app to remain runnable without Foundry credentials, since `dotnet run`, CI, and Playwright E2E should not require a real API key to exercise the context-selection and session flows.

## Considered options

### Model: `claude-haiku-4-5`

Fastest/cheapest tier. Persona generation is a small, single-shot structured-output task (a handful of fields), so a lighter model is plausible on cost/latency grounds. Rejected in favor of user preference for a stronger default.

### Model: `claude-opus-5`

Highest-quality tier. Considered but rejected as unnecessary cost/latency for generating a short persona description — this isn't a reasoning-heavy task.

### Model: `claude-sonnet-5` (chosen)

Mid tier — a stronger, more nuanced default than Haiku for generating varied, believable personas, at a cost/latency point still appropriate for a short per-session call. Chosen directly by the user over the cheaper default.

### Structured output: tool-use / `output_config.format`

Anthropic's native structured-output mechanisms. Rejected for this slice: heavier to wire up, and availability of some structured-output/beta features varies by platform (including Foundry), adding risk for no real benefit at this size.

### Structured output: prompted JSON + manual parse/validate (chosen)

Ask Claude, in the prompt, to return exactly one JSON object with the required fields; parse and validate it with `System.Text.Json` on the backend. Provider-portable, no beta headers, and a validation failure (e.g. fewer than 2 interests) naturally falls into the same retry path as a transport failure.

### Credential fallback: require a real key everywhere

Rejected — would block local dev, CI, and E2E runs for anyone without a provisioned Foundry key.

### Credential fallback: deterministic stub generator when no key is configured (chosen)

When `Foundry:ApiKey` is empty, the backend uses a small in-code table of realistic Dutch personas instead of calling Claude. Keeps the app fully runnable and E2E-testable with zero credentials and zero LLM flakiness; a developer with a configured key exercises the real path.

## Decision

Generate personas via a prompted-JSON call to `claude-sonnet-5` over Microsoft Foundry, parsed and validated with `System.Text.Json`, wrapped in a shared retry-twice helper, falling back to a deterministic stub generator whenever no Foundry API key is configured.

## Consequences

- The model is set via `Foundry:Model` config, not hardcoded, so it can be swapped later without a code change.
- Prompted-JSON parsing means persona validation logic (interest count, enum tokens) is plain application code, fully unit-testable without any network call.
- The retry-twice helper (`Llm/LlmRetry`) is shared infrastructure — story 005's conversation replies and story 009's nudge detection reuse it rather than reimplementing retry logic.
- The stub/Foundry split means the exact same code path is not exercised in every environment — CI and local dev without a key never call the real model, so integration issues with the real Foundry API can only surface when a real key is present (accepted risk for MVP velocity).
- Sonnet-tier calls cost and latency more than Haiku would have for this specific task; acceptable given persona quality matters for the app's core "believable practice partner" experience.

## More information

- `docs/architecture/adr/001-llm-provider-for-persona-and-conversation.md`
- `docs/specs/002-get-matched-with-persona.md`
- `docs/plans/FEAT-002-get-matched-with-persona.md`
