---
description: Autonomous end-to-end loop — parity (50) → pm → spec (top 8 needs-spec) → implement (5 parallel, worktree) → prereview (5 parallel + fix-ups) → mark draft PRs ready. No approval gates; runs to completion and posts one final report.
argument-hint: ""
---

Full autonomous sweep. **Do not pause for approval between stages.** You
have pre-authorization from the user (confirmed in chat) for every
GitHub-side action this loop performs: ledger writes, `gh issue create`,
label changes, `gh issue comment`, draft PR creation, `gh pr review`,
fix-up commits, and `gh pr ready`.

All child sub-agents are Sonnet. Each one's role definition contains a
"wait for approval" hard rule — you MUST override it in the child prompt
using the wording shown in each stage below.

If any stage produces nothing actionable (parity finds no new atoms, PM
flags no `needs-spec` issues, no spec-able issues exist, no disjoint set
of 5 can be found, etc.), record that in the final report and continue
to the next stage. Do not abort the loop.

Track results from each stage in your own scratch state so the final
report (Stage 7) has everything.

## Stage 1 — Parity (Sonnet sub-agent)

Invoke Agent with `subagent_type: "general-purpose"`, `model: "sonnet"`.
Prompt body verbatim:

> Act as the **Parity agent** for vgstation14. Read `docs/vg/agents/parity.md`
> and follow it exactly, EXCEPT: you are pre-authorized to apply your
> work in this run. The orchestrating skill has confirmed blanket
> approval with the user up-front.
>
> Arguments: `--limit 50`.
>
> Workflow:
> 1. Pin `vg13_sha` and walk up to 50 atoms.
> 2. Write ledger updates directly to `docs/vg/parity/ledger.yml`, commit
>    on `master` (or whatever branch your role definition specifies).
> 3. Run `gh issue create` for each drafted issue with the correct labels.
> 4. Return a concise report: `vg13_sha`, atoms processed, ledger rows
>    touched, and the list of issue numbers created.

Record its summary. Do not re-apply anything — it already did.

## Stage 2 — PM (Sonnet sub-agent)

Invoke Agent with `subagent_type: "general-purpose"`, `model: "sonnet"`.
Prompt body verbatim:

> Act as the **PM agent** for vgstation14. Read `docs/vg/agents/pm.md`
> and follow it exactly, EXCEPT: you are pre-authorized to apply your
> work in this run. The orchestrating skill has confirmed blanket
> approval with the user up-front.
>
> Workflow:
> 1. Triage backlog, reconcile ledger ↔ issues.
> 2. Apply the backlog-hygiene label batch directly via `gh issue edit`.
> 3. Edit the pinned "Parity Roadmap" issue body with the new sequencing.
> 4. Return a concise report that includes a clearly-labelled section
>    `## Needs-spec, ordered` containing the ordered list of open
>    `needs-spec` issue numbers from your sequencing recommendation,
>    highest priority first. This list drives the next stage.
>
> Note: parity ledger updates and new issues from stage 1 are already
> on disk and in GitHub.

Parse the `## Needs-spec, ordered` list. Take the top 8. If fewer than
8 exist, take all of them. If zero, skip stages 3–6 and jump to the
final report.

## Stage 3 — Spec fan-out (parallel Sonnet sub-agents)

For each of the top-N `needs-spec` issue numbers, spawn one Agent call
in parallel (`subagent_type: "general-purpose"`, `model: "sonnet"`).
All calls in a single message. Prompt body for issue #X:

> Act as the **Spec agent** for vgstation14. Read `docs/vg/agents/spec.md`
> and follow it exactly, EXCEPT: you are pre-authorized to post the spec
> comment and swap labels. The orchestrating skill has confirmed
> blanket approval with the user up-front.
>
> Spec issue #X. Workflow:
> 1. Draft the spec comment per your role definition. It MUST include a
>    section titled `## Files touched` listing every repo file path the
>    implementation will create or modify, one per line as a bullet
>    (`- path/to/file.cs`). Be conservative — include every file you
>    expect to touch.
> 2. Post the comment with `gh issue comment`.
> 3. Swap `needs-spec` → `agent-ready` via `gh issue edit`.
> 4. Return: issue number, comment URL, and the parsed list of
>    files-touched paths.

Collect each sub-agent's files-touched list keyed by issue number.
Record any spec sub-agents that errored — drop those issues from the
candidate pool for stage 4.

## Stage 4 — Implement fan-out (5 parallel, worktree-isolated)

From the spec sub-agents' returned file lists, greedily select up to 5
issues with disjoint path sets:

