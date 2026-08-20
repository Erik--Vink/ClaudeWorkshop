# Feature Specification: Get Matched with an AI Persona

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
| Feature ID      | 002                                         |
| Status          | Draft                                       |
| Author          | Erik Vink                                   |
| Created         | 2026-08-20                                  |
| Last updated    | 2026-08-20                                  |
| Epic / Parent   | Story Map — "Set up a practice session" (docs/product/story-map.md) |
| Arc42 reference | 5. Building Block View; 8. Crosscutting Concepts; 9. Architecture Decisions |

### 1.1 Problem Statement

Without a persona that has distinct, context-appropriate traits, practice conversations feel generic and unrealistic — like talking to "an AI" rather than a specific person with their own personality, age, energy, and mood. This undermines confidence-building, since it doesn't resemble the variety and unpredictability of real social situations.

### 1.2 Goal

When a practice session starts, the system generates a unique AI persona on the fly — with traits (name, age range, energy level, mood, interests) appropriate to the selected social context — so the user feels like they're meeting a distinct, realistic person each time, discovering their personality through conversation rather than being told upfront.

### 1.3 Non-Goals

- Persisting or reusing a fixed pool of personas across sessions (always freshly generated)
- Rerolling the persona (covered by story 003)
- Difficulty tuning (covered by story 004)
- The conversation mechanics itself (covered by story 005)
- Coaching/feedback logic (covered by stories 009–011)

## 2. User Stories

### US-002: Get matched with an AI persona

**As a** user starting a practice session,
**I want** to be matched with an AI persona that has realistic, context-appropriate traits,
**so that** the conversation feels like meeting a real, distinct person rather than a generic chatbot.

## 3. Functional Requirements

| ID     | Requirement                                                                                                                          | Priority | User Story |
| ------ | -------------------------------------------------------------------------------------------------------------------------------------- | -------- | ---------- |
| FR-001 | The system shall generate a new AI persona when a practice session starts, using the selected SocialContext as an input                | Must     | US-002     |
| FR-002 | Each generated persona shall include a name and, at minimum: age range, energy level, mood, and interests                              | Must     | US-002     |
| FR-003 | All persona traits, including the name, shall be hidden from the user by default and only revealed via an on-demand hint action        | Must     | US-002     |
| FR-004 | The persona's conversational behavior shall be consistent with its generated traits (e.g., a low-energy/reserved persona responds tersely, a high-energy persona responds enthusiastically) | Must     | US-002     |
| FR-005 | Persona generation shall complete before the conversation view is shown to the user (no partial/loading persona mid-chat)              | Should   | US-002     |
| FR-006 | Each time the user requests a hint, the system shall let them choose between revealing all remaining hidden trait units at once, or exactly one trait unit at a time | Must     | US-002     |

## 4. Acceptance Scenarios

### SC-001: Persona gegenereerd bij start van sessie (FR-001)

```gherkin
Gegeven ik heb de context "Feestje" geselecteerd
Als mijn oefensessie start
Dan genereert het systeem een nieuwe persona die past bij de context "Feestje"
```

### SC-002: Persona heeft naam en kenmerken (FR-002)

```gherkin
Gegeven een persona is gegenereerd voor mijn sessie
Dan heeft de persona een naam
  En heeft de persona minstens een leeftijdscategorie, energieniveau, stemming en interesses
```

### SC-003: Kenmerken zijn standaard verborgen (FR-003)

```gherkin
Gegeven mijn oefensessie is net gestart
Als ik het gesprek bekijk
Dan zie ik geen van de persona-kenmerken, inclusief de naam
  En moet ik expliciet om een hint vragen om iets te onthullen
```

### SC-004: Gedrag past bij lage energie (FR-004)

```gherkin
Gegeven de gegenereerde persona heeft een laag energieniveau en een gereserveerde stemming
Als ik een bericht stuur
Dan reageert de persona kort en terughoudend
```

### SC-004b: Gedrag past bij hoge energie (FR-004, alternatief)

```gherkin
Gegeven de gegenereerde persona heeft een hoog energieniveau en een enthousiaste stemming
Als ik een bericht stuur
Dan reageert de persona levendig en enthousiast
```

### SC-005: Persona is klaar vóór het gespreksscherm (FR-005)

```gherkin
Gegeven ik start een nieuwe oefensessie
Als het systeem overgaat naar het gespreksscherm
Dan is de persona volledig gegenereerd voordat dat scherm getoond wordt
```

### SC-006: Alles in één keer onthullen (FR-006)

```gherkin
Gegeven ik vraag om een hint tijdens het gesprek
Als ik kies voor "alles onthullen"
Dan worden alle nog verborgen trait-units in één keer getoond
```

### SC-007: Eén voor één onthullen (FR-006)

```gherkin
Gegeven ik vraag om een hint tijdens het gesprek
Als ik kies voor "één voor één"
Dan wordt precies één nog verborgen trait-unit getoond
  En als die trait-unit een interesse is, wordt slechts één interesse onthuld, niet de hele lijst
```

### SC-008: Hint vragen terwijl alles al onthuld is (FR-006, edge case)

