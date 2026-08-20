# [ADR001] - LLM Provider for Persona Generation, Conversation, and Coaching Nudges

- **Status**: Accepted
- **Date:** 2026-08-20

## Context

Specs 002 (Get Matched with an AI Persona), 005 (Have a Practice Conversation), and 009 (Real-Time Coaching Nudge) each depend on "an LLM capability" without naming a provider — that decision was deliberately deferred out of the specs (WHAT/WHY, not HOW) to this ADR.

The app needs an LLM for three distinct jobs: generating a unique, context-appropriate persona (name, traits) on the fly; producing in-character conversational replies consistent with that persona; and judging conversation quality in real time to detect stalled exchanges or flat questions for coaching nudges. The app is a web app, so whichever provider is chosen, the API key must be held server-side — the browser will never call the LLM provider directly, to avoid exposing credentials.

Erik already has both an OpenAI account and an actively-used Anthropic Claude API key via Microsoft Foundry.

## Considered options

### OpenAI (GPT-5)

Capable general-purpose model. Erik has an account, but it is not currently used elsewhere in his stack — adopting it here would be a net-new integration.

### Local/open-source LLM (e.g. Llama)

No per-token cost and full control over hosting. Weaker persona realism and conversational nuance than a frontier hosted model, and adds hosting/ops complexity that isn't justified for an MVP.

### Claude via Microsoft Foundry (chosen)

Erik already has an active Foundry-hosted Anthropic key in use elsewhere, so there's no new account or billing setup. Claude's strengths in instruction-following and nuanced behavioral judgment fit this app's hardest problems well: staying in-character with consistent mood/energy, and judging whether a question is "flat" or a conversation has "stalled." Calling it via Foundry uses the same request/response shape as calling Anthropic directly, at the same first-party pricing (billed through the Microsoft Marketplace).

## Decision

Use Anthropic's Claude models, accessed via Microsoft Foundry, as the LLM provider for persona generation, in-character conversation, and coaching-nudge detection.

## Consequences

- No new account or billing setup is required — Erik's existing Foundry key covers this project.
- Claude's strength at nuanced, instruction-following judgment directly benefits the hardest features (persona trait consistency, stall/flat-question detection for story 009).
- The request/response shape matches calling Anthropic's API directly, so migrating off Foundry to direct Anthropic API access later (if ever needed) requires minimal code changes.
- LLM usage is billed through the Microsoft Marketplace rather than directly to Anthropic or OpenAI.
- All three LLM-dependent stories (002, 005, 009) become coupled to Foundry's availability — a Foundry outage blocks core app functionality (persona generation, chat, and coaching).
- The backend must broker every LLM call (browser → backend → Foundry → backend → browser); the API key must never be sent to or used from the browser.
- Some newer Anthropic beta features (e.g. Managed Agents, Fast Mode) are not available on Foundry. Not needed today, but a constraint if those become relevant later.

## More information

- `docs/specs/002-get-matched-with-persona.md`
- `docs/specs/005-have-a-practice-conversation.md`
- `docs/specs/009-real-time-coaching-nudge.md`
