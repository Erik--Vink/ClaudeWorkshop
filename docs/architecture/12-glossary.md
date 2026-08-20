# 12. Glossary

<!-- Domain and technical terms used throughout the documentation -->

| Term | Definition |
| ---- | ---------- |
| IceBreaker | The product: a personal practice tool — a low-stakes social flight simulator — where people who feel awkward in social settings pick a context, meet an AI persona, practice the conversation, and get coached, so they build real confidence before it counts in the real world. |
| PracticeSession | The aggregate representing one practice attempt, identified by a `SocialContextKey`; moves through the lifecycle `Draft` → `Active` (once a `Persona` is attached) → `Completed` (once ended). |
| SocialContext | A fixed, predefined social situation to practice for — `Werkvergadering`, `Feestje`, `Netwerkevent`, or `EersteWerkdag` — served from an in-code `SocialContextCatalog`, not a database table or user-editable list. |
| Persona | The AI-generated practice partner for one `PracticeSession`; has a Name, AgeRange, EnergyLevel, Mood, and Interests, generated once at session start and never regenerated for the lifetime of the session. |
| TraitUnit | A single separately revealable piece of persona information — name, age range, energy level, mood, or one individual interest (each interest is its own unit) — identified by a unit key (`name`, `age_range`, `energy_level`, `mood`, `interest:<n>`). |
| RevealedTraits | The set of `TraitUnit` keys already revealed for a `Persona`; all trait units are hidden by default and only added to this set via the hints action, one at a time or all at once. |
| Message | A single conversational turn in a `PracticeSession`, authored by `Sender` (`User` or `Persona`), ordered by `SentAt`. |
| EndedBy | Records how a `PracticeSession` was completed: `User` (the user manually ended it) or `Persona` (a natural conversational goodbye detected during reply generation). |
| SystemPromptSeed | The short Dutch behavioral description generated alongside a `Persona`, reused as grounding context for every subsequent reply generated in that session. |
| IPersonaGenerator | The LLM-integration seam for generating a `Persona`; implemented by `FoundryPersonaGenerator` (real, Foundry-backed) and `StubPersonaGenerator` (deterministic, no credentials required). |
| IReplyGenerator | The LLM-integration seam for generating a persona's in-character reply (and detecting a natural conversation end); implemented by `FoundryReplyGenerator` (real, Foundry-backed) and `StubReplyGenerator` (deterministic, no credentials required). |
| Nudge | A coaching message generated when a user's message triggers stall (`vastgelopen_gesprek`) or flat-question (`vlakke_vraag`) detection; shown alongside, never in place of, the persona's normal reply. |
| Microsoft Foundry | The hosting layer through which Anthropic's Claude models are called for persona generation, in-character replies, and coaching-nudge detection; the backend brokers every call so the API key never reaches the browser. |
| ADR | Architecture Decision Record — a single-decision document under `docs/architecture/adr/`, logged in the decision table in `docs/architecture/09-architecture-decisions.md`. |
