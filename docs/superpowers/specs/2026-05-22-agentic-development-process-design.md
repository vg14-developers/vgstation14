# Agentic Development Process — Design

**Date:** 2026-05-22
**Status:** Approved design, pending implementation plan

## Context

vgstation14 is a fresh soft-fork of Space Station 14, maintained by the
/vg/station13 community. The vg-specific layer is new: `AGENTS.md`, the
`docs/vg/` divergence policy, the `_VG/` additive-zone pattern, and the
`03_dev_task` issue template. `AGENTS.md` states that vgstation14 "uses agentic
development," but no agent automation is wired into the repo yet.

This design defines that agentic development process: a set of repo-committed
agent roles that any contributor can run, plus two scheduled CI agents. The
agents are bound by the existing divergence policy and conflict-tier system.

## Goals

- Define agent roles **in the repo**, so any contributor — not one maintainer —
  can run them.
- Cover the full development pipeline: finding work, organizing it, specifying
  it, implementing it, and reviewing it.
- Track and guide progress toward feature parity with vgstation13 — measure
  coverage per content area and recommend what to work on next.
- Keep every issue- or PR-creating action **gated by a human**: the contributor
  running the agent approves its output.
- Reinforce the divergence policy at every pipeline stage.
- Reuse GitHub (issues, labels, the Projects board) as the shared state — no
  custom database or orchestration service.

## Non-goals

- No autonomous merging. Humans merge all PRs.
- No fully autonomous issue/PR creation. CI agents only organize and enrich.
- No custom orchestration infrastructure beyond GitHub Actions and GitHub state.
- The Reviewer agent is not (yet) a PR-triggered CI job — see Future work.

## Architecture

### Single source of truth

Each agent role is a tool-agnostic markdown definition in `docs/vg/agents/`.
This matches the existing principle that `docs/vg/` is canonical, and lets
non-Claude tooling adapt the same role. Every definition inherits `AGENTS.md`
and the divergence policy (`docs/vg/divergence-policy.md`) as binding context.

### Two delivery mechanisms

Agents are delivered by trigger type:

- **Local invocable** — *Parity, Work-item, Reviewer.* Shipped as
  `.claude/commands/` thin wrappers that load the role definition. Any
  contributor who clones the repo and opens Claude Code has them. These agents
  *create* things (issues, PRs, reviews), so each ends by presenting a draft and
  waiting for the running contributor's approval before any `gh` write.
- **CI scheduled** — *PM, Spec.* Shipped as `.github/workflows/` cron jobs that
  run daily. They are autonomous and unattended because they only relabel,
  reprioritize, move board cards, and write spec comments onto existing
  issues — they never open issues or PRs.

### Shared state

The shared state is GitHub itself — issues, labels, and the Projects board.
Agents hand off to each other by changing labels and board columns. A
contributor running a local agent and a CI run see the same state.

### Repo layout

```
docs/vg/agents/        canonical role definitions (5 files) + a README
.claude/commands/      /vg-parity, /vg-implement, /vg-review   (local)
.github/workflows/     vg-agent-pm.yml, vg-agent-spec.yml      (daily CI)
```

All of these are new files in additive zones (`docs/vg/` is an additive zone;
`.claude/` and new `.github/workflows/` files do not modify existing upstream
files). The PR that delivers this process is therefore cleanly `tier:additive`.

## The handoff contract

The repo already has a labeler system (`labeler-untriaged.yml`,
`labeler-needsreview.yml`, `labeler-conflict.yml`, …) and the `03_dev_task`
template already stamps `needs-spec`. The agents cooperate with those labels
rather than inventing parallel ones. The lifecycle reuses existing labels and
adds exactly one new label: `specced`.

```
new issue ──▶ untriaged ──▶ needs-spec ──▶ specced ──▶ (draft PR) ──▶ needs review ──▶ merged
             [PM triages]   [PM ok'd]     [Spec]      [Work-item]    [existing       [human]
                                                                      labeler]
```

The lifecycle moves forward monotonically, which keeps agents from
ping-ponging on each other's output. This lifecycle applies to PR-sized
issues; parity-area epics are containers tracked by sub-issue rollup and do
not pass through it — see Parity areas below.

## Parity areas

Parity work needs a unit coarser than a single PR-sized issue, so that progress
toward parity is measurable and the backlog can be sequenced strategically.

