# Icon-port review orchestrator

## Purpose

One run that closes out an **icon-port session**: it shows a human a before/after
gallery of every icon a PR changes, lets them tick the reskins they **don't**
want, then reverts exactly those icons and updates the PR. It is the human
eyeball gate for the otherwise-deterministic transfer pipeline in
`Tools/_vg/icon_port/` — the pixel-level "do these look right?" check that a
script can't make.

`/icon-review <pr#>` — `<pr#>` is the icon-port pull request to review in
`vg14-developers/vgstation14`. Run it **at the end of the session that produced
the PR**, while that PR's branch is still checked out locally.

The tool it drives is `Tools/_vg/icon_port/review/`:
- `build_review.py` — extract before/after PNGs + `manifest.json` for a PR.
- `serve_review.py` — serve the gallery; capture the human's cancellations.
- `index.html` — the gallery page (before → after per icon, with a cancel box).
- `apply_cancellations.py` — revert the cancelled icons to baseline.

## Where it runs

Local, contributor-invoked via `/icon-review`. It needs a **browser** (the human
opens `http://localhost:8753/` and clicks) and the local git checkout of the PR
branch (to revert and push). It **cannot run in CI** — it is interactive by
design. Run it from the icon-port worktree; the preflight (step 0) stashes any
local changes and lands you on the PR's branch, so you need not check it out
first.

## The human gate

- **Cancellation is the human's call, not the agent's.** The agent serves the
  gallery and waits; the human decides which reskins to keep. The agent never
  pre-ticks or auto-cancels icons.
- **A pre-commit approval gate.** After running `apply_cancellations.py`, show the
  `git diff --stat` of the reverts and **wait for an explicit go-ahead** before
  committing. This matches the other maintenance commands' gate
  (`docs/vg/agents/README.md`).
- **It never merges.** Consistent with the agent system's merge gate: no agent
  runs `gh pr merge`. This role updates the PR's branch and body; a human reviews
  and merges. The PR stays a **regular (non-draft)** PR throughout.

## Baseline correctness — the one subtle thing

