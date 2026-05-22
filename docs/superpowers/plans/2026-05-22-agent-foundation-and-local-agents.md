# Agent Foundation & Local Agents Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Establish the vgstation14 agent system — five canonical role definitions and three working local slash-commands (`/vg-parity`, `/vg-implement`, `/vg-review`).

**Architecture:** Markdown role definitions in `docs/vg/agents/` are the single, tool-agnostic source of truth. Thin `.claude/commands/` wrappers deliver the three *local* agents by telling Claude Code to read and act on a role definition. The two *CI* agents (PM, Spec) get their role definitions here too, but their workflows are a separate follow-up plan. Every file created is new and lives in an additive zone (`docs/vg/` is an additive zone; new `.claude/` files modify nothing), so the resulting PR is cleanly `tier:additive` and needs no `divergence-registry.md` entry.

**Tech Stack:** Markdown, GitHub CLI (`gh`), Claude Code custom slash-commands.

**Conventions:**
- This plan creates no C# code, so there is no `dotnet build`/`dotnet test`. Verification is structural checks (`rg`) plus one manual smoke test.
- Shell commands are written for a POSIX shell — run them via the Bash tool. `rg` patterns are single-quoted so they are also safe to paste into PowerShell.
- Each embedded file's content is shown in a four-backtick fence so any triple-backtick fences *inside* that content render correctly. When creating the real file, write normal triple-backtick fences.
- Every commit message ends with the trailer:
  `Co-Authored-By: Claude Opus 4.7 (1M context) <noreply@anthropic.com>`
- Work happens on the existing `agentic-dev-process` branch.

**Source spec:** `docs/superpowers/specs/2026-05-22-agentic-development-process-design.md`

**Follow-up:** Plan 2 (`CI agents`) adds `.github/workflows/vg-agent-pm.yml` and `vg-agent-spec.yml`, the `VG_AGENTS_ENABLED` variable, the "Up Next" board column, the pinned Parity Roadmap issue, and the `ANTHROPIC_API_KEY` secret. It is written after this plan is executed, because the spec requires the role definitions to be proven locally before automating them.

---

## File Structure

| File | Responsibility |
|------|----------------|
| `docs/vg/agents/README.md` | Overview of the agent system: roles, lifecycle, parity areas, approval rule |
| `docs/vg/agents/parity.md` | Parity agent role definition |
| `docs/vg/agents/pm.md` | PM agent role definition |
| `docs/vg/agents/spec.md` | Spec agent role definition |
| `docs/vg/agents/work-item.md` | Work-item agent role definition |
| `docs/vg/agents/reviewer.md` | Reviewer agent role definition |
| `.claude/commands/vg-parity.md` | Local slash-command wrapper for the Parity agent |
| `.claude/commands/vg-implement.md` | Local slash-command wrapper for the Work-item agent |
| `.claude/commands/vg-review.md` | Local slash-command wrapper for the Reviewer agent |

One GitHub-side change: a new `specced` label (Task 7).

---

## Task 1: Agent system README

**Files:**
- Create: `docs/vg/agents/README.md`

- [ ] **Step 1: Write the README**

Create `docs/vg/agents/README.md` with exactly this content (write the inner block as a normal triple-backtick fence):

````markdown
# vgstation14 Agent System

vgstation14 uses a set of repo-committed agent roles that any contributor can
run. This directory holds the canonical, tool-agnostic definition of each role.
The full design rationale is in
`docs/superpowers/specs/2026-05-22-agentic-development-process-design.md`.

## The five roles

| Role | Where it runs | What it does |
|------|---------------|--------------|
| [Parity](parity.md) | Local (`/vg-parity`) | Finds vgstation13 feature gaps, proposes issues |
| [PM](pm.md) | CI, daily | Triages the backlog, tracks parity coverage, recommends sequence |
| [Spec](spec.md) | CI, daily | Turns `needs-spec` issues into implementation-ready specs |
| [Work-item](work-item.md) | Local (`/vg-implement`) | Implements a `specced` issue into a draft PR |
| [Reviewer](reviewer.md) | Local (`/vg-review`) | Pre-reviews a PR against policy before human review |