A **parity area** is a vgstation13 content domain — chemistry, botany, cargo,
antagonists, and so on. Each area is an **epic issue**; the PR-sized issues for
that area are its native GitHub **sub-issues**. The epic carries:

- the area-level vgstation13 wiki reference,
- a PM-maintained coverage status inside a `<!-- PM:coverage -->` …
  `<!-- /PM:coverage -->` marker region, so PM edits only its own section,
- discussion and area-level design notes.

GitHub's native sub-issue rollup ("7 / 19 done") gives per-area progress for
free. Epics are containers, not work items: they do not pass through the
`needs-spec` → `specced` → PR lifecycle. Only their sub-issues do.

The epic is the **interface between Parity and PM**: Parity populates areas with
sub-issues; PM reads the rollup to compute coverage and recommend sequence.

A single pinned **"Parity Roadmap" issue** (created once during setup) gives the
overview: PM edits it daily with the overall coverage table and its current
recommendations.

Dependencies between PR-sized issues are recorded as a light convention — a
`Blocked by #nnn` line in the issue body, written by Parity or Spec when known
and parsed by PM for sequencing.

## The five agent roles

### Parity

- **Where:** `/vg-parity` — local, invocable.
- **Modes:**
  - *Census* (`/vg-parity --census`) — a coarse scan that enumerates vg13
    content areas with rough size estimates, proposing one **epic issue** per
    area. Bootstraps the parity map.
  - *Area scan* (`/vg-parity <area>`) — drills into one area, proposing
    PR-sized issues as **sub-issues** of that area's epic.
- **Trigger:** a contributor runs it — typically an area scan prompted by PM's
  "next area to scan" recommendation.
- **Reads:** the vgstation13 wiki and source, vgstation14 `_VG/` content,
  existing epics and open issues (to avoid proposing duplicates).
- **Produces:** draft epic and/or `03_dev_task` issues. PR-sized issues enter
  the lifecycle at `needs-spec` (the template stamps it) and are linked as
  sub-issues of their area epic. Records known `Blocked by #nnn` dependencies
  in the issue body.
- **Approval gate:** the contributor approves each `gh issue create`.
- **Divergence role:** frames each feature additively and pre-classifies its
  tier. Per design pillar 3, it defaults to `tier:additive` and explicitly flags
  any feature that would require an upstream edit as needing maintainer
  attention.

### PM

- **Where:** `.github/workflows/vg-agent-pm.yml` — CI, daily cron.
- **Model:** Sonnet.
- **Reads:** all open issues and PRs, parity-area epics and their sub-issue
  rollups, the Projects board, labels, and `Blocked by` lines.
- **Approval gate:** none — organize, track, and recommend only.

PM has three jobs:

**1. Backlog hygiene.** Triages `untriaged` issues, applies tier labels, links
orphan PR-sized issues to their parity-area epic, moves board cards into the
correct column for each item's lifecycle state, and flags stale items and
likely duplicates.

**2. Parity tracking.** For each parity-area epic, computes coverage from the
native sub-issue rollup and writes it into the epic's `<!-- PM:coverage -->`
marker region. Maintains the pinned "Parity Roadmap" issue with an overall
coverage table.

**3. Sequencing recommendation.** Produces a two-level recommendation:

- *Next implementation batch* — from the pool of `specced` issues whose
  dependencies are all merged, ranked by value, fan-out (issues that unblock
  others go first), area focus (finish a near-complete area before scattering),
  and tier (group `upstream-edit`s, which serialize). PM moves the recommended
  batch into the board's "Up Next" column.
- *Next area to scan* — areas with low coverage and no recent Parity run,
  surfaced as a prompt to run `/vg-parity <area>`.

All three land in the daily digest (workflow job summary) and the Parity Roadmap
issue. PM never creates issues or PRs; "next batch" is a recommendation, not an
assignment.

- **Divergence role:** guarantees every issue carries a tier label; routes
  `tier:upstream-edit` issues to a maintainer-review lane, since those serialize
  rather than parallelize.

### Spec

- **Where:** `.github/workflows/vg-agent-spec.yml` — CI, daily cron.
- **Reads:** issues labeled `needs-spec`.
- **Produces:** for each `needs-spec` issue, a structured spec posted as a
  **comment** — the `_VG/` zones and files to be created, the implementation
  approach, refined acceptance criteria, and tier confirmation. Then swaps
  `needs-spec` for `specced`. Posts a comment rather than editing the issue body,
  so the change is non-destructive and preserves the reporter's original text.
  Never creates issues or PRs.
