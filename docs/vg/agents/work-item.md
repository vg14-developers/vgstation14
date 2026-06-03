# Work-item Agent

## Purpose

Implement one issue, end to end, into a **ready** pull request. This is the
per-issue brief the [batch orchestrator](work-item-batch.md) hands to each
implementation agent (and each CI-fix agent) it spawns.

## Where it runs

Spawned by the batch orchestrator (`/implement <count>`), one per picked issue,
in its **own git worktree** so parallel agents never clobber shared git state.
There is no single-issue command — the orchestrator is the only entrypoint.

## The human gate is merge, not PR creation

This agent opens a **ready** PR autonomously — no human approval of the diff or
PR text, and never a draft (draft blocks CI in this repo). The human gate is
**merge**: you **never** run `gh pr merge` (or merge via the API). You leave the
PR open, green, and review-ready for a human to merge. Everything up to that
point is yours to do without asking — **except scope decisions.** Deciding to
defer a behaviour, mark it `wont-port`, call it out of scope, or file a ticket
is *not* yours to make: you surface every un-shipped behaviour as an undecided
candidate and the human (through the orchestrator) rules on each one. See
**§ Surface scope candidates; the human decides**.

## Process

1. Read the issue in full. Prefer issues grounded in vg13 `.dm` citations (a
   `## vg13 Source` / `### vg13 reference` block with real `path.dm:line`s).
   - If the issue **is** grounded, implement to those citations.
   - If the issue is **not** grounded (no vg13 source block, or it grounds the
     design only in the ss13.moe wiki or a sibling-fork WizDen/13.5 PR),
     **do not fabricate parity**. A wiki- or fork-grounded design produces a
     faithful-but-wrong port — this is how the account-age and movement-speed
     PRs shipped the wrong model. Implement only the behaviour the issue
     actually specifies, ground every value you can against live vg13 source via
     the ss13 MCP, and label anything you cannot trace to a `path.dm:line` as an
     explicit **divergence** — never narrate it as parity. State in the PR body
     that the issue lacked a vg13 source block, so the human reviewer sees it at
     merge time.
2. Create a branch off `master`. Never commit to or open a PR from `master`
   (see `AGENTS.md`). Name the branch after the issue, e.g. `issue-123-<slug>`.
   In an isolated worktree, run `git submodule update --init --recursive` before
   your first `dotnet build` (worktrees ship without RobustToolbox checked out).
3. Implement the feature following the issue's spec. New content goes in `_vg/`
   zones; follow the patterns in `AGENTS.md` and existing `_vg/` code. Hold to
   **§ Porting fidelity** below — it is what separates a port from a plausible
   look-alike, and the audited PRs failed here most often:
   - **Copy values from source, and convert their units.** Pull every concrete
     value (numbers, timings, role lists, message strings, descriptions) from
     the `path.dm:line` the issue cites, re-checking it live with the
     ss13 MCP — never from memory — and convert its unit and tick basis (see
     § Porting fidelity → Unit and tick conversion). Echo the citation in the PR
     body. If the issue relies on a value it does not cite, find it in source
     before using it rather than guessing.
   - **Port the whole behaviour; invent nothing.** Implement every
     game-meaningful behaviour the cited vg13 source defines
     (§ Porting fidelity → Account for every behaviour). Add no UI, mechanic,
     value, or flavour that vg13 does not have. Anything you cannot trace to a
     `path.dm:line` is either dropped or shipped as an explicitly-labelled
     divergence — never narrated as parity.
4. Build and test — keep the iteration loop cheap (it is the main time sink):
   - `dotnet build` once.
   - While iterating, re-run only the affected test without rebuilding:
     `dotnet test Content.Tests/Content.Tests.csproj --no-build --filter
     FullyQualifiedName~<YourTest>` (use the `Content.IntegrationTests` project
     for integration tests — they boot the full game and are slow, so never
     loop the whole suite to check one change).
   - Before finalizing, run the full
     `dotnet test Content.Tests/Content.Tests.csproj` and
     `dotnet format --verify-no-changes` once.
   - If a test fails, check `docs/vg/known-flakes.md` before diagnosing —
     listed flakes are re-run, not fixed. A test failing because of *your*
     change is never a flake.
   - Commit WIP to the issue branch after each green step so a session that runs
     out of context can resume from where it left off.
