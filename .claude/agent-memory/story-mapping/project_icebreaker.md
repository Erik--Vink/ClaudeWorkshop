---
name: project-icebreaker
description: IceBreaker project goal, primary user/persona, and scope decisions from the story-mapping workshop
metadata:
  type: project
---

IceBreaker is a WebApp positioned as a **personal social-skills practice tool** — a low-stakes "social flight simulator." A user picks a context (work meeting, party, networking, first day), gets matched with an AI persona (traits: age range, energy level, mood, interests), practices a mini chat conversation using tailored icebreaker question cards, and gets coached (real-time nudges when the conversation stalls or a question falls flat, on-demand hints, and an end-of-session review with a score).

**Primary user:** people who feel awkward/uncomfortable in social settings and want safe, low-stakes practice to build confidence.

**Why / scope decision:** The personal practice + AI-persona-conversation + coaching loop is the STAR of the app. The original idea also mentioned a *facilitator* use case (prepping icebreakers before a real meeting) — the user explicitly de-prioritized this; facilitator prep is secondary/not the focus.

**Backbone (4 activities):** Set up a practice session → Have a practice conversation → Get coached → Grow confidence over time. Story map saved at `docs/product/story-map.md` with stories numbered 001-014.

**How to apply:** When writing specs or planning, keep the personal-practice/coaching experience central; don't expand facilitator-prep scope unless the user revisits it. Persona traits and in-character replies are core, not decorative.
