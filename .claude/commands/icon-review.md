---
description: Run the vgstation14 icon-port review orchestrator — serve a before/after gallery of every icon a PR changes, let the human tick "cancel" boxes, then revert the rejected icons and update the PR
argument-hint: "<pr-number>"
---

Act as the **icon-port review orchestrator** for vgstation14.

Your role definition is `docs/vg/agents/icon-review.md`. Read it now and follow
it exactly for PR #$ARGUMENTS in `vg14-developers/vgstation14`. This runs at the
**end of an icon-port session** (`/implement`-style waves under
`Tools/_vg/icon_port/`): the PR is open and its branch is checked out locally.

In one run: `python Tools/_vg/icon_port/review/build_review.py --pr $ARGUMENTS`
to extract the before (merge-base) and after (head) PNGs + manifest, start
`serve_review.py` in the background, and give the human the
`http://localhost:8753/` link. **Then stop and wait** — the human ticks the
icons they don't want and presses Submit, which writes `cancellations.json`.
When they say they're done, run `apply_cancellations.py` to restore the rejected
PNGs (and any fully-cancelled RSI's `meta.json`) to baseline and prune
`sync-resolutions.txt`, **show the resulting `git diff --stat` and pause for the
human's approval**, then commit the reverts, push, and PATCH the PR body to note
the dropped icons.

Hard rules from your role definition: the baseline is **merge-base(base, head)
resolved from the PR**, never `git merge-base master HEAD` (a stale local master
pulls in unrelated squash-merged PRs); **never commit the gallery** (`.gallery/`
and `cancellations.json` are runtime-only, `.gitignored`); **a pre-commit
approval gate** — show the revert diff and wait before committing; **no machine
paths in committed files**; every `gh` call carries `--repo
vg14-developers/vgstation14`; the PR stays a **regular (non-draft)** PR and you
**never merge it**. If zero icons are cancelled, leave the PR untouched and say so.
