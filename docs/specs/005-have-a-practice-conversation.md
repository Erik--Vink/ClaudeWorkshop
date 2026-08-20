# Feature Specification: Have a Practice Conversation

<!--
  TEMPLATE INSTRUCTIONS
  =====================
  Fill in each section focusing on WHAT the feature does and WHY — not HOW it should
  be implemented.

  Usage:
  - One spec per feature or functional slice
  - Store in docs/specs/ and version-control alongside your code
  - Use [NEEDS CLARIFICATION: question] markers for unresolved decisions (max 3)
  - Remove optional sections that don't apply — don't leave them as N/A
  - Reference your arc42 architecture docs where relevant rather than duplicating them
-->

## 1. Overview

| Field           | Value                                      |
| --------------- | ------------------------------------------ |
| Feature ID      | 005                                         |
| Status          | Draft                                       |
| Author          | Erik Vink                                   |
| Created         | 2026-08-20                                  |
| Last updated    | 2026-08-20                                  |
| Epic / Parent   | Story Map — "Have a practice conversation" (docs/product/story-map.md) |
| Arc42 reference | 5. Building Block View; 6. Runtime View; 8. Crosscutting Concepts |

### 1.1 Problem Statement

Without an actual back-and-forth chat loop, context selection and persona generation are just setup with no core experience — there's nothing to actually rehearse. The user needs a real conversational exchange with the persona to practice social interaction.

### 1.2 Goal

The user can send messages back and forth with the generated persona in a mini chat. The session ends either when the user chooses to end it, or when the persona naturally concludes the conversation (e.g., says goodbye) based on how the conversation has gone. The chat log remains visible and readable after the session ends.

### 1.3 Non-Goals

- Icebreaker question cards (covered by stories 006–008)
- Coaching nudges/hints on what to say (covered by stories 009–011)
- Confidence tracking/session history (covered by stories 012–014)
- Persona generation itself (covered by story 002 — already specced)
- Persona trait hint requests (a separate concern from the conversation itself)

## 2. User Stories

### US-005: Have a practice conversation

**As a** user in an active practice session,
**I want** to chat back and forth with the persona,
**so that** I can rehearse a real conversational interaction.

## 3. Functional Requirements

| ID     | Requirement                                                                                                          | Priority | User Story |
| ------ | ------------------------------------------------------------------------------------------------------------------- | -------- | ---------- |
| FR-001 | The system shall let the user send text messages to the persona within an active PracticeSession                     | Must     | US-005     |
| FR-002 | The system shall generate an in-character reply from the persona for each user message, consistent with the persona's traits (per spec 002, FR-004) | Must     | US-005     |
| FR-003 | The system shall render the full conversation history in chronological order                                         | Must     | US-005     |
| FR-004 | The system shall let the user manually end the session at any time                                                    | Must     | US-005     |
| FR-005 | The system shall let the persona end the conversation naturally (e.g., a goodbye) when the conversation reaches a fitting close, ending the session | Must     | US-005     |
| FR-006 | Once a session has ended (by either the user or the persona), the system shall stop accepting new user messages while keeping the full chat log visible and readable | Must     | US-005     |

## 4. Acceptance Scenarios

### SC-001: Bericht verzenden naar de persona (FR-001)

```gherkin
Gegeven ik bevind me in een actieve oefensessie
Als ik een bericht verstuur naar de persona
Dan wordt mijn bericht toegevoegd aan het gesprek
```

### SC-002: Persona reageert in karakter (FR-002)

```gherkin
Gegeven ik heb een bericht verstuurd naar de persona
Als de persona reageert
Dan past het antwoord bij de gegenereerde kenmerken van de persona (bijv. energieniveau en stemming)
```

### SC-003: Gespreksgeschiedenis wordt getoond (FR-003)

```gherkin
Gegeven ik heb meerdere berichten uitgewisseld met de persona
Als ik het gesprek bekijk
Dan zie ik alle berichten in chronologische volgorde
```

### SC-004: Gebruiker beëindigt de sessie handmatig (FR-004)

```gherkin
Gegeven ik bevind me in een actieve oefensessie
Als ik ervoor kies de sessie te beëindigen
Dan stopt de sessie
  En kan ik geen nieuwe berichten meer versturen
```

### SC-005: Persona beëindigt het gesprek natuurlijk (FR-005)

```gherkin
Gegeven het gesprek nadert een natuurlijk eindpunt
Als de persona afscheid neemt
Dan eindigt de sessie automatisch
```

### SC-006: Gespreksgeschiedenis blijft zichtbaar na afloop (FR-006)

```gherkin
Gegeven mijn sessie is beëindigd, door mijzelf of door de persona
Als ik het gesprek daarna bekijk
Dan zie ik nog steeds de volledige gespreksgeschiedenis
  En kan ik geen nieuw bericht versturen
```

### SC-007: Poging tot versturen na afloop van de sessie (FR-006, edge case)

```gherkin
Gegeven mijn sessie is al beëindigd
Als ik toch probeer een bericht te versturen
Dan weigert het systeem het bericht
  En blijft de sessie in de status "beëindigd"
```

## 5. Domain Model

### 5.1 Entities

#### Message

A single turn in the conversation between the user and the persona.