- Iterate issues in PM priority order.
- Maintain a running set of already-claimed file paths.
- Include the next issue if no path in its files-touched list exactly
  matches a path in the claimed set. (Same directory, different file =
  OK. Exact same file = collision, skip.)
- Stop at 5.

If fewer than 5 disjoint issues exist, run with whatever you have. If
zero, record that and skip to the final report.

For each selected issue, spawn one Agent call in parallel
(`subagent_type: "general-purpose"`, `model: "sonnet"`,
`isolation: "worktree"`). All calls in a single message. Prompt body
for issue #X:

> Act as the **Work-item agent** for vgstation14. Read
> `docs/vg/agents/work-item.md` and follow it exactly, EXCEPT: you are
> pre-authorized to push your branch and open a draft PR without
> further approval. The orchestrating skill has confirmed blanket
> approval with the user up-front.
>
> Implement issue #X end-to-end:
> 1. Branch name: `agent/issue-X-<short-slug>`.
> 2. Implement per the spec comment on the issue.
> 3. Run `dotnet build` and ensure it compiles before pushing. If it
>    does not compile after a reasonable fix attempt, stop, push what
>    you have, and report the failure — do NOT open the PR.
> 4. Commit, push, open a **draft** PR with `gh pr create --draft`
>    linking the issue (`Closes #X`).
> 5. Return: issue number, branch name, PR number, PR URL, build
>    result.

If a sub-agent reports a build failure or any other blocker, record it
in your scratch state but do NOT block the rest of the sweep. The
blocked branch stays unmerged for human follow-up; that PR drops out of
stages 5–6.

## Stage 5 — Prereview fan-out + fix-ups

For each PR successfully opened in stage 4, spawn one Agent call in
parallel (`subagent_type: "general-purpose"`, `model: "sonnet"`).
Prompt body for PR #Y:

> Act as the **Reviewer agent** for vgstation14. Read
> `docs/vg/agents/reviewer.md` and follow it exactly, EXCEPT: you are
> pre-authorized to post your review with `gh pr review`. The
> orchestrating skill has confirmed blanket approval with the user
> up-front.
>
> Review PR #Y. After posting, return: PR number, overall verdict
> (one of `clean`, `non-blocking`, `blocking`), and — if `blocking` —
> a bulleted list of each blocking finding with `file:line`, what is
> wrong, and what the fix should be.

For each PR whose verdict is `blocking`, spawn a fix-up Agent call in
parallel across PRs (`subagent_type: "general-purpose"`,
`model: "sonnet"`, `isolation: "worktree"`). Prompt body for PR #Y:

> Act as the **Work-item agent** for vgstation14. You are pre-authorized
> to push fix-up commits to PR #Y without further approval.
>
> Apply the following blocking pre-review findings to PR #Y:
>
> <paste the bulleted list from the prereview sub-agent's return verbatim>
>
> Workflow:
> 1. `gh pr checkout Y` into this worktree.
> 2. Apply each fix.
> 3. Run `dotnet build`. If it fails, stop and report which fix broke it.
> 4. Commit (single commit, message `fix(prereview): address blocking
>    findings`) and push.
> 5. Return: PR number, fix-up commit SHA, build result.

## Stage 6 — Mark draft PRs ready

For every PR opened in stage 4 that survived stage 5 (no permanent
blocker):

1. Verify the latest commit on the PR branch builds. Use a fresh
   worktree (`git worktree add`) so you don't disturb the orchestrator's
   working copy. Run `dotnet build`.
2. If the build is green AND (stage-5 verdict was `clean` or
   `non-blocking`) OR (verdict was `blocking` and fix-ups built green),
   run `gh pr ready <PR>` to take it out of draft.
3. Otherwise, leave it in draft and post one `gh pr comment` explaining
   what is outstanding (red build, fix-ups that broke the build, etc.).

Clean up any worktrees you created.

## Stage 7 — Final report

Post one consolidated message back to the user:

- **Parity:** `vg13_sha`, atoms processed, new issues created (numbers).
- **PM:** label-batch size, roadmap edit applied (y/n), top-N
  `needs-spec` issues sent to stage 3.
- **Spec:** per-issue spec comment URL; any spec failures.
- **Implement:** for each selected issue → PR number, PR URL, build
  result; list any issues that dropped out and why.
- **Prereview:** per-PR verdict; whether a fix-up sub-agent ran and its
  build result.
- **Ready:** PRs moved out of draft vs. left in draft (with reason).

That ends the loop. The user reviews and merges on their own time.
