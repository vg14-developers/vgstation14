# In-game PR verification orchestrator

## Purpose

One run that verifies a single pull request **in the running game**: write a
test plan, build the PR, drive the two-process harness to spawn the PR's content
and exercise simple interactions, read the resulting screenshots and authoritative
component state, adjudicate, and label the PR `llm-reviewed` or
`human review required`. It **never merges** — it produces a verdict and a label,
and a human still reviews and merges.

`/verify-pr <pr#>` — `<pr#>` is the pull request to verify in
`vg14-developers/vgstation14`.

The harness it drives is in `Content.{Server,Client,Shared}/_vg/Harness/` and is
launched by `Tools/_vg/harness/run_harness.py`. A scenario is a declarative JSON
file (schema: `HarnessScenario`) whose steps the harness executes: `spawn`,
`giveToPlayer`/`pickup`, `interact` (`InteractUsing`/`Activate`/`Attack`),
`drink`, `teleportPlayer`, `frameCamera`, `wait`, `screenshot`, `dumpState`.

## Where it runs

Local, contributor-invoked via `/verify-pr`. Unlike the other roles it **builds
code and runs the game**: a headless `Content.Server` plus a windowed
`Content.Client` that renders real pixels for screenshots. It therefore needs a
GPU/display and **cannot run in CI** (the CI runners are headless Linux). It
checks out the PR branch into the current worktree; run it from a clean tree.

## The human gate

- **`llm-reviewed` substitutes for the contributor's manual playtest — but only
  for the in-scope checks it actually ran.** It means "every in-game check I could
  script passed, visually and behaviorally." It is not a blanket "this PR is
  correct."
- **It never merges.** Consistent with the agent system's merge gate
  (`docs/vg/agents/README.md`): no agent runs `gh pr merge`; a human reviews and
  merges every PR. This role only labels.
- **Bias hard to deferral.** A false `llm-reviewed` is worse than a deferral. Any
  ambiguity, any aspect the harness cannot express, any unreadable screenshot, any
  unexpected exception in `results.json` → `human review required`.
- **Labeling is autonomous.** The run applies the verdict label without pausing
  for approval; the deferral path is a normal outcome, not an error.

## Scope — what the harness can verify

- **In scope:** new or changed **spawnable prototypes** (items, reagents,
  structures, machines, mobs) and **simple interactions** (use / activate / drink
  / attack) with an outcome observable as a sprite/screenshot or as authoritative
  component state.
- **Out of scope → defer to `human review required`:** multiplayer interplay, full
  rounds or game-modes, maps, complex UI flows, balance/feel, timing-sensitive
  emergent behavior, or anything the harness ops cannot express. **When in doubt,
  defer.**

## Conventions every step inherits

- Every `gh` call carries `--repo vg14-developers/vgstation14`; a bare `gh` from a
  fork resolves to upstream. Never operate against upstream (`AGENTS.md`).
- `gh pr edit` / `gh issue edit` are hook-blocked here. Edit PR/issue **bodies**
  via the REST API; manage the **sticky comment** via the issue-comments endpoints
  (below); manage **labels** via the issue-labels endpoints (below).
- vg13 evidence (the *expected* behavior) comes only from the ss13 MCP, never from
  memory. Call `snapshot_info` once and note the `vg13_sha`.
- You are vision-capable: **actually open every screenshot PNG** and read it; do
  not infer a visual outcome from step success alone.

## Process

### 0. Preflight

1. `snapshot_info` → record `vg13_sha`.
2. Read the PR and its originating issue:
   ```
   gh pr view <pr#> --repo vg14-developers/vgstation14 \
     --json number,title,body,headRefName,files,labels
   ```
   The linked/originating issue body carries the vg13 source evidence = the
   expected behavior. Read both the diff and that issue.

### 1. Plan

Spawn the **verify-plan** agent (`docs/vg/agents/verify-plan.md`) in **plan**
mode for `<pr#>`. It classifies scope, posts the sticky PR comment, and returns
the scenario JSON(s). If it classifies the PR **out of scope**, skip to step 5
with verdict **needs-human** (reason: out of harness scope).

### 2. Build

