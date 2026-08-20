---
name: update-arc42
description: >
  Syncs the arc42 architecture documentation in docs/architecture/ with the current
  state of the codebase. Reads the existing docs, inspects the backend/frontend/e2e
  code plus specs/ADRs/plans, then updates each arc42 section file in parallel via
  subagents. Invoke after significant implementation work when the docs have drifted
  from what's actually built.
---

# Update arc42 Documentation

You are keeping `docs/architecture/` honest: every section should describe the system
as it actually is today, not as it was planned or as it was when the section was last
touched. Treat code, specs, and ADRs as ground truth; treat the existing arc42 prose as
a draft to be corrected, not preserved for its own sake.

## Before You Start

1. Read `docs/architecture/00-table-of-contents.md` and every file in `docs/architecture/*.md`
   (not the `adr/` subfolder yet) to see current content — most sections may still be
   empty arc42 placeholders (HTML comments, blank tables); some may already be partially
   filled from earlier work. Note which files are genuinely empty vs. already substantive.
2. List `docs/architecture/adr/*.md` — these are authoritative decisions. Don't
   re-derive or contradict them; reference and reconcile against them.
3. Skim `docs/specs/*.md`, `docs/plans/*.md`, and `docs/product/*.md` (story map /
   impact map) if present — these carry product/requirements context that isn't in the
   code itself (goals, personas, non-functional requirements, open questions).
4. Get the top-level shape of the codebase: list `backend/`, `frontend/`, `e2e/`
   (or whatever the actual top-level source folders are — don't assume this exact
   layout on a different project). Note the stack (languages, frameworks, test
   frameworks) — this grounds every section's subagent briefing below.

## Process

### Step 1 — Decide what's in scope

By default, update every file in `docs/architecture/*.md` (all 12 arc42 sections plus
the table of contents). Two sections need special handling, not exclusion:

- **09 Architecture Decisions** — this file's Decision Log table must be *reconciled*
  against the actual files in `docs/architecture/adr/`, not freely rewritten. Add rows
  for any ADR missing from the table; don't invent new decisions or alter existing rows'
  content. Do this reconciliation yourself directly (it's a simple diff, not worth a
  subagent), or fold it into that section's subagent briefing with this constraint
  spelled out explicitly.
- **01 Introduction and Goals** and **11 Risks and Technical Debt** are less
  code-inferable than the others — ground them in `docs/product/`, `docs/specs/`
  (goals, open questions, non-functional requirements), and any obvious in-code
  evidence (TODO/FIXME comments, known workarounds, flaky tests). If a subagent
  genuinely finds nothing to add beyond what's there, it should leave the placeholder
  as-is rather than fabricate content — a section that's honestly still empty is more
  useful than one padded with invented detail.

### Step 2 — Fan out to parallel subagents

Launch one subagent per file to update, **all in a single message** (multiple Agent
tool calls in one turn) so they run concurrently — do not launch them one at a time.
Use `subagent_type: general-purpose` for each (fresh context; they don't need this
conversation's history, just a focused briefing and read/write access to the repo).

Each subagent's prompt must include:

- **The exact file path** it owns (e.g. `docs/architecture/05-building-block-view.md`)
  and an instruction that it may **only** edit that one file — never touch another
  arc42 file, an ADR, a spec, or code. Parallel subagents editing the same file will
  clobber each other; editing different files is safe.
- **What to preserve**: the arc42 heading structure and section numbering already in
  the file. Replace HTML-comment placeholders and empty tables with real content;
  don't delete the scaffolding comments if the section ends up staying partially empty.
- **What "current state" means for this section** — be concrete, not generic. Give
  each subagent a short, section-specific pointer list of what to inspect, adapted to
  this project's actual structure. As a starting point for a typical two-tier web app
  (adjust to what Step 0/1 above actually found):
  - *Architecture Constraints*: language/framework version pins (e.g. a `global.json`,
    `package.json` engines field), CLAUDE.md conventions, constraints already recorded
    in ADRs (e.g. "server-side LLM calls only", localization decisions).
  - *System Scope and Context*: the system's external boundary — client app, API,
    database, any third-party service (e.g. an LLM provider) — inferred from the
    top-level project layout and config (proxy config, connection strings, provider
    SDK usage).
  - *Solution Strategy*: the chosen stack and why, top-level folder decomposition,
    cross-referencing ADRs for technology decisions rather than re-justifying them.
  - *Building Block View*: the actual folder/module structure on both backend and
    frontend (domain/data/API layers; pages/services/models on the frontend) — read
    directory listings, not just file names, to describe what each module is for.
  - *Runtime View*: 2-4 key request/interaction flows through the system, traced from
    actual endpoint/route definitions (e.g. "create session → start session →
    send message → end session").
  - *Deployment View*: how the system actually runs — dev server commands/ports,
    proxy/CORS setup, where persistent state lives (e.g. a local database file),
    what's stateful vs. stateless.
  - *Cross-cutting Concepts*: patterns reused across multiple features — retry/error
    handling conventions, localization approach, testing conventions (test doubles,
    fake/stub patterns, how integration tests avoid hitting real external services),
    any shared value-conversion or serialization patterns.
  - *Quality Requirements*: pull non-functional requirements straight out of
    `docs/specs/*.md` (NFR tables) rather than inventing new ones; note which are
    still open/undefined per the specs.
  - *Risks and Technical Debt*: open questions flagged in specs, known-flaky tests,
    any explicitly-deferred decisions (e.g. "no latency target set yet").
  - *Glossary*: domain vocabulary actually used in the code and specs (entity names,
    domain-specific terms) — prefer terms as spelled in code/specs over paraphrasing.
- **Tone**: descriptive and accurate, not aspirational. Don't document planned-but-not-built
  features. Cite specific file paths (e.g. `backend/Api/Domain/Foo.cs`) so the doc stays
  falsifiable/checkable against the repo.
- Ask each subagent to end its work with a one-line summary of what it changed (or "no
  change needed" if the section was already accurate) — collect these for your final report.

### Step 3 — Reconcile and report

Once all subagents complete:

1. Do the section-09 ADR reconciliation yourself if you deferred it in Step 1.
2. Skim the updated files for cross-section contradictions (e.g. two sections naming
   different tech stacks) — fix directly if you spot any; this is a case where you edit
   without spawning another subagent, since it's a small correction.
3. Report a concise summary to the user: which files changed, which were already
   accurate and left alone, and anything you deliberately left as an open placeholder
   (with why — e.g. "no product goals doc exists yet, so section 1 stays empty").

## Guidelines

- Never invent architecture that doesn't exist in the code to make a section look more
  complete. An accurate three-sentence section beats a fabricated three-paragraph one.
- Prefer citing real file paths over describing patterns abstractly.
- If the codebase has grown enough that a section would be huge, summarize and point to
  the real source (e.g. "see `backend/Api/Domain/` for the full entity list") rather than
  transcribing everything.
- Don't touch anything under `docs/architecture/adr/` — ADRs are owned by the `record-adr`
  skill, not this one.
