# Feature Specification: Real-Time Coaching Nudge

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
| Feature ID      | 009                                         |
| Status          | Draft                                       |
| Author          | Erik Vink                                   |
| Created         | 2026-08-20                                  |
| Last updated    | 2026-08-20                                  |
| Epic / Parent   | Story Map — "Get coached" (docs/product/story-map.md) |
| Arc42 reference | 6. Runtime View; 8. Crosscutting Concepts; 9. Architecture Decisions |

### 1.1 Problem Statement

Users can't tell in the moment when a conversational choice — a flat/closed question, or letting the exchange stall — is working against them. Without in-the-moment feedback, they only find out (if ever) after the session ends, by which point the chance to adjust and practice a better follow-up in that same conversation has passed.

### 1.2 Goal

While chatting with the persona, if the user's message causes the conversation to stall (persona becomes short/disengaged) or the message itself is a flat/weak icebreaker, the system shows a separate coaching nudge alongside the persona's normal in-character reply — explaining what went wrong and how to do better, so the user can adjust immediately.

### 1.3 Non-Goals

- The end-of-session wrap-up review and score (covered by story 011)
- On-demand hints when the user is stuck (covered by story 010 — different trigger: user-initiated, not automatic)
- Detecting the natural end of a conversation (covered by story 005 — related but distinct concept)
- Persona trait hints (covered by story 002)
- Nudge frequency throttling/configuration (deferred — see Open Questions)

## 2. User Stories

### US-009: Get a real-time coaching nudge

**As a** user chatting with a persona,
**I want** to receive a coaching nudge when my message causes the conversation to stall or is a flat/weak question,
**so that** I can learn and adjust my approach in the moment, within the same conversation.

## 3. Functional Requirements

| ID     | Requirement                                                                                                                          | Priority | User Story |
| ------ | -------------------------------------------------------------------------------------------------------------------------------------- | -------- | ---------- |
| FR-001 | The system shall evaluate each user message, after the persona's reply is generated, to detect whether it caused the conversation to stall or was a flat/weak question | Must     | US-009     |
| FR-002 | When a nudge trigger is detected, the system shall display a coaching nudge as a message distinct from the persona's in-character reply | Must     | US-009     |
| FR-003 | Each nudge shall explain what went wrong and suggest a concrete way to improve                                                          | Must     | US-009     |
| FR-004 | The system shall show a nudge for every detected occurrence, with no throttling or frequency limit (configurable throttling is a future enhancement — see Open Questions) | Must     | US-009     |
| FR-005 | The nudge shall never alter or replace the persona's normal in-character reply — both are shown together                               | Must     | US-009     |

## 4. Acceptance Scenarios

### SC-001: Vastgelopen gesprek wordt gedetecteerd (FR-001, stall trigger)

```gherkin
Gegeven de persona reageert kort en ongeïnteresseerd op mijn laatste bericht
Als het systeem het gesprek evalueert
Dan wordt gedetecteerd dat het gesprek vastloopt
```

### SC-002: Vlakke vraag wordt gedetecteerd (FR-001, flat question trigger)

```gherkin
Gegeven ik stel een gesloten of generieke vraag, bijvoorbeeld "Hoe gaat het?"
Als het systeem mijn bericht evalueert
Dan wordt gedetecteerd dat de vraag vlak is
```

### SC-003: Nudge wordt getoond naast het antwoord van de persona (FR-002, FR-005)

```gherkin
Gegeven het systeem heeft een vastlopend gesprek of een vlakke vraag gedetecteerd
Als de persona haar antwoord geeft
Dan zie ik zowel het antwoord van de persona als een aparte coaching-nudge
  En blijft het antwoord van de persona zelf ongewijzigd
```

### SC-004: Nudge legt uit wat er misging en geeft een tip (FR-003)

```gherkin
Gegeven er is een nudge getoond naar aanleiding van een vlakke vraag
Dan bevat de nudge een uitleg van wat er misging
  En bevat de nudge een concreet advies voor een betere vraag
```

### SC-005: Geen nudge bij een goed bericht (FR-001, negative case)

```gherkin
Gegeven ik stel een open, betrokken vraag die het gesprek vooruit helpt
Als het systeem mijn bericht evalueert
Dan wordt er geen nudge getoond
```

### SC-006: Elke keer opnieuw een nudge, zonder beperking (FR-004)

```gherkin
Gegeven ik stel meerdere vlakke vragen achter elkaar
Als elk van die berichten wordt geëvalueerd
Dan zie ik bij elk bericht een nieuwe nudge, zonder dat het systeem er één overslaat
```

## 5. Domain Model

### 5.1 Entities

#### Nudge

A coaching message generated when the user's message triggers a stall or flat-question detection.