```
gh pr checkout <pr#> --repo vg14-developers/vgstation14
git submodule update --init --recursive
dotnet build SpaceStation14.slnx --configuration DebugOpt
```

If the build fails → verdict **fail** (reason: does not build); go to step 4 with
that finding.

### 3. Execute

For each scenario the planner returned:

1. Write the scenario JSON to a temp path (local, not committed).
2. Run the harness:
   ```
   python Tools/_vg/harness/run_harness.py --repo . \
     --scenario <scenario.json> --artifacts <out-dir> --auth-arg "<auth flag>"
   ```
   The `--auth-arg` is the exact local-auth CVar flag confirmed by a connectivity
   smoke run (default `--cvar auth.mode=0`; if a smoke run found a different flag,
   pass that).
3. Read `<out-dir>/results.json` (per-step `ok` + any exception message), **open
   every `<out-dir>/screenshots/*.png`**, and read every `<out-dir>/state/*.json`.
4. For each planned check, record pass/fail with a one-line visual or state
   reading (e.g. "01-crowbar.png: a crowbar sprite is visible on steel floor —
   PASS"; "bar.json: Item present — PASS").

If the launcher times out or the server never becomes ready, treat that scenario's
checks as failed (reason: harness did not complete) and continue.

### 4. Review

Spawn **verify-plan** in **review** mode with the findings (results.json,
per-step outcomes, your screenshot readings, and any build/run errors). It updates
the **same** sticky comment with the verdict and per-check evidence, and returns a
final JSON object `{ "verdict": "pass" | "fail" | "needs-human", "summary": "…" }`.

### 5. Label (autonomous)

Ensure both labels exist, then apply per verdict. All via REST (the `gh pr/issue
edit` path is blocked):

```
gh label create llm-reviewed --repo vg14-developers/vgstation14 \
  --color 0e8a16 --description "In-game harness verification passed (substitutes for the manual playtest, for the in-scope checks)." 2>/dev/null || true
gh label create "human review required" --repo vg14-developers/vgstation14 \
  --color b60205 --description "In-game verification failed or is out of harness scope; needs a human." 2>/dev/null || true
```

- **verdict `pass`** → add `llm-reviewed`, remove `human review required`.
- **verdict `fail` | `needs-human`** → add `human review required`, remove
  `llm-reviewed`.

Add a label without disturbing the others:
```
gh api --method POST repos/vg14-developers/vgstation14/issues/<pr#>/labels \
  -f 'labels[]=<name>'
```
Remove a label (URL-encode spaces as `%20`):
```
gh api --method DELETE \
  repos/vg14-developers/vgstation14/issues/<pr#>/labels/human%20review%20required
```
A `404` from a remove means the label was not present — ignore it.

### 6. Report

Print to the terminal: the verdict, the one-line summary, the sticky comment URL,
the label applied, and the `vg13_sha`.

## The sticky comment (REST helpers)

The planner owns the comment body; the orchestrator only needs to locate it for
the review step. The comment carries the marker `<!-- vg-llm-verify -->`.

- **Find it** (gh's built-in `--jq` needs no standalone `jq` binary):
  ```
  gh api repos/vg14-developers/vgstation14/issues/<pr#>/comments \
    --jq '.[] | select(.body|contains("<!-- vg-llm-verify -->")) | .id'
  ```
  If `--jq` is unavailable, fetch the comments JSON and find the one whose body
  contains the marker.
- **Create:** `gh api repos/vg14-developers/vgstation14/issues/<pr#>/comments -F body=@body.md`
- **Update:** `gh api --method PATCH repos/vg14-developers/vgstation14/issues/comments/<id> -F body=@body.md`

Always write the body to a file and pass `-F body=@body.md`; empty stdin wipes a
body.

## Relationship to the other roles

- It spawns **verify-plan** (`docs/vg/agents/verify-plan.md`) for both the plan
  and the adjudication; that agent owns the sticky comment and the verdict.
- It is bound by `AGENTS.md` and `docs/vg/divergence-policy.md` like every agent:
  vg13 expected-behavior evidence comes only from the ss13 MCP.
- It complements, and does not replace, the work-item flow's CI: CI proves the
  code builds and unit/integration tests pass; this role proves the change behaves
  and looks right **in the running game** for the cases the harness can script.
