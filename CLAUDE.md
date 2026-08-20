# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repository is

This is currently a **documentation and workflow scaffold**, not an application codebase — there is no source code, package manager, build, lint, or test tooling yet. The repository's content is:

- `docs/architecture/` — an [arc42](https://arc42.org) architecture documentation template, sections 1–12. All sections are currently empty placeholders (HTML comments describing what goes there, tables with blank rows).
- `.claude/agents/`, `.claude/skills/` — custom Claude Code agents and skills that implement a spec-driven, docs-first planning workflow for this project.

Because there's no code yet, most work in this repo happens through the custom agents/skills below rather than through typical build/test commands. Once application code is added, this file should be updated with real build/lint/test commands and source architecture notes.

## Repository (GitHub)

This local scaffold corresponds to the GitHub repo below — use these details instead of re-running repo discovery.

- Owner/repo: `Erik--Vink/ClaudeWorkshop` (public, personal account, not an org) — confirmed via `git remote -v`; the repo is 3 commits in ("Initial scaffold", "Setup GH", "Finish lab 2") as of 2026-08-20.
- Clone URL: `https://github.com/Erik--Vink/ClaudeWorkshop.git`
- Default branch: `master`
- Note: `Erik--Vink/icebreaker` was previously (incorrectly) documented here as the repo — it is an empty, unused repo with zero branches/commits. Do not use it. Any issues previously filed there were moved to `ClaudeWorkshop`.

## Issue tracker

Issues for this project are filed on GitHub via the `github` MCP server (configured in `.mcp.json`, pointed at `https://api.githubcopilot.com/mcp`).

- Repo: `Erik--Vink/ClaudeWorkshop` (public, personal account)
- Use `mcp__github__issue_write` with `method: "create"`, `owner: "Erik--Vink"`, `repo: "ClaudeWorkshop"` to file new issues — no need to ask for owner/repo again.

## The planning workflow

The repo is set up around a pipeline: **Impact Map → Feature Spec → Architecture Decision Records → Implementation Plan**. Each stage is backed by a dedicated agent or skill:

1. **Impact mapping** (`impact-mapping` agent / skill, invoked via `/impact-mapping`) — a timeboxed (30 min), interview-driven workshop that derives Goals → Personas → Epics/Features → MVP/1.0/Beyond-1.0 roadmap. Deliberately adversarial about scope creep — every feature must trace back to a persona need and a goal. Saves output to `docs/product/impact-map.md`.

2. **Feature specs** (`spec` skill, invoked via `/spec <feature-name>`) — interactive spec writer that walks Problem Discovery → User Stories → Functional Requirements → Gherkin Acceptance Scenarios → Domain Model → Non-Functionals/Edge Cases → Finalize. Produces `docs/specs/FEAT-NNN-<slug>.md` using `.claude/skills/spec/spec-template.md`. Has a fast-track mode when the user provides enough context up front. Uses `[NEEDS CLARIFICATION: question]` markers (max 3) for unresolved points.

3. **Architecture Decision Records** (`record-adr` skill) — records decisions using `.claude/skills/record-adr/adr-template.md`, stored at `docs/architecture/adr/NNN-title-of-the-adr.md`, and must be added to the decision log in `docs/architecture/09-architecture-decisions.md`. Context section must include alternatives considered; decision section is a single sentence.

4. **Implementation planning** (`implementation-planner` agent) — given a spec file path, reads the spec plus `docs/architecture/` (including ADRs), analyzes the existing codebase for reusable patterns, and produces a single, decisive (non-hedging) implementation plan at `docs/plans/FEAT-NNN-<slug>.md`, broken into phases (backend/data → API → frontend → tests) with a full file inventory.

Both the `impact-mapping` and `implementation-planner` agents maintain their own persistent, project-scoped memory under `.claude/agent-memory/<agent-name>/MEMORY.md` — read/update these when working through those agents so institutional knowledge (goals, personas, cut features, codebase conventions) carries across sessions. Both are currently empty.

## Conventions to follow when using these workflows

- Specs are numbered `FEAT-NNN`; find the next number by checking existing files in `docs/specs/`.
- ADRs are numbered `NNN-title-of-the-adr.md` under `docs/architecture/adr/`; every new ADR must also get a row in the decision log table in `docs/architecture/09-architecture-decisions.md`.
- Specs describe WHAT/WHY (behavior, outcomes), never HOW (implementation) — implementation detail belongs in the plan produced by the `implementation-planner` agent, not the spec.
- Project-wide non-functional requirements belong in arc42 section 10 (`docs/architecture/10-quality-requirements.md`) and should be referenced from specs, not duplicated.
- The `.claude/settings.json` sets `CLAUDE_CODE_EXPERIMENTAL_AGENT_TEAMS=1`.