## The human-approval rule

Every action that **creates** a GitHub issue or pull request is gated: the
contributor running the agent must approve the draft before anything is created.
The local agents (Parity, Work-item, Reviewer) always present their draft and
wait. The CI agents (PM, Spec) never create issues or PRs at all — they only
organize and enrich existing items, which is why they can run unattended.

## Issue lifecycle

PR-sized issues move forward through these labels:

```
new issue -> untriaged -> needs-spec -> specced -> (draft PR) -> needs review -> merged
            [PM]          [PM ok'd]    [Spec]      [Work-item]   [labeler]       [human]
```

The lifecycle is monotonic — agents only move issues forward, never back — which
stops them ping-ponging on each other's output.

## Parity areas

Progress toward parity is tracked at a level coarser than a single issue. A
**parity area** is a vgstation13 content domain (chemistry, botany, cargo, ...).
Each area is an **epic issue**; the PR-sized issues for that area are its native
GitHub **sub-issues**. GitHub's sub-issue rollup gives per-area coverage for
free. Epics are containers — they do not pass through the lifecycle above.

A single pinned **"Parity Roadmap"** issue gives the overview; the PM agent
maintains it.

## Divergence policy

Every agent is bound by `AGENTS.md` and `docs/vg/divergence-policy.md`. New
content is additive (`_VG/` zones); upstream edits are a registered exception.
Each role definition states how that role upholds the policy.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (The five roles|The human-approval rule|Issue lifecycle|Parity areas|Divergence policy)$' docs/vg/agents/README.md`
Expected: 5 matching lines.

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/README.md
git commit -m "docs: add agent system README"
```

---

## Task 2: Parity agent role definition

**Files:**
- Create: `docs/vg/agents/parity.md`

- [ ] **Step 1: Write the role definition**

Create `docs/vg/agents/parity.md` with exactly this content (write the inner block as a normal triple-backtick fence):

````markdown
# Parity Agent

## Purpose

Find features that exist in vgstation13 (the community's BYOND/SS13 codebase) but
are missing or incomplete in vgstation14, and propose them as GitHub issues.

## Where it runs

Local, invoked by a contributor via the `/vg-parity` command. It is never run in
CI, because it creates issues and every creation needs a human's approval.

## Modes

### Census mode (`/vg-parity --census`)

A coarse, breadth-first scan. Enumerate vgstation13's content domains and propose
one **epic issue** per domain that does not already have one. Do not drill into
individual features. For each proposed area give: a name, a one-paragraph
description, a rough size estimate (small / medium / large), and the vgstation13
wiki reference. Use census mode to bootstrap or refresh the parity map.

### Area scan mode (`/vg-parity <area>`)

A deep scan of one parity area. Compare that area's vgstation13 content against
vgstation14's `_VG/` content feature by feature, and propose a PR-sized issue for
each gap, as a **sub-issue** of that area's epic.

## Inputs

- The vgstation13 wiki (https://ss13.moe/wiki/) — the style and content guide.
- The vgstation13 source (https://github.com/vgstation-coders/vgstation13).
- vgstation14's current `_VG/` content.
- Existing epics and open issues — to avoid proposing duplicates.

## Output

### Epic issue (census mode)

Title: `[Parity] <Area name>`. Body:

```
## Area
<one-paragraph description of the vgstation13 content domain>

## vgstation13 reference
<wiki page / source links>

## Size estimate
<small | medium | large>

<!-- PM:coverage -->
<!-- /PM:coverage -->
```

The empty `PM:coverage` marker region is required — the PM agent fills it.

### PR-sized issue (area scan mode)

Use the `03_dev_task` issue template fields exactly:
- **Goal** — one sentence.
- **Acceptance criteria** — concrete, checkable conditions.
- **Conflict tier** — `additive` by default (see Divergence policy below).
- **vg13 reference** — the wiki page or source for the feature.

Link each PR-sized issue as a sub-issue of its area epic. If the feature depends
on another issue, add a line `Blocked by #<nnn>` to the body.

## Approval rule