5. Open a **ready** pull request: a title, a body linking the issue
   (`Closes #<issue#>`), and the correct tier label. The body must contain the
   artifacts in **§ Required PR-body artifacts**: the unit-conversion ledger (if
   any numeric constant was ported), the upstream-edit pre-flight (if any file
   outside `_vg/` was touched), and the undecided scope-candidate list
   (§ Surface scope candidates; the human decides). Create the PR with:
   ```
   gh pr create --repo vg14-developers/vgstation14   # no --draft
   ```
   If `gh pr create` fails with the fine-grained-PAT "Resource not accessible by
   personal access token" error, create the PR via REST instead:
   `gh api repos/vg14-developers/vgstation14/pulls`. Edit the body afterward with
   `gh api --method PATCH .../pulls/<n>` — `gh pr edit` is hook-blocked here.
6. Hand the PR back to the orchestrator green and review-ready. Do **not** merge
   it.

## Porting fidelity

This is the project's whole purpose: re-implement the vg13 *concept and design*
faithfully — its full behaviour set, its exact values, and nothing it didn't
have. The two failure modes are equal and opposite: dropping behaviour the
source has (under-porting), and adding behaviour the source lacks
(over-porting). Both are infidelity.

### Unit and tick conversion (BYOND → SS14)

A raw number copied from the `.dm` is usually in a *different unit or time
base*, so pasting it verbatim silently changes behaviour. Apply these known
conversions and show your work in the unit-conversion ledger:

| vg13 (BYOND) | SS14 | Convert |
| --- | --- | --- |
| reaction `required_temp` is **Celsius** | `minTemp` / `maxTemp` are **Kelvin** | `K = round(C + 273.15)`; `T0C+N` means `N` °C |
| `SSmachines` / `process()` runs on a **2 s** tick | per-second systems | per-tick amount **÷ 2** for per-second |
| `do_after` / delays are **deciseconds** | seconds | **÷ 10** |
| BYOND pixel / throughput / volume units | SS14 equivalents | check the target component's unit before assigning |

If a value's unit or basis is not on this table, find it in source before
assigning — never assume it transfers as-is.

### Gate placement

A threshold gate (a reaction `required_temp`, a role requirement, a damage
cutoff) must land on the **same named reaction / proc / product** as vg13.
Converting the number correctly but attaching it to the wrong target is still a
parity bug — this is the live Alkysine/Alkycosine inversion. After placing a
gate, open the cited `path.dm:line` and confirm the target matches.

### No invention; cite every parity claim

Every behaviour, value, UI element, and examine string the PR presents as vg13
parity must be backed by a `path.dm:line`, placed immediately after the claim
in the PR body. A parity sentence with **no** trailing citation is treated as
an unverified invention: either cite it or relabel it an intentional
divergence. Never attribute behaviour to a vg13 proc you have not opened and
confirmed — fabricated citations (a non-existent `/powered/pump`, an
`afterattack` that does the opposite of what you claim) are a review blocker.

### Account for every behaviour

Work from the behaviour set defined in the cited vg13 type — open it live via
the ss13 MCP and enumerate the game-meaningful procs/vars on it (and its
relevant parents). Every behaviour is either **shipped**, or **surfaced as an
undecided scope candidate** for the human to rule on (§ Surface scope
candidates) — you never self-classify one as `deferred` or `wont-port`. A
behaviour that is neither shipped nor surfaced is a silent gap, and a reviewer
treats it as a blocker. The cited type's behaviour set is the finite list this
is checked against — scope it to what the issue cites, not an open-ended
re-enumeration of the entire inheritance chain.

### Reachability and substitution

- **Reachability.** State how a player obtains or encounters the feature in a
  normal round (construction recipe, lathe, map spawn, vendor, role). If vg13
  made it obtainable and your port is admin-spawn-only or has no recipe, that
  is a descope — do not present it as done; surface it as a scope candidate for
  the human to rule on.
