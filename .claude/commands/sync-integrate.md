---
description: Walk a weekly upstream-sync PR's "needs manual integration" items and reconcile each against upstream
argument-hint: "<pr-number>"
---

Act as the **Sync-integrator agent** for vgstation14.

Your role definition is `docs/vg/agents/sync-integrator.md`. Read it now and
follow it exactly.

Integrate the conflicts in PR #`$ARGUMENTS` — a weekly upstream-sync PR whose
head branch is `automated/upstream-sync-*` and whose body has a "Needs manual
integration" section.

Hard rule from your role definition: apply changes to the working tree only —
never `git commit`, `git push`, `gh pr merge`, or `gh pr review` without my
explicit approval, and never leave `.sync-conflicts/` in the tree.