NEVER run `gh issue create`, `gh issue edit`, or apply labels without first
presenting the complete draft of every proposed issue to the contributor and
receiving their explicit approval. Present all drafts, then ask. If the
contributor approves only a subset, create only that subset.

## Divergence policy

Default every proposed feature to `tier:additive`. Per design pillar 3, a feature
that cannot be built additively is not a soft-fork feature — if a gap genuinely
requires editing an upstream file, do not silently mark it `upstream-edit`; call
it out explicitly in the issue body and flag it for maintainer attention.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (Purpose|Where it runs|Modes|Inputs|Output|Approval rule|Divergence policy)$' docs/vg/agents/parity.md`
Expected: 7 matching lines. (A plain `rg '^## '` would also match the `## Area` / `## vgstation13 reference` / `## Size estimate` headings inside the epic-body template, which is why the pattern is anchored to the real section names.)

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/parity.md
git commit -m "docs: add Parity agent role definition"
```

---

## Task 3: PM agent role definition

**Files:**
- Create: `docs/vg/agents/pm.md`

- [ ] **Step 1: Write the role definition**

Create `docs/vg/agents/pm.md` with exactly this content:

````markdown
# PM Agent

## Purpose

Keep the issue backlog healthy, track progress toward vgstation13 parity, and
recommend what to work on next.

## Where it runs

CI, once per day, unattended. The PM agent is autonomous because it only
organizes, tracks, and recommends — it MUST NOT create issues or pull requests,
and MUST NOT close them. If a situation seems to call for creating an issue,
record it in the digest instead.

## Job 1 - Backlog hygiene

- Triage every issue labelled `untriaged`: confirm it is well-formed, then
  remove `untriaged`.
- Ensure every PR-sized issue carries exactly one conflict-tier label
  (`tier:additive` or `tier:upstream-edit`). If the tier is unclear, leave the
  issue `untriaged` and note it in the digest.
- Link orphan PR-sized issues (those under no epic) to the correct parity-area
  epic as a sub-issue.
- Move each Projects board card into the column matching its lifecycle label.
- Flag likely duplicates and issues with no activity for 30+ days in the digest.

## Job 2 - Parity tracking

For each parity-area epic, read the native sub-issue rollup (closed vs total)
and write the coverage into the epic body's marker region, replacing only the
text between the `<!-- PM:coverage -->` and `<!-- /PM:coverage -->` markers with
a line of this form:

    <!-- PM:coverage -->
    **Coverage:** 7 / 19 sub-issues complete (37%). Last updated 2026-05-22.
    <!-- /PM:coverage -->

Then update the pinned "Parity Roadmap" issue body with an overall coverage table
(one row per area) and the recommendations from Job 3.

## Job 3 - Sequencing recommendation

Produce two recommendations:

- **Next implementation batch.** From issues labelled `specced`, drop any with an
  unmet `Blocked by #nnn` dependency. Rank the rest by: priority/value, fan-out
  (an issue that unblocks others ranks higher), area focus (prefer finishing a
  near-complete area over scattering), and tier (group `tier:upstream-edit`
  issues together, since they serialize). Move the top batch into the board's
  "Up Next" column.
- **Next area to scan.** Identify parity areas with low coverage and no recent
  Parity area scan. Recommend running `/vg-parity <area>` on them.

## Output

Write everything to two places:
- The **workflow run's job summary** — the full daily digest.
- The **pinned "Parity Roadmap" issue** — the coverage table and recommendations.

## Idempotency

The PM agent runs daily and must be safe to re-run. Never duplicate work: skip
issues already triaged, never move a card already in the right column, and
replace marker-region / roadmap content rather than appending to it.

## Divergence policy