| Attribute | Type                        | Constraints             | Description                          |
| --------- | --------------------------- | ------------------------ | -------------------------------------- |
| id        | UUID                         | PK, generated            |                                         |
| session   | reference → PracticeSession | required                 | The session this message belongs to    |
| sender    | enum                         | `user`, `persona`        | Who authored the message               |
| content   | string                       | required, non-empty      | The message text                       |
| sentAt    | datetime                     | generated, immutable      | Used for chronological ordering        |

#### PracticeSession (extends specs 001/002's partial definition)

| New/changed attribute | Type      | Constraints                                              | Description                                     |
| ---------------------- | --------- | ----------------------------------------------------------- | -------------------------------------------------- |
| status                 | enum      | `draft`, `active`, `completed` (unchanged, now fully used)   | `completed` once ended by user or persona           |
| endedBy                 | enum      | `user`, `persona`; null until completed                     | Who/what ended the session (FR-004/FR-005)          |
| endedAt                 | datetime  | null until completed                                          | When the session ended                              |

### 5.2 Relationships

- A **PracticeSession** has many **Messages**, ordered chronologically by `sentAt` (one-to-many)
- A **Message** belongs to exactly one **PracticeSession**

### 5.4 Domain Rules and Invariants

- **Active-only messaging**: Messages may only be added while the session's `status` is `active` (ties to FR-001, FR-006, SC-007)
- **Terminal state**: once `status` becomes `completed`, it never reverts — no further Messages can be added, and the full Message history remains readable
- **Ended-by is always recorded**: whenever `status` transitions to `completed`, `endedBy` and `endedAt` must be set together

## 6. Non-Functional Requirements

| ID      | Category    | Requirement                                                                                                                |
| ------- | ----------- | --------------------------------------------------------------------------------------------------------------------------- |
| NFR-001 | Reliability | If generating the persona's reply fails, the system shall automatically retry up to 2 times before surfacing an error to the user (consistent with spec 002's persona-generation retry) |

## 7. Edge Cases and Error Scenarios

| ID   | Scenario                                                                | Expected Behavior                                                                    |
| ---- | -------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------ |
| EC-1 | Persona reply generation fails (LLM error/timeout)                         | System automatically retries (up to 2 times) without user action                            |
| EC-2 | Persona reply generation fails on all retry attempts                       | The user's message shows a "failed to send" state; user can manually retry                  |
| EC-3 | User submits an empty message                                              | System rejects it client-side; nothing is added to the conversation                         |
| EC-4 | The persona's reply itself triggers a natural goodbye (session-ending reply) | The reply is added to the conversation first, then the session transitions to `completed` — the goodbye message is the last visible message |

## 8. Success Criteria

| ID     | Criterion                                                                    |
| ------ | --------------------------------------------------------------------------------- |
| SC-001 | All acceptance scenarios (SC-001–SC-007) pass in CI                                |
| SC-002 | 100% of completed sessions have `endedBy` and `endedAt` set together               |
| SC-003 | 0% of attempts to add a message to a `completed` session succeed                   |

## 9. Dependencies and Constraints

### 9.1 Dependencies

- Story 001 (Choose Social Context) and story 002 (Get Matched with Persona) — a session must have a context and persona before chatting starts
- An LLM capability for generating in-character replies (same dependency as spec 002)
- Feeds into stories 006–008 (icebreaker cards), 009–011 (coaching), 012–014 (history/confidence tracking)

### 9.2 Constraints

- Chat UI text is in Dutch (project-wide localization decision, same as specs 001/002)
- The "auto-retry twice on generation failure" pattern now repeats across specs 002 and 005 — recommend documenting it once as a project-wide resilience pattern in arc42 Section 8, referenced rather than duplicated in future specs

### 9.3 Architecture References

| Arc42 Section                      | Relevance to This Feature                                     |
| ----------------------------------- | ------------------------------------------------------------------ |
| 5. Building Block View              | Conversation/session service ownership                              |
| 6. Runtime View                     | Message send/receive flow, natural-end detection flow               |
| 8. Crosscutting Concepts            | Retry pattern (recommend centralizing here), localization           |
| 9. Architecture Decisions (ADRs)   | Localization ADR                                                     |

## 10. Open Questions

| #   | Question                                                                                       | Owner | Status | Resolution |
| --- | -------------------------------------------------------------------------------------------------- | ----- | ------ | ---------- |
| 1   | Reply generation latency target not yet defined                                                      | Erik  | Open   | —          |
| 2   | How the persona/LLM determines a "natural conversational close" has been reached — needs a design approach before implementation | Erik  | Open   | —          |

---

<!--
  CHECKLIST
  =========
  - [x] Problem statement is clear and concise
  - [x] All user stories have acceptance scenarios
  - [x] Each functional requirement traces to a user story
  - [x] Domain model covers all entities mentioned in the requirements
  - [x] Domain rules and invariants are listed
  - [x] Edge cases cover failure modes, not just happy paths
  - [x] Non-functional requirements are specific and measurable
  - [x] Arc42 references point to the right sections
  - [x] No more than 3 [NEEDS CLARIFICATION] markers remain (0 remain)
  - [x] Open questions are assigned and have a resolution path
-->
