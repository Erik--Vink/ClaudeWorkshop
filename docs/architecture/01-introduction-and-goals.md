# 1. Introduction and Goals

## Requirements Overview

<!-- Key functional requirements and driving forces for the system -->

IceBreaker is a personal practice tool — a low-stakes "social flight simulator" — for people who feel awkward or uncomfortable in social situations and want safe, low-stakes practice to build confidence in starting and sustaining conversations. The core loop (see `docs/product/story-map.md`): the user picks a social context they need to prepare for (e.g. a work meeting, a party, a networking event, a first day), is matched with a freshly generated AI persona whose traits fit that context, has a back-and-forth practice conversation with that persona, and gets coached in real time and via an end-of-session review — so they can see what worked and get better at it over time.

## Quality Goals

<!-- Top 3-5 quality goals for the architecture, ordered by priority -->

| Priority | Quality Goal | Motivation |
| -------- | ------------ | ---------- |
| 1        | Believable, in-character persona behavior | The practice value collapses if the persona feels like "an AI" instead of a distinct, consistent person — specs 002 and 005 call this out explicitly as the risk to confidence-building. ADR-002 and ADR-003 invest specifically in generating structured persona traits and in keeping every reply consistent with those traits (energy level, mood) for the whole session. |
| 2        | Dutch-language UX throughout | All user-facing text and all LLM-generated content (persona traits, replies, coaching nudges) must be in Dutch, with no multi-locale framework for the MVP — a constraint threaded through specs 001, 002, 005, and 009 (see `docs/architecture/02-architecture-constraints.md`). |
| 3        | Safe, low-stakes, uninterrupted practice | The practice experience must never feel punishing or broken: coaching-nudge evaluation is required to fail silently and never block or delay the persona's reply (spec 009, NFR-001), and generation failures elsewhere (persona, reply) auto-retry before ever surfacing an error, so the user's rehearsal isn't derailed by backend hiccups. |

## Stakeholders

<!-- Key stakeholders and their expectations -->

| Role/Name | Expectations |
| --------- | ------------ |
| Erik Vink (developer & product owner) | Solo-built MVP; wants an end-to-end, genuinely believable, Dutch-language practice experience shipped without over-engineering scope beyond what the story map and specs call for. |
| End user (primary persona, per story map) — people who feel awkward or uncomfortable in social situations | A safe, low-stakes way to rehearse starting and sustaining conversations with a realistic AI persona, learn which questions land, and see themselves getting better over time. |