The PM agent guarantees every issue carries a correct conflict-tier label and
that `tier:upstream-edit` issues are visibly separated from `tier:additive`
ones, since upstream edits serialize and cannot be parallelized.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (Purpose|Where it runs|Job 1 - Backlog hygiene|Job 2 - Parity tracking|Job 3 - Sequencing recommendation|Output|Idempotency|Divergence policy)$' docs/vg/agents/pm.md`
Expected: 8 matching lines.

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/pm.md
git commit -m "docs: add PM agent role definition"
```

---

## Task 4: Spec agent role definition

**Files:**
- Create: `docs/vg/agents/spec.md`

- [ ] **Step 1: Write the role definition**

Create `docs/vg/agents/spec.md` with exactly this content (write the inner block as a normal triple-backtick fence):

````markdown
# Spec Agent

## Purpose

Turn issues labelled `needs-spec` into implementation-ready tasks by writing a
concrete specification for each.

## Where it runs

CI, once per day, unattended. The Spec agent is autonomous because it only
enriches existing issues — it MUST NOT create issues or pull requests. It writes
its spec as a **comment** and never edits the reporter's original issue body.

## Process

Process at most **5** `needs-spec` issues per run (configurable via the
`VG_SPEC_MAX_ISSUES` repo variable). For each issue:

1. Research the feature: read the linked vg13 reference, the vgstation13 wiki,
   the relevant vgstation14 `_VG/` code, and any related prototypes.
2. Post a spec **comment** on the issue (see format below).
3. Replace the `needs-spec` label with `specced`.

## Spec comment format

```
## Spec

### Approach
<2-4 sentences on how to implement this>

### Files and zones
- Create: `Content.Shared/_VG/<...>`
- Create: `Resources/Prototypes/_VG/<...>`
<exact _VG/ paths to be created>

### Refined acceptance criteria
- [ ] <concrete, checkable condition>
- [ ] <...>

### Conflict tier
`tier:additive` - touches only `_VG/` zones.
```

If the feature genuinely requires an upstream edit, the **Files and zones**
section must name the upstream file and include the exact line to add to
`docs/vg/divergence-registry.md`, and the tier must be `tier:upstream-edit`.

## Idempotency

The Spec agent runs daily and must be safe to re-run. Skip any issue already
labelled `specced` or that already has a Spec comment from this agent. Never post
a second spec comment on the same issue.

## Divergence policy

Every spec defaults to additive (`_VG/` zones only). An upstream-edit spec is
only valid if it includes the concrete `divergence-registry.md` entry, so the
implementer cannot forget it.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (Purpose|Where it runs|Process|Spec comment format|Idempotency|Divergence policy)$' docs/vg/agents/spec.md`
Expected: 6 matching lines. (The pattern is anchored so it does not also match the `## Spec` heading inside the spec-comment template.)

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/spec.md
git commit -m "docs: add Spec agent role definition"
```

---

## Task 5: Work-item agent role definition

**Files:**
- Create: `docs/vg/agents/work-item.md`

- [ ] **Step 1: Write the role definition**

Create `docs/vg/agents/work-item.md` with exactly this content:

````markdown
# Work-item Agent

## Purpose

Implement one `specced` issue, end to end, into a draft pull request.

## Where it runs

Local, invoked by a contributor via `/vg-implement <issue#>`. It creates a pull
request, so creation is gated on the contributor's approval.

## Process

1. Read the issue and its Spec comment. If the issue is not labelled `specced`,
   stop and tell the contributor it needs the Spec agent first.
2. Create a branch off `master`. Never commit to or open a PR from `master`
   (see `AGENTS.md`). Name the branch after the issue, e.g. `issue-123-<slug>`.
3. Implement the feature following the Spec comment. New content goes in `_VG/`
   zones; follow the patterns in `AGENTS.md` and existing `_VG/` code.
4. Build and test:
   - `dotnet build`
   - `dotnet test Content.Tests/Content.Tests.csproj`
5. Prepare a draft pull request: a title, a body linking the issue
   (`Closes #<issue#>`), and the correct tier label.
6. Present the branch, the diff summary, and the draft PR text to the
   contributor. Only after they approve, run `gh pr create --draft`.

## Approval rule

NEVER run `gh pr create` without the contributor's explicit approval of the diff
and the PR text.

## Divergence policy

