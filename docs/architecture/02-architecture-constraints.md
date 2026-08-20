# 2. Architecture Constraints

## Technical Constraints

<!-- Hardware, software, infrastructure, and technology constraints -->

| Constraint | Explanation |
| ---------- | ----------- |
| Server-side LLM calls only | The Claude/Foundry API key must never be sent to or used from the browser. All LLM calls (persona generation, conversation, coaching nudges) are brokered by the backend (see ADR-001). |
| Single Dutch locale | All user-facing text (UI chrome and generated content) is in Dutch. No multi-locale framework is used for the MVP. |

## Organizational Constraints

<!-- Team structure, schedule, budget, and process constraints -->

| Constraint | Explanation |
| ---------- | ----------- |
|            |             |

## Conventions

<!-- Coding standards, documentation guidelines, naming conventions -->

| Convention | Explanation |
| ---------- | ----------- |
|            |             |