| Attribute    | Type                | Constraints                                                        | Description                                  |
| ------------ | ------------------- | --------------------------------------------------------------------- | ----------------------------------------------- |
| id           | UUID                 | PK, generated                                                          |                                                    |
| message      | reference → Message  | required; must reference a Message where `sender = user`               | The user message that triggered this nudge      |
| triggerType  | set\<enum\>          | non-empty subset of `{vastgelopen_gesprek, vlakke_vraag}`               | Which trigger type(s) fired for this message     |
| explanation  | string               | required                                                                | What went wrong                                  |
| suggestion   | string               | required                                                                | Concrete tip for improvement                     |
| createdAt    | datetime             | generated, immutable                                                    |                                                    |

### 5.2 Relationships

- A **Message** (where `sender = user`) has zero or one **Nudge** (optional one-to-one) — a Nudge only exists if a trigger was detected for that message
- A **Nudge** belongs to exactly one **Message**

### 5.4 Domain Rules and Invariants

- **User messages only**: a Nudge can only ever be attached to a `user`-sent Message, never a `persona`-sent one
- **Evaluate every time, record only on trigger**: every user Message is evaluated (FR-001, FR-004), but a Nudge record is only created when a trigger actually fires — no-trigger evaluations leave no trace (ties to SC-005)
- **Reply is untouched**: creating a Nudge never modifies the persona's reply Message it's paired with (ties to FR-005)
- **Single combined nudge on dual trigger**: if a message triggers both `vastgelopen_gesprek` and `vlakke_vraag` at once, exactly one Nudge is created with both values in `triggerType`, not two separate Nudges

## 6. Non-Functional Requirements

| ID      | Category    | Requirement                                                                                                    |
| ------- | ----------- | ------------------------------------------------------------------------------------------------------------------ |
| NFR-001 | Reliability | If nudge evaluation fails or times out, it shall fail silently — no retry, no error shown, and it shall never block or delay the persona's reply |

## 7. Edge Cases and Error Scenarios

| ID   | Scenario                                                                | Expected Behavior                                                                        |
| ---- | ---------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| EC-1 | Nudge evaluation fails/times out                                              | Conversation continues normally; no nudge is shown; no error surfaced to the user                |
| EC-2 | The very first user message in a session (no prior persona reply yet)         | Stall detection cannot apply (no history to compare against) — only flat-question detection is possible for this message |
| EC-3 | Nudge evaluation takes longer than the persona's reply generation             | The nudge may appear shortly after the reply rather than simultaneously — no synchronization is required |
| EC-4 | A single message triggers both conditions at once                            | One combined Nudge is shown, covering both trigger types                                         |

## 8. Success Criteria

| ID     | Criterion                                                                    |
| ------ | --------------------------------------------------------------------------------- |
| SC-001 | All acceptance scenarios (SC-001–SC-006) pass in CI                                |
| SC-002 | 100% of user messages are evaluated for nudge triggers, whether or not a nudge results |
| SC-003 | 0% of nudge evaluation failures block or delay the persona's reply                 |

## 9. Dependencies and Constraints

### 9.1 Dependencies

- Story 005 (Have a Practice Conversation) — nudges attach to Messages within an active session; requires that spec's Message/session model
- An LLM capability for evaluating conversational quality (stall/flat detection) — a distinct capability from reply or persona generation
- Story 011 (wrap-up review) will likely aggregate this session's Nudges into its end-of-session feedback — a forward dependency to keep in mind

### 9.2 Constraints

- Nudge text (explanation, suggestion) must be in Dutch, per the project-wide localization decision (same as specs 001/002/005)
- Unlike specs 002/005, nudge evaluation failures do **not** follow the "auto-retry twice" convention — they fail silently instead. This is an intentional divergence, called out explicitly so it isn't assumed to follow the same crosscutting retry pattern.

### 9.3 Architecture References

| Arc42 Section                      | Relevance to This Feature                                                    |
| ----------------------------------- | ----------------------------------------------------------------------------- |
| 6. Runtime View                     | Nudge evaluation flow and its timing relative to reply generation              |
| 8. Crosscutting Concepts            | Divergent failure-handling (silent failure vs. retry) should be documented alongside the retry pattern |
| 9. Architecture Decisions (ADRs)   | Localization ADR; consider a new ADR for the real-time conversational-quality-detection approach, given it's the riskiest capability in the app |

## 10. Open Questions

| #   | Question                                                                                       | Owner | Status | Resolution |
| --- | -------------------------------------------------------------------------------------------------- | ----- | ------ | ---------- |
| 1   | Nudge throttling/frequency config — deferred to a later iteration                                     | Erik  | Open   | —          |
| 2   | Nudge evaluation latency target not yet defined                                                        | Erik  | Open   | —          |
| 3   | Exact detection criteria for "stalling" (e.g., reply length, sentiment, disengagement cues) — a design question for the implementation plan | Erik  | Open   | —          |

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