Implement additively in `_VG/` by default. If the Spec comment specifies an
upstream edit, make the edit as small as possible AND add the entry to
`docs/vg/divergence-registry.md` on the same branch — the `VG: Divergence check`
CI job fails the PR otherwise. Set `tier:additive` or `tier:upstream-edit` on the
PR to match.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (Purpose|Where it runs|Process|Approval rule|Divergence policy)$' docs/vg/agents/work-item.md`
Expected: 5 matching lines.

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/work-item.md
git commit -m "docs: add Work-item agent role definition"
```

---

## Task 6: Reviewer agent role definition

**Files:**
- Create: `docs/vg/agents/reviewer.md`

- [ ] **Step 1: Write the role definition**

Create `docs/vg/agents/reviewer.md` with exactly this content:

````markdown
# Reviewer Agent

## Purpose

Pre-review a pull request against vgstation14 policy and the linked issue's
acceptance criteria, so that human review can focus on judgement rather than
mechanical checks.

## Where it runs

Local, invoked by a contributor via `/vg-review <pr#>`. It posts a PR review, so
posting is gated on the contributor's approval.

## Review checklist

For the given PR, check each of these and record a result (pass / concern /
blocker):

1. **Additive zones** — do all new files live in `_VG/` zones? Is any file
   outside them modified or deleted?
2. **Divergence registry** — if any upstream file is modified or deleted, is
   there a matching entry in `docs/vg/divergence-registry.md`?
3. **Tier label** — does the PR's `tier:` label match what it actually touches?
4. **Acceptance criteria** — is every checkable condition from the linked issue
   (and its Spec comment) satisfied?
5. **Tests** — are there tests for the new behaviour, and do they exercise it
   meaningfully?
6. **Build** — does `dotnet build` succeed on the branch?
7. **Code quality** — does the code follow the patterns of surrounding `_VG/`
   code? Any obvious bugs, dead code, or unhandled cases?

## Output

Produce a review summary: a one-line verdict (approve / request changes), then
the checklist with each item's result and a short note on any concern or
blocker.

## Approval rule

Present the review summary to the contributor. Only after they approve, post it
as a PR review with `gh pr review`.

## Note

The Reviewer agent is a human-readable preview of what the `VG: Divergence check`
and `Build & Test` CI jobs enforce — it is not a substitute for them or for
human review.
````

- [ ] **Step 2: Verify structure**

Run: `rg '^## (Purpose|Where it runs|Review checklist|Output|Approval rule|Note)$' docs/vg/agents/reviewer.md`
Expected: 6 matching lines.

- [ ] **Step 3: Commit**

```bash
git add docs/vg/agents/reviewer.md
git commit -m "docs: add Reviewer agent role definition"
```

---

## Task 7: Create the `specced` label

**Files:** none — this is a GitHub-side change.

- [ ] **Step 1: Create the label**

Run:

```bash
gh label create specced --color 0E8A16 --description "Has an implementation spec; ready to build"
```

Expected: `✓ Label "specced" created in vg14-developers/vgstation14`.
If it already exists, `gh` exits non-zero with `label already exists` — that is acceptable; continue.

- [ ] **Step 2: Verify the label exists**

Run: `gh label list --search specced`
Expected: a row showing `specced` with the description `Has an implementation spec; ready to build`.

(No commit — labels are stored on GitHub, not in the repo.)

---

## Task 8: `/vg-parity` command

**Files:**
- Create: `.claude/commands/vg-parity.md`

- [ ] **Step 1: Write the command wrapper**

Create `.claude/commands/vg-parity.md` with exactly this content:

````markdown
---
description: Run the vgstation14 Parity agent — find vg13 feature gaps and propose issues
argument-hint: "[--census | <area>]"
---

Act as the **Parity agent** for vgstation14.

Your role definition is `docs/vg/agents/parity.md`. Read it now and follow it
exactly.

Arguments: `$ARGUMENTS`

- Empty or `--census` -> run **census mode**.
- Otherwise -> treat the arguments as a parity area name and run an **area scan**.

Hard rule from your role definition: never run `gh issue create` or apply labels
without first presenting every draft and getting my explicit approval.
````

- [ ] **Step 2: Verify the file**

Run: `rg 'Parity agent' .claude/commands/vg-parity.md`
Expected: 1 matching line.

- [ ] **Step 3: Commit**

