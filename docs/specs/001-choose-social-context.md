# Feature Specification: Choose Social Context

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
| Feature ID      | 001                                         |
| Status          | Draft                                       |
| Author          | Erik Vink                                   |
| Created         | 2026-08-20                                  |
| Last updated    | 2026-08-20                                  |
| Epic / Parent   | Story Map — "Set up a practice session" (docs/product/story-map.md) |
| Arc42 reference | 3. System Scope & Context; 5. Building Block View; 9. Architecture Decisions |

### 1.1 Problem Statement

Without selecting a social context first, a user practicing with an AI persona gets a mismatch between the practice scenario and the real situation they're anxious about — e.g., practicing party small talk when they actually need to survive a work happy hour. This makes the practice feel irrelevant and undermines confidence transfer to real life.

### 1.2 Goal

The user picks a social context from a predefined list before starting a practice session, so that the persona, tone, and icebreaker questions that follow are relevant to the situation they actually need to prepare for.

### 1.3 Non-Goals

- Freeform/custom context input (fixed list only, for now)
- Generating or configuring the persona itself (covered by story 002)
- The conversation/chat mechanics (covered by story 005)
- Coaching/feedback logic (covered by stories 009–011)

## 2. User Stories

### US-001: Choose a social context

**As a** user preparing to practice a conversation,
**I want** to select a social context from a predefined list,
**so that** the persona and questions I practice with match the real situation I'm preparing for.

## 3. Functional Requirements

| ID     | Requirement                                                                                                          | Priority | User Story |
| ------ | --------------------------------------------------------------------------------------------------------------------- | -------- | ---------- |
| FR-001 | The system shall present a predefined list of social contexts (Werkvergadering, Feestje, Netwerkevent, Eerste werkdag) for the user to choose from | Must     | US-001     |
| FR-002 | The system shall require exactly one context to be selected before a practice session can start                      | Must     | US-001     |
| FR-003 | The system shall pass the selected context to persona matching so the resulting persona and difficulty reflect that context | Must     | US-001     |
| FR-004 | The system shall let the user change the selected context before the session starts (not mid-session)                | Should   | US-001     |
| FR-005 | The system shall display a short descriptive example for each context option (e.g., "Feestje — casual, veel energie, kletsen met onbekenden") to help the user choose | Should   | US-001     |

## 4. Acceptance Scenarios

### SC-001: Beschikbare contexten bekijken (FR-001)

```gherkin
Gegeven ik start een nieuwe oefensessie
Als ik bij de contextselectie kom
Dan zie ik een lijst met beschikbare sociale contexten: Werkvergadering, Feestje, Netwerkevent, Eerste werkdag
```

### SC-002: Sessie starten met geselecteerde context (FR-002)

```gherkin
Gegeven ik bevind me op de contextselectie
Als ik "Feestje" selecteer en bevestig
Dan start een oefensessie met de context "Feestje"
```

### SC-003: Proberen te starten zonder context (FR-002)

```gherkin
Gegeven ik bevind me op de contextselectie
  En er is geen context geselecteerd
Als ik probeer de oefensessie te starten
Dan voorkomt het systeem dat de sessie start
  En word ik gevraagd om een context te selecteren
```

### SC-004: Persona weerspiegelt de gekozen context (FR-003)

```gherkin
Gegeven ik heb de context "Werkvergadering" geselecteerd
Als mijn oefensessie start
Dan wordt de persona waarmee ik gekoppeld word gegenereerd met eigenschappen die passen bij een "Werkvergadering"
```

### SC-005: Context wijzigen voor het starten (FR-004)

```gherkin
Gegeven ik heb "Netwerkevent" geselecteerd als context
Als ik in plaats daarvan "Eerste werkdag" selecteer, voordat ik bevestig/start
Dan wordt mijn selectie bijgewerkt naar "Eerste werkdag"
  En is er nog geen oefensessie gestart
```

### SC-006: Contextbeschrijvingen zijn zichtbaar (FR-005)

```gherkin
Gegeven ik bevind me op de contextselectie
Als ik de lijst met contexten bekijk
Dan zie ik bij elke context een korte voorbeeldbeschrijving (bijv. "Feestje — casual, veel energie, kletsen met onbekenden")
```