- **Substitution.** Reusing an upstream entity/table, or swapping a
  reactant/ingredient, in place of porting the vg13 content is allowed **only**
  when the vg13 content depends on something not yet ported (a blocked
  prerequisite), and it must be flagged in the PR body — not buried in a code
  comment. A convenience swap that changes what the feature *is* (the
  StrangePill-for-maintenance-pill swap, a Silicate→Silicon reactant change, a
  playable race shipped as an idle critter) is not acceptable: port the vg13
  content or surface the blocked dependency as a scope candidate for the human.

## Required PR-body artifacts

### Unit-conversion ledger

If the PR ports any numeric constant, include a table proving each conversion:

```
## Unit conversion
| constant                 | vg13 value (path.dm:line)               | SS14 value | conversion          |
| ------------------------ | --------------------------------------- | ---------- | ------------------- |
| Alkycosine required_temp | 40 C / T0C+40 (Chemistry-Recipes.dm:457)| minTemp 313| K=round(40+273.15)  |
| blood transfer rate      | 12u/tick (iv_drip.dm:119)               | 6u/s       | ÷2 (2 s tick)       |
```

For every ported temperature, annotate the YAML with its Celsius source
(`# <C> C`) and show both the Celsius source and the Kelvin result
(`K = round(C + 273.15)`) in this table.

### Surface scope candidates; the human decides

A port often surfaces adjacent work the PR will not do on its own: a behaviour
left for later, a sibling bug noticed in the same file, a missing prerequisite,
a reachability descope, a forced substitution. **You do not get to decide what
happens to any of it.** Deferring, marking `wont-port`, declaring something out
of scope, or filing a ticket are all *scope decisions*, and every scope decision
belongs to the human — routed through the orchestrator. Your job is to make the
list complete, not to resolve it:

1. List every item the PR does **not** fully implement — each behaviour from the
   cited type you did not ship, plus any adjacent bug or behaviour the work
   uncovered — under a **Scope candidates (undecided)** heading in the PR body,
   each carrying its `path.dm:line` citation. Do **not** pre-label any of them
   `deferred`, `wont-port`, or `out of scope`; they stay undecided until the
   human rules.
2. Hand this list to the orchestrator when you report the PR. The orchestrator
   puts **every** item to the human, who chooses one of: **file a tracking
   ticket**, **leave it unscoped** (recorded, no ticket), or **wrap it into this
   PR** (you implement it now, on the same branch). The orchestrator tells you
   which items to wrap; you implement those and re-run the build/test loop, and
   it records the rest (ticket numbers, or "unscoped") in the PR body.

The rule that survives is **no silent gaps and no silent scope calls**: every
behaviour you don't ship is surfaced as an undecided candidate, and the human —
not you — decides its fate. When the human asks for a ticket, the orchestrator
files it; each candidate already carries the `path.dm:line` the
`require_vg13_source.py` hook needs.

### Upstream-edit pre-flight

Before opening the PR, run `git diff --name-only master...HEAD` and check each
path against the additive zones (the canonical list is "Additive zones" in
`docs/vg/divergence-policy.md`: `_vg/` trees, `docs/vg/`, `docs/superpowers/`,
`AGENTS.md`, `CLAUDE.md`, `.claude/`, `Tools/_vg/`, `.github/workflows/vg-*.yml`).
For **every** file outside them:

1. Set the PR's tier label to `tier:upstream-edit` — derive it from the diff,
   not from the (often stale) issue label.
2. If the fork edit must win on upstream conflict, add the path to
   `Tools/_vg/sync-resolutions.txt` in this PR (otherwise the next upstream
   sync silently reverts the change).

Paste the touched-upstream-files list (and their sync-resolutions status) into
the PR body; an additive-only PR states "no files outside `_vg/`".

## Merge rule

NEVER run `gh pr merge` or merge a PR through the API. You open a ready PR and
hand it back green; a human reviews and merges it. That is the only gate.

## Divergence policy

Implement additively in `_vg/` by default. If the issue specifies an
upstream edit, make the edit as small as possible. Set `tier:additive` or
`tier:upstream-edit` on the PR to match.

If the issue calls out that the upstream edit should always win against
upstream on conflict (e.g. fork branding), add the path to
`Tools/_vg/sync-resolutions.txt` in the same PR.