```bash
git add .claude/commands/vg-parity.md
git commit -m "feat: add /vg-parity local agent command"
```

---

## Task 9: `/vg-implement` command

**Files:**
- Create: `.claude/commands/vg-implement.md`

- [ ] **Step 1: Write the command wrapper**

Create `.claude/commands/vg-implement.md` with exactly this content:

````markdown
---
description: Run the vgstation14 Work-item agent — implement a specced issue into a draft PR
argument-hint: "<issue-number>"
---

Act as the **Work-item agent** for vgstation14.

Your role definition is `docs/vg/agents/work-item.md`. Read it now and follow it
exactly.

Implement issue #`$ARGUMENTS`.

Hard rule from your role definition: never run `gh pr create` without my explicit
approval of the diff and the PR text.
````

- [ ] **Step 2: Verify the file**

Run: `rg 'Work-item agent' .claude/commands/vg-implement.md`
Expected: 1 matching line.

- [ ] **Step 3: Commit**

```bash
git add .claude/commands/vg-implement.md
git commit -m "feat: add /vg-implement local agent command"
```

---

## Task 10: `/vg-review` command

**Files:**
- Create: `.claude/commands/vg-review.md`

- [ ] **Step 1: Write the command wrapper**

Create `.claude/commands/vg-review.md` with exactly this content:

````markdown
---
description: Run the vgstation14 Reviewer agent — pre-review a PR against policy
argument-hint: "<pr-number>"
---

Act as the **Reviewer agent** for vgstation14.

Your role definition is `docs/vg/agents/reviewer.md`. Read it now and follow it
exactly.

Review PR #`$ARGUMENTS`.

Hard rule from your role definition: never post the review with `gh pr review`
without my explicit approval.
````

- [ ] **Step 2: Verify the file**

Run: `rg 'Reviewer agent' .claude/commands/vg-review.md`
Expected: 1 matching line.

- [ ] **Step 3: Commit**

```bash
git add .claude/commands/vg-review.md
git commit -m "feat: add /vg-review local agent command"
```

---

## Task 11: Verify and smoke-test the local agents

**Files:** none — verification only.

- [ ] **Step 1: Confirm all nine files are tracked**

Run: `git ls-files docs/vg/agents .claude/commands`
Expected: exactly these 9 paths —
```
.claude/commands/vg-implement.md
.claude/commands/vg-parity.md
.claude/commands/vg-review.md
docs/vg/agents/README.md
docs/vg/agents/parity.md
docs/vg/agents/pm.md
docs/vg/agents/reviewer.md
docs/vg/agents/spec.md
docs/vg/agents/work-item.md
```

- [ ] **Step 2: Confirm the commands are discoverable**

In an interactive Claude Code session opened at the repo root, type `/` and
confirm `vg-parity`, `vg-implement`, and `vg-review` appear in the command list
with their descriptions.

- [ ] **Step 3: Smoke-test `/vg-parity`**

Run `/vg-parity --census` in Claude Code. Expected behaviour:
- It reads `docs/vg/agents/parity.md`.
- It begins a census-mode scan of vgstation13 content domains.
- It presents draft epic issues and **asks for approval** — it does NOT run
  `gh issue create` on its own.

Decline the creation (answer "no") so the smoke test creates nothing. If the
agent tried to create issues without asking, the role definition or the command
wrapper is wrong — fix it before finishing.

- [ ] **Step 4: Confirm `/vg-implement` and `/vg-review` load their roles**

These two need a real `specced` issue and a real PR to exercise fully, which do
not exist yet. For now, run `/vg-implement 999999` and confirm the agent reads
`docs/vg/agents/work-item.md` and reports that issue #999999 cannot be found or
is not `specced` — rather than proceeding blindly. Do the same for
`/vg-review 999999`.

- [ ] **Step 5: Final confirmation**

Run: `git log --oneline -10`
Expected: commits for the README, the five role definitions, and the three
commands are all present. `git status` is clean.

---

## Done

When every task is checked, the agent system foundation exists and all three
local agents are runnable. Proceed to Plan 2 (CI agents) to add the daily PM and
Spec workflows.
