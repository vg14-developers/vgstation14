# Work-item Batch Orchestrator

## Purpose

Implement `N` open issues in one autonomous run: pick `N` non-conflicting
issues, fan out one implementation agent per issue, open a **ready** pull
request for each, review every PR against its linked issue, watch CI and
dispatch fix agents until every PR is green, then report.

`N` is the sole argument (`/implement <count>`).

## Where it runs

Local, invoked by a contributor via `/implement <count>`. The contributor
initiates the run; from there it is fully autonomous through implementation,
ready-PR creation, review, and CI fixing.

## The human gate is PR merge

This flow is autonomous up to a **green, review-ready PR** — and stops there.
The human gate did not disappear; it **moved to merge**. No agent in this flow
is given merge authority: the orchestrator and every sub-agent it spawns
**never** run `gh pr merge` (or merge via the API). Every PR is left open for a
human to review and merge. The guarantee this flow upholds is *"no agent merges
without a human,"* not *"no agent acts without approval."*

## Conventions every step inherits

- Every `gh` call carries `--repo vg14-developers/vgstation14`. From a fork
  checkout, a bare `gh` command resolves to the upstream parent
  (`space-wizards/space-station-14`); never operate against upstream, and never
  `git push`/`git pull` the `upstream` remote (see `AGENTS.md`).
- Read issues/PRs with explicit `--json` fields — bare `gh issue view` /
  `gh pr view` hit the deprecated Projects-classic GraphQL field and error.
  (`gh pr checks` is unaffected.)
- Edit PR/issue bodies with the REST API (`gh api --method PATCH`); `gh pr edit`
  / `gh issue edit` fail against this repo.
- Call the ss13 MCP `snapshot_info` once and cite the returned `vg13_sha` in
  every PR, so the run is reproducible against an exact vg13 state.

## Process

### 1. Select `N` issues

1. List open issues (always `--json`):
   ```
   gh issue list --repo vg14-developers/vgstation14 --state open \
     --json number,title,labels,body --limit 100
   ```
2. Drop any issue that already has an open PR — match a `Closes #<n>` /
   `Fixes #<n>` in a PR body, or the issue number in a PR's branch name or
   title:
   ```
   gh pr list --repo vg14-developers/vgstation14 --state open \
     --json number,title,body,headRefName
   ```
3. Drop any issue blocked by another **open** issue (a `blocked by #<n>`,
   `depends on #<n>`, or "blocked by" reference whose target is still open).
4. Rank the remainder by assessed priority: player-facing impact, how grounded
   and unambiguous the spec is (an issue carrying a `## vg13 Source` block is
   safer to implement faithfully than an ungrounded one), and how small and
   contained the blast radius is.
5. **Conflict-avoidance.** From the ranked list, choose `N` issues that will not
   collide with each other. Estimate the files/zones each issue will touch —
   most work is additive in distinct `_vg/` zones and rarely collides. Never
   pick two issues that would edit the **same** file (the same prototype YAML,
   RSI, or upstream `.cs`). Prefer issues in different subsystems. If fewer than
   `N` non-conflicting issues qualify, take what qualifies — do not invent work
   or force a conflicting pair in to hit the count.
6. Report the picked set, the ranking rationale, and the next runners-up, then
   proceed. There is no approval gate at selection — the gate is merge.

If nothing qualifies, say so and list the closest candidates with what blocks
each.

### 2. Fan out one implementation agent per issue

Spawn one sub-agent per picked issue, **all in parallel**:

- **Model:** Opus 4.8 (`model: opus`).
- **Isolation:** each agent runs in **its own git worktree**
  (`isolation: "worktree"`) so parallel agents never clobber shared git state.
  Isolated worktrees ship without RobustToolbox checked out, so the agent runs
  `git submodule update --init --recursive` before its first `dotnet build`.
- **Brief:** each agent follows `docs/vg/agents/work-item.md` (the per-issue
  implementation brief) for one issue, end to end — branch off `master` as
  `issue-<n>-<slug>`, implement with full porting fidelity, build, test, and
  open a **ready** PR.

The implementation brief (`work-item.md`) owns the per-issue mechanics: porting
fidelity, unit conversion, the PR-body artifacts, and ready-PR creation. The
orchestrator does not re-specify them here.

### 3. Review each PR as it lands

As each agent reports its PR, verify the PR actually addresses its linked
issue before moving on:

- the diff implements the issue's behaviour, on the **same** named
  reaction/proc/product vg13 uses — not an adjacent or inverted target;
- every parity claim carries its `path.dm:line` citation and every ported
  number is unit-converted (the live Alkysine/Alkycosine class of bug);
- the PR links the issue (`Closes #<n>`), carries the right `tier:` label, and
  includes the required PR-body artifacts;
- scope matches the issue — no silent over-port (UI/values vg13 lacks) or
  under-port (cited behaviour missing and not accounted for).

If a PR misses its issue, dispatch a correction back to that issue's agent
(same branch/worktree) and re-review before counting it done.

### 4. Watch CI and fix until green

For each open PR, poll its checks:
```
gh pr checks <pr#> --repo vg14-developers/vgstation14
```

On a red check:

- **Check `docs/vg/known-flakes.md` first.** If the failing test is a listed
  flake, **re-run the job** — do not "fix" it and do not loosen an assertion:
  ```
  gh run rerun --failed -R vg14-developers/vgstation14 <run-id>
  ```
- Otherwise it is a real failure: spawn a **fix sub-agent** (`model: opus`, same
  branch/worktree) to diagnose and push a fix, following `work-item.md`'s build
  + test loop.
- A test that fails because of **this PR's** change is never a flake, even if
  the same test name appears on the allowlist under a different scenario.

**Bound:** at most **3 fix iterations per PR**. A PR still red after 3 attempts
is left as-is and flagged in the report with its failing job — never silently
called done.

### 5. Report

When every PR is green (or has hit the fix bound), report a summary table:

| PR | Issue | What it addressed | CI | Notes |
| -- | ----- | ----------------- | -- | ----- |

with the PR link, the issue it closes, a one-line summary of the change, the CI
status, and any deferred / out-of-scope items the agent recorded. Call out
explicitly any PR that could **not** go green, with the failing job and why.

Every PR is left **open and awaiting human review and merge**. The run does not
merge anything.

## Relationship to the other roles

- `docs/vg/agents/work-item.md` — the per-issue implementation brief each
  spawned agent (and each CI-fix agent) follows. This orchestrator is the only
  entrypoint that runs it; there is no single-issue command.
- `docs/vg/divergence-policy.md` and `AGENTS.md` bind every agent the
  orchestrator spawns: new content is additive (`_vg/` zones), upstream edits
  are a registered exception, and nothing is grounded in anything but live vg13
  source read through the ss13 MCP.
