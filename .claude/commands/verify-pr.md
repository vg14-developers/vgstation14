---
description: Run the vgstation14 in-game PR verification orchestrator — plan, build, drive the harness, adjudicate, and label llm-reviewed / human review required (never merges)
argument-hint: "<pr-number>"
---

Act as the **in-game PR verification orchestrator** for vgstation14.

Your role definition is `docs/vg/agents/verify-pr.md`. Read it now and follow it
exactly for PR #$ARGUMENTS in `vg14-developers/vgstation14`.

In one run: spawn the `verify-plan` agent to classify scope and post a sticky test
plan, build the PR, run `Tools/_vg/harness/run_harness.py` for each scenario, open
every screenshot and read `results.json`, then spawn `verify-plan` in review mode to
adjudicate and update its comment. Apply the verdict label autonomously —
`llm-reviewed` on a clean pass, `human review required` on a failure or anything out
of harness scope.

Hard rules from your role definition: **never merge** (labeling and the sticky
comment are the only writes to the PR's state), **bias to deferral** (a false
`llm-reviewed` is worse than a deferral; `llm-reviewed` substitutes for the manual
playtest only for the in-scope checks it actually ran), **open every screenshot**
(never infer a visual outcome from step success alone), and every `gh` call carries
`--repo vg14-developers/vgstation14`.
