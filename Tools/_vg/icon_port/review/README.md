# icon-port review tool

A local before/after gallery for the icons a PR changes, with per-icon **cancel**
checkboxes. Run it at the end of an icon-port session to eyeball every reskin and
revert the ones you don't want. Driven by the `/icon-review <pr#>` command
(`docs/vg/agents/icon-review.md`).

```
python build_review.py --pr <pr#>        # extract before/after PNGs + manifest
python serve_review.py                   # http://localhost:8753/  — tick & Submit
python apply_cancellations.py            # revert the ticked icons to baseline
```

## How it works

1. **build_review.py** resolves the PR's `base.sha`/`head.sha` from GitHub,
   computes `baseline = merge-base(base, head)` (NOT `git merge-base master HEAD`
   — a stale local master would pull in unrelated squash-merged PRs), and writes
   for every changed PNG: `before/<idx>.png` (baseline), `after/<idx>.png` (head),
   and `manifest.json`. It is alpha-aware: it flags any entry that is visibly
   identical or resized so spurious diffs stand out.
2. **serve_review.py** serves the gallery + `index.html`. Ticking icons and
   pressing **Submit** POSTs to `/submit`, which writes `cancellations.json` into
   the gallery dir (a deterministic path — no Downloads-folder guessing). If
   opened as a bare file with no server, Submit falls back to a browser download.
3. **apply_cancellations.py** restores each cancelled PNG to baseline, restores an
   RSI's `meta.json` only when its *entire* reviewed state set was cancelled
   (otherwise the kept states still need the vg13 attribution), and prunes the
   matching `path` lines from `Tools/_vg/sync-resolutions.txt`. It does **not**
   commit — the orchestrator stages, shows the diff, and commits behind the
   approval gate.

## Artifacts

`.gallery/` (the extracted PNGs + `manifest.json`) and `cancellations.json` are
runtime-only and `.gitignored`. Only the four scripts + `index.html` are tracked.

Tests: `python -m pytest test_review.py` (pure-logic: path parsing, alpha-aware
diff, and the fully-cancelled-RSI revert planner).