```gherkin
Gegeven alle trait-units van de persona zijn al onthuld
Als ik nogmaals om een hint vraag
Dan laat het systeem zien dat er niets meer te onthullen is
```

## 5. Domain Model

### 5.1 Entities

#### Persona

A uniquely generated AI conversation partner for one practice session.

| Attribute      | Type              | Constraints                                                                        | Description                                              |
| -------------- | ----------------- | ------------------------------------------------------------------------------------ | ---------------------------------------------------------- |
| id             | UUID              | PK, generated                                                                        |                                                              |
| name           | string            | generated, hidden by default                                                         | Revealed via hint                                           |
| ageRange       | enum              | `twintiger`, `dertiger`, `veertiger`, `vijftiger`, `zestigplus`; hidden by default    | Revealed via hint                                           |
| energyLevel    | enum              | `laag`, `gemiddeld`, `hoog`; hidden by default                                       | Drives conversational tone (FR-004)                         |
| mood           | string            | generated, hidden by default                                                         | e.g. "enthousiast", "gereserveerd", "nieuwsgierig"           |
| interests      | list\<string\>    | 2–4 items, generated, hidden by default                                              |                                                              |
| revealedTraits | set\<enum\>       | subset of `{name, ageRange, energyLevel, mood, interest:<value>, ...}`; default empty | Tracks which trait units have been hinted so far (FR-003/FR-006). Each individual interest is its own revealable unit — a persona with 3 interests has 7 total revealable units. |

#### PracticeSession (extends spec 001's partial definition)

| New/changed attribute | Type                   | Constraints                        | Description                              |
| ---------------------- | ---------------------- | ------------------------------------ | ------------------------------------------ |
| persona                | reference → Persona    | required, set at session start       | The persona generated for this session     |

### 5.2 Relationships

- A **PracticeSession** has exactly one **Persona**, generated at session start (one-to-one)
- A **Persona** is generated using the **SocialContext** already selected on its PracticeSession (from spec 001) as input — not stored as a separate direct reference

### 5.4 Domain Rules and Invariants

- **Fresh generation**: A Persona is generated new for every PracticeSession; personas are never reused or shared across sessions (ties to Non-Goals)
- **Hidden by default**: `revealedTraits` starts empty for every Persona; no trait unit (including name) is shown until explicitly hinted (FR-003)
- **Reveal is one-directional**: once a trait unit is added to `revealedTraits`, it stays revealed for the rest of the session (it can't become hidden again)
- **Trait stability**: a Persona's generated traits (energyLevel, mood, interests) do not change during a session — the persona is internally consistent throughout the conversation (ties to FR-004)

## 6. Non-Functional Requirements

| ID      | Category     | Requirement                                                                                  |
| ------- | ------------ | ----------------------------------------------------------------------------------------------- |
| NFR-001 | Reliability  | If persona generation fails, the system shall automatically retry up to 2 times before surfacing an error to the user |

## 7. Edge Cases and Error Scenarios

| ID   | Scenario                                                                     | Expected Behavior                                                                 |
| ---- | ------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------- |
| EC-1 | Persona generation fails (LLM error/timeout)                                    | System automatically retries (up to 2 times) without user action                       |
| EC-2 | Persona generation fails on all retry attempts                                  | User sees a clear error message and can manually retry starting the session            |
| EC-3 | User requests a hint after all trait units are already revealed                | System indicates there's nothing left to reveal (no-op, no error)                      |
| EC-4 | Generated persona's interests list has fewer than 2 items (LLM generation quirk) | Treated as invalid output — triggers the same retry path as EC-1                       |

## 8. Success Criteria

| ID     | Criterion                                                                            |
| ------ | ---------------------------------------------------------------------------------------- |
| SC-001 | All acceptance scenarios (SC-001–SC-008) pass in CI                                       |
| SC-002 | 100% of started practice sessions have a fully generated persona before the conversation view renders |
| SC-003 | 0% of hint requests reveal an already-revealed trait unit twice                           |

## 9. Dependencies and Constraints

### 9.1 Dependencies

- Story 001 (Choose Social Context) — provides the context input for persona generation
- An LLM/generation capability must be available to the system at session start
- Story 003 (reroll) will discard/regenerate this persona; story 005 (conversation) consumes persona traits for in-character replies

### 9.2 Constraints

- Persona content (name, mood, interests) must be generated in Dutch, per the project-wide localization decision (same as spec 001)

### 9.3 Architecture References

| Arc42 Section                      | Relevance to This Feature                                        |
| ----------------------------------- | -------------------------------------------------------------------- |
| 5. Building Block View              | Component responsible for persona generation (calls the LLM)          |
| 8. Crosscutting Concepts            | External service call patterns, retry/error-handling conventions      |
| 9. Architecture Decisions (ADRs)   | Localization decision; consider a new ADR for the LLM-based persona generation approach |

## 10. Open Questions

| #   | Question                                                | Owner | Status | Resolution |
| --- | ---------------------------------------------------------- | ----- | ------ | ---------- |
| 1   | Persona generation latency target not yet defined            | Erik  | Open   | —          |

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