- **Approval gate:** none — enrich-only.
- **Model:** Sonnet.
- **Divergence role:** the spec names the exact `_VG/` zones/files. For an
  upstream-edit, the spec includes the literal `divergence-registry.md` entry to
  add.

### Work-item

- **Where:** `/vg-implement <issue#>` — local, invocable.
- **Trigger:** a contributor runs it on a `specced` issue.
- **Reads:** the issue and its spec comment, `AGENTS.md`, the divergence policy,
  the codebase.
- **Produces:** a branch off `master` (per `AGENTS.md`, never a PR from
  `master`), an additive `_VG/` implementation, a successful build and test run,
  and a draft PR with the correct tier label linked to the issue.
- **Approval gate:** the contributor approves `gh pr create`.
- **Divergence role:** implements in `_VG/` by default; if it must touch an
  upstream file, it updates `divergence-registry.md` in the same PR and sets the
  matching tier label.

### Reviewer

- **Where:** `/vg-review <pr#>` — local, invocable.
- **Trigger:** a contributor (or the PR author, self-checking) runs it on a PR.
- **Reads:** the PR diff, the linked issue, the policy docs.
- **Produces:** a review summary — additive-zone and `divergence-registry`
  compliance, tier-label correctness, acceptance criteria met, tests present,
  code quality.
- **Approval gate:** the contributor approves posting the PR review.
- **Divergence role:** a human-readable preview of what the `VG: Divergence
  check` CI job will hard-enforce.

## Divergence-policy integration

The agents reinforce the additive-zone contract at every stage rather than
relying only on the CI check:

Parity frames features additively → Spec plans the exact `_VG/` zones →
Work-item implements additively → Reviewer catches violations → the
`VG: Divergence check` CI job is the hard backstop.

## Safety & cost controls

- **Creation always gated.** Local agents end with a draft and wait for the
  contributor's approval before any `gh` write. CI agents are organize/
  enrich-only.
- **Honest limitation.** GitHub's token model has no permission finer than
  `issues: write`, which technically also permits creating issues. "CI never
  creates" is therefore enforced by the role definition plus the daily digest
  making any deviation visible — not by the token scope. This is a known,
  accepted limitation.
- **Cost.** Both CI agents run on Sonnet. Daily cadence; a per-run work cap
  (Spec handles at most 5 issues per run, tunable via a repo variable); a
  concurrency guard so runs do not overlap.
- **Idempotency.** PM and Spec check for their own prior output — skip
  already-`specced` issues, never double-post a spec comment — so daily reruns
  do not duplicate work.
- **Kill switch.** A `vars.VG_AGENTS_ENABLED` repo variable that the workflows
  check, plus the standard GitHub Actions disable toggle.
- **Auditability.** CI runs are in the Actions logs; local agent output is in
  the contributor's transcript and the resulting issue or PR.

## Build order

1. **Foundation.** `docs/vg/agents/` — a README, the five role definitions, and
   the documented label/lifecycle contract. Create the `specced` label, an
   "Up Next" board column, and the pinned "Parity Roadmap" issue. Everything
   else depends on this.
2. **Local agents.** `.claude/commands/` for `/vg-parity`, `/vg-implement`,
   `/vg-review`. No API key, human-gated, low risk; lets the role definitions be
   exercised interactively before they are automated. Run `/vg-parity --census`
   early to bootstrap the parity-area epics PM will track.
3. **CI agents.** `vg-agent-pm.yml` then `vg-agent-spec.yml`, once the
   definitions are proven and the `ANTHROPIC_API_KEY` secret is set. PM before
   Spec, since PM's triage feeds Spec's input queue.

## Prerequisites

- An `ANTHROPIC_API_KEY` GitHub Actions secret for the two CI agents. Billed as
  pay-as-you-go API credits via the Anthropic Console, separate from any Claude
  Code subscription. The three local agents use each contributor's own Claude
  Code auth and need no shared key.

## Future work

- Promote Reviewer to a PR-triggered CI job if unattended pre-review becomes
  desirable. This is a one-file change given the role definition already exists.
- Additional roles (e.g. an upstream-sync conflict resolver) can be added under
  the same `docs/vg/agents/` + delivery-mechanism pattern.