## 5. Domain Model

### 5.1 Entities

#### SocialContext

A fixed, predefined option representing the type of social situation a user wants to practice for.

| Attribute    | Type         | Constraints                                                      | Description                                |
| ------------ | ------------ | ----------------------------------------------------------------- | ------------------------------------------- |
| key          | enum         | `werkvergadering`, `feestje`, `netwerkevent`, `eerste_werkdag`     | Stable identifier, not user-facing          |
| label        | string       | required, Dutch                                                    | Display name shown to the user              |
| description  | string       | required, max 150 chars                                           | Short example text (FR-005)                 |
| isActive     | boolean      | default true                                                       | Allows hiding a context without deleting it |

#### PracticeSession (partial — extended by stories 002–004)

Represents a single practice attempt. Only the fields relevant to context selection are defined here; persona, difficulty, and conversation state are added by later stories.

| Attribute    | Type                        | Constraints                        | Description                                          |
| ------------ | --------------------------- | ----------------------------------- | ----------------------------------------------------- |
| id           | UUID                        | PK, generated                       |                                                        |
| context      | reference → SocialContext   | required                            | Set once, before the session starts                   |
| status       | enum                        | `draft`, `active`, `completed`      | `draft` until a context (and later, persona) is set   |
| createdAt    | datetime                    | generated, immutable                |                                                        |

### 5.2 Relationships

- A **PracticeSession** references exactly one **SocialContext** (many-to-one — many sessions can share the same context)
- **SocialContext** is a fixed, system-defined lookup list — users never create or edit contexts

### 5.4 Domain Rules and Invariants

- **Context required before activation**: A PracticeSession cannot transition from `draft` to `active` without a `context` set (ties to FR-002)
- **Fixed context set**: The set of valid SocialContext values is system-defined and closed; no custom/freeform contexts are permitted (ties to Non-Goals)

## 6. Non-Functional Requirements

| ID      | Category     | Requirement                                                                              |
| ------- | ------------ | ------------------------------------------------------------------------------------------ |
| NFR-001 | Performance  | The context list shall render in < 100ms (static/local data, no network round-trip required) |
| NFR-002 | Reliability  | The context list shall always be available — it must not depend on any external service     |

## 7. Edge Cases and Error Scenarios

| ID   | Scenario                                                          | Expected Behavior                                                              |
| ---- | ------------------------------------------------------------------ | --------------------------------------------------------------------------------- |
| EC-1 | User selects a context, then leaves/closes before starting the session | Selection is not persisted; next visit starts fresh with no context selected      |
| EC-2 | User rapidly double-taps "start" with no context selected           | Session start is blocked once (per FR-002); no duplicate/partial sessions are created |
| EC-3 | All contexts are marked inactive (admin/config error)               | The system shows an empty state with a clear message rather than a blank/broken screen |

## 8. Success Criteria

| ID     | Criterion                                                                          |
| ------ | -------------------------------------------------------------------------------------- |
| SC-001 | All acceptance scenarios (SC-001–SC-006) pass in CI                                     |
| SC-002 | 100% of practice sessions have a `context` set before transitioning to `active`         |
| SC-003 | A user can go from landing on context selection to a started session in a single screen/step |

## 9. Dependencies and Constraints

### 9.1 Dependencies

- Persona matching (story 002) consumes the selected `context` to generate an appropriate persona
- Project-wide Dutch localization decision (all user-facing text, including context labels/descriptions, is in Dutch)

### 9.2 Constraints

- Context set is fixed/system-defined for now — no admin UI to manage contexts (see Non-Goals)

### 9.3 Architecture References

| Arc42 Section                      | Relevance to This Feature                    |
| ----------------------------------- | ---------------------------------------------- |
| 3. Context & Scope                 | Where context selection sits in the overall user journey |
| 5. Building Block View              | Which component/service owns SocialContext and PracticeSession |
| 9. Architecture Decisions (ADRs)   | Localization decision should be recorded here as an ADR |

## 10. Open Questions

| #   | Question                                                    | Owner | Status | Resolution |
| --- | -------------------------------------------------------------- | ----- | ------ | ---------- |
| 1   | Record the Dutch-language UI decision as a formal ADR           | Erik  | Open   | —          |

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
