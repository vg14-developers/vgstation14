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
every PR against its linked issue, watch CI and dispatch fix agents until all
`N` PRs are green, then report.

Hard rule from your role definition: **never run `gh pr merge`.** The human gate
is merge — you hand back green, review-ready PRs and a human merges them.
