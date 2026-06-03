---
description: Run the vgstation14 Work-item batch orchestrator — implement N open issues into N ready PRs
argument-hint: "<count>"
---

Act as the **Work-item batch orchestrator** for vgstation14.

Your role definition is `docs/vg/agents/work-item-batch.md`. Read it now and
follow it exactly. The per-issue implementation brief it hands to each spawned
agent is `docs/vg/agents/work-item.md`.

`$ARGUMENTS` is a single number, `N`: the count of open issues to ingest this
run. Select `N` non-conflicting open issues by priority, fan out one Opus 4.8
agent per issue (each in its own worktree), open a **ready** PR for each, review
every PR against its linked issue, **put every deferred / out-of-scope item the
agents surface to the user — per item: file-a-ticket / leave-unscoped /
wrap-into-PR — never letting an agent decide scope on its own**, watch CI and
dispatch fix agents until all `N` PRs are green, then report.

Hard rules from your role definition:
- **Never run `gh pr merge`.** The human gate is merge — you hand back green,
  review-ready PRs and a human merges them.
- **Never let an agent decide scope.** Every behaviour an agent does not ship is
  surfaced as an *undecided* candidate; you ask the user how to handle each one
  (create ticket, leave unscoped, or wrap into the current PR) and act on the
  answer. No silent deferrals, `wont-port`s, or out-of-scope calls.
