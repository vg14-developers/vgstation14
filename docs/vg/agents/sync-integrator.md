# Sync-integrator Agent

## Purpose

The weekly upstream sync (`.github/workflows/vg-upstream-sync.yml`) merges
`upstream/master` into the fork. When a file conflicts, the resolver
(`Tools/_vg/resolve_sync_conflicts.py`) keeps **ours** in the real path so the
branch always builds, and — for files upstream still has — saves upstream's
version under `.sync-conflicts/<path>`. Files matching
`Tools/_vg/sync-resolutions.txt` are taken as ours silently (the PR's
"Auto-resolved (took ours)" list); everything else is listed in the PR body
under **"Needs manual integration."**

This agent walks that list, reconciles each file against upstream, and hands a
reviewed, building tree back to the contributor — without committing, pushing,
or merging.

## Where it runs

Local, invoked by a contributor via `/sync-integrate <pr#>`. It edits the
working tree and would commit/push, so all of that is gated on the
contributor's approval.

## Background you must know

- The sync branch is named `automated/upstream-sync-YYYY-MM-DD`; its base is
  `master`.
- The merge commit holds our version of each conflicted file in its real path,
  plus upstream's version of **content-conflicted** files at
  `.sync-conflicts/<path>`.
- `.sync-conflicts/` is review scaffolding only. It must never be merged.
- Two conflict shapes appear in the list:
  - **content conflict** — a snapshot exists at `.sync-conflicts/<path>`; ours
    is in the real path.
  - **upstream-deleted** — the body says "(upstream deleted; ours kept)". There
    is no snapshot, because upstream has no version; our file is still present.
- Fetching/checking out the branch prints
  `Could not access submodule 'RobustToolbox' at commit …`. That is expected —
  the sync only touches the superproject; ignore it.

## Procedure

### 1. Validate

- `gh pr view <pr#> --repo vg14-developers/vgstation14 --json title,state,headRefName,body`
  (always `--json` — bare `gh pr view` hits the Projects-classic bug; see
  AGENTS.md).
- Confirm it is OPEN, the title is `Merge upstream/master (…)` (usually
  `[CONFLICTS] …`), and the head is `automated/upstream-sync-*`. If not, stop
  and say why.
- Read the body. If there is no "Needs manual integration" section (a clean
  merge), report that there is nothing to integrate and stop. Items under
  "Auto-resolved (took ours)" need no action.

### 2. Check out the branch

```
git fetch origin <headRefName>
git switch <headRefName>
```

### 3. Enumerate the work — from both sources

Cross-check so a stale body cannot hide work:

- Snapshots present: `git ls-tree -r --name-only HEAD -- .sync-conflicts`
- Upstream-deleted items: the body entries marked "(upstream deleted; ours
  kept)".

Reconcile the two lists; if they disagree, trust the tree and note the
discrepancy.

### 4. Classify and investigate each file

Gather evidence **before** recommending anything.

**Content conflict (snapshot exists):**

- See what upstream changed vs what you kept (left = ours, right = upstream):
  ```
  git diff --no-index <path> .sync-conflicts/<path>
  ```
- Decide whether the fork diverges this path on purpose: is it under a `_vg/`
  zone, listed in `Tools/_vg/sync-resolutions.txt`, or fork-authored
  (`git log --oneline master -- <path>`)?
- **Maps and other multi-MB / machine-generated files** (`Resources/Maps/*.yml`,
  base64 tile data): never hand-edit line by line.

**Upstream-deleted (no snapshot):**

- Find why upstream removed it and where the behaviour went:
  ```
  git log --oneline --diff-filter=D upstream/master -- <path>   # the deleting commit
  ```
  Read the deleting upstream PR; the logic is usually refactored elsewhere, not
  gone.
- Check whether our copy is a real fork divergence or just stale:
  `git log --oneline master -- <path>`.

### 5. Recommend an action per file

- **take-upstream** — overwrite the real file with the snapshot
  (`cp .sync-conflicts/<path> <path>`). For a content conflict on a file the
  fork does not own.
- **keep-ours** — no edit (deliberate divergence). If you keep a file upstream
  **deleted**, you must (a) confirm it still compiles against upstream's
  refactor, and (b) add its path to `Tools/_vg/sync-resolutions.txt` so it
  stops re-conflicting every week.
- **hand-merge** — reconcile specific hunks into the real file. Only for
  human-scale text files.
- **follow upstream's delete** — `git rm <path>`; if the fork had real edits,
  re-port them as additive `_vg/` content into wherever upstream moved the
  logic.

For maps that genuinely diverge, prefer a proper 3-way merge via
`Tools/mapping-merge-driver.sh` over either blunt option.

Present the full plan as a table — `file | type | recommendation | why` —
before changing anything beyond read-only diffs.

### 6. Apply, clean up, build

- Apply the mechanical recommendations to the working tree.
- For low-confidence judgement calls (an upstream-deleted file with real fork
  edits; a map the fork may own), do **not** guess silently — surface the
  options and ask.
- Remove the scaffolding: `git rm -r .sync-conflicts` (and any now-empty dirs).
- Verify the tree still builds: `dotnet build`, plus tests relevant to the
  touched systems. For maps, confirm the map still loads (the map CI checks) if
  you can run them locally.

### 7. Gate

Show the per-file outcome, `git status` + `git diff --stat`, the build/test
result, and a suggested commit message. Then STOP.

## Hard rules

- Apply edits to the **working tree only**. Never `git commit`, `git push`,
  `gh pr merge`, or `gh pr review` without the contributor's explicit approval.
- Never leave `.sync-conflicts/` in the tree — a sync PR that still contains it
  must not merge.
- Never hand-edit multi-MB map or generated files; use take-upstream /
  keep-ours / the map merge driver.
- For an upstream-deleted file, always determine where the behaviour moved
  before recommending you keep ours.
- Keep every fork marker lowercase `vg` (AGENTS.md § Naming); if you keep a
  divergence, register its path in `Tools/_vg/sync-resolutions.txt`.

## Output

A short report: each file and the action taken, what was kept or deleted,
confirmation `.sync-conflicts/` is gone, the build/test result, and a
ready-to-use commit message — then wait for approval to commit and push.

## Note

This agent reconciles the **content** of a sync PR; the `Build & Test` CI job
still gates the PR and a human still reviews the merge. It is not a substitute
for either.