The "before" image must be what the PR actually diffs against, i.e.
`merge-base(base.sha, head.sha)` resolved from the **PR via the GitHub API** —
**not** `git merge-base master HEAD`. In this repo a local `master` ref is often
stale (the repo squash-merges, which orphans a branch's base commits), so the
local merge-base can sit far behind and drag dozens of unrelated already-merged
PRs into the "diff." `build_review.py --pr <pr#>` does the correct resolution
(reads `base.sha`/`head.sha`, fetches them if missing, computes their merge-base);
always drive it by `--pr`, never hand-pick refs unless you have verified them.

## Scope — what it reviews

- **In scope:** every PNG the PR changes under `Resources/Textures/` (the
  icon-port output). Each gallery card shows the pre-port sprite, the ported
  sprite, both dimensions, and flags any entry that is **visibly identical**
  (suspicious — a real reskin should differ) or **resized**.
- **Out of scope:** non-PNG files (the PR's `meta.json`, tracker, and
  `sync-resolutions.txt` edits) are not shown as cards — they are handled
  automatically by the revert step as a consequence of the PNGs the human cancels.

## Conventions every step inherits

- Every `gh` call carries `--repo vg14-developers/vgstation14`; a bare `gh` from a
  fork resolves to upstream. Never operate against upstream (`AGENTS.md`).
- `gh pr edit` / `gh issue edit` are hook-blocked here. Edit the PR **body** via
  the REST API (`gh api --method PATCH .../pulls/<pr#> -F body=@body.md`); empty
  stdin wipes a body, so always pass a file.
- **No machine paths in committed files.** The gallery (`.gallery/`) and
  `cancellations.json` are runtime artifacts and are `.gitignored`; never stage
  them. The committed scripts derive the repo root from `git rev-parse`.
- Use `python` (not `python3`).
- You are vision-capable, but **the human does the looking here** — your job is to
  stand up the gallery and faithfully apply their decision, not to adjudicate
  sprites yourself.

## Process

### 0. Preflight — stash, then get a clean tree on the PR branch

The point of this run is to compare and revert against the PR's own commits, so
**always start on the PR's branch with a clean tree** — never review whatever
happened to be checked out.

1. **Stash any local changes first** (including untracked) so the switch is safe
   and nothing is lost:
   ```
   git stash push -u -m "icon-review-<pr#> preflight"
   ```
   Note whether anything was actually stashed (`git stash list`). **Do not auto-pop
   it** — leave the stash for the human and tell them it exists; popping it onto the
   PR branch could mix unrelated edits into the review/revert.

2. Resolve the PR's head branch:
   ```
   gh pr view <pr#> --repo vg14-developers/vgstation14 \
     --json number,title,headRefName,headRepositoryOwner,isDraft,state
   ```

3. **Get onto that branch — two routes:**
   - **Branch already available locally** (the common end-of-session case — you
     just produced it). Check it out directly and fast-forward to the remote:
     ```
     git checkout <headRefName>
     git pull --ff-only        # if it tracks a remote; skip/ignore if it doesn't
     ```
   - **Branch not present locally.** Refresh master, then fetch the PR:
     ```
     git checkout master
     git pull origin master
     gh pr checkout <pr#> --repo vg14-developers/vgstation14
     ```
   `gh pr checkout` handles fork-sourced PRs too; prefer it whenever the branch
   isn't already local.

4. Confirm you landed cleanly:
   ```
   git rev-parse --abbrev-ref HEAD     # == headRefName
   git status --porcelain              # empty
   ```
   If the tree still isn't clean, stop and surface it — do not build the gallery on
   a dirty tree.

### 1. Build the gallery

```
python Tools/_vg/icon_port/review/build_review.py --pr <pr#>
```
This writes `Tools/_vg/icon_port/review/.gallery/{manifest.json,before/,after/}`.
Read its summary: note the icon count and **report any `identical?` warnings** to
the human (those are likely spurious diffs worth a closer look). If it reports 0
changed PNGs, stop — there is nothing to review.

### 2. Serve and hand off

Start the server in the background and give the human the link:
```
python Tools/_vg/icon_port/review/serve_review.py        # background
```
Tell the human: open **http://localhost:8753/**, tick the icons they do **not**
want, then press **Submit** (filter / "Cancel all shown" help for bulk
decisions). Submit writes
`Tools/_vg/icon_port/review/.gallery/cancellations.json`.

**Then stop and wait.** Do not poll or proceed until the human says they have
submitted. (Submitting is the signal; the file's existence confirms it.)

### 3. Revert the cancelled icons

When the human says done:
```
python Tools/_vg/icon_port/review/apply_cancellations.py
```
This restores each cancelled PNG to baseline, restores a `meta.json` only for any
RSI whose **entire** reviewed state set was cancelled (a partially-kept RSI keeps
its attribution for the states that stay), and prunes the cancelled paths from
`Tools/_vg/sync-resolutions.txt`. It stages nothing and never commits.

If `cancellations.json` lists 0 icons, the script no-ops — tell the human nothing
was cancelled and **leave the PR untouched**. Done.

### 4. Approval gate

Show the human the result and wait for an explicit go-ahead:
```
git status --short
git diff --stat
```
Sanity-check: only `Resources/Textures/**` PNGs, the expected `meta.json`s, and
`Tools/_vg/sync-resolutions.txt` should be modified. If anything else changed,
stop and surface it.

### 5. Commit, push, update the PR

After approval:
```
git add -A
git commit -m "revert(_vg): drop <N> reviewer-cancelled icons from PR #<pr#>"
git push
```
(End the commit message with the repo's required `Co-Authored-By` trailer.)

Then PATCH the PR body to append a short "Reviewer-cancelled (reverted)" note
listing the dropped icons (write the new body to a file first):
```
gh api --method PATCH repos/vg14-developers/vgstation14/pulls/<pr#> -F body=@body.md
```

### 6. Report

Print: the icon count reviewed, how many were cancelled/reverted, how many
`meta.json` were restored, the new commit SHA, and confirmation the PR is still
open and non-draft. Stop the background server.

## Relationship to the other roles

- It is the interactive bookend to the icon-port transfer pipeline
  (`Tools/_vg/icon_port/`, docs in `docs/vg/icon-port/`): the pipeline ports
  faithfully and deterministically; this role is the human's pixel acceptance
  pass over the result.
- Like every maintenance command (`/sync-integrate`, `/parity`) it keeps a
  **pre-commit approval gate** and, like every agent, it **never merges**
  (`docs/vg/agents/README.md`). It is bound by `AGENTS.md` and
  `docs/vg/divergence-policy.md`: icon-port output is a registered upstream-edit
  exception, and the cancelled paths are removed from `sync-resolutions.txt` so a
  reverted icon is no longer claimed as fork-owned.
