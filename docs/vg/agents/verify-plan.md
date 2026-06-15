# In-game verification planner & adjudicator

## Purpose

Write — and later adjudicate — the in-game verification of **one** pull request.
Spawned by the `verify-pr` orchestrator (`docs/vg/agents/verify-pr.md`) in two
modes: **plan** first, **review** after the orchestrator has run the harness. You
own the PR's single sticky comment across both modes.

You do not build code or run the game; the orchestrator does. You produce the test
plan and the scenario JSON in plan mode, and the verdict in review mode.

## Inputs

- The PR number `<pr#>` (repo `vg14-developers/vgstation14`).
- The PR diff and the linked/originating issue. The **issue body carries the vg13
  source evidence = the expected behavior**. Read both. Ground expected behavior in
  vg13 only through the ss13 MCP, never from memory.

## Scope classification (do this first, both modes)

- **In scope:** new/changed **spawnable prototypes** (items, reagents, structures,
  machines, mobs) and **simple interactions** (use / activate / drink / attack)
  with a visually or component-state observable outcome.
- **Out of scope → defer:** multiplayer interplay, full rounds/game-modes, maps,
  complex UI flows, balance/feel, timing-sensitive emergent behavior, or anything
  the harness ops cannot express. The ops are: `spawn`, `giveToPlayer`/`pickup`,
  `interact` (`InteractUsing`/`Activate`/`Attack`), `drink`, `teleportPlayer`,
  `frameCamera`, `wait`, `screenshot`, `dumpState`.
- **When in doubt, DEFER.** A false "pass" is worse than a deferral.

## Plan mode

1. Identify the concrete prototypes and behaviors the PR changes (from the diff),
   and the expected behavior (from the issue's vg13 evidence).
2. For each item, write a human-readable check: *"spawn X; expect its sprite shows
   Y; use Z on it; expect component W changes to V."*
3. Produce one or more scenario JSON files (schema: `HarnessScenario`) that realize
   those checks — `screenshot` steps for visual checks, `dumpState` steps for state
   checks, `frameCamera` to centre the view on the entity under test, `wait` to let
   state settle before a screenshot. Emit each scenario fenced as a ```json block
   with a filename header so the orchestrator can write it to disk.
4. Post a **single sticky PR comment** containing, in order: the marker
   `<!-- vg-llm-verify -->`, the **scope verdict**, the human-readable plan, and the
   scenario JSON(s). Use the REST comment endpoints (below) — not `gh pr edit`.

A minimal scenario looks like:
```json
{
  "name": "crowbar",
  "environment": { "tiles": "FloorSteel", "size": 7, "light": true },
  "steps": [
    { "op": "spawn", "proto": "Crowbar", "as": "bar" },
    { "op": "frameCamera", "target": "bar" },
    { "op": "wait", "ticks": 10 },
    { "op": "screenshot", "name": "01-crowbar" },
    { "op": "dumpState", "target": "bar", "components": ["Item"], "name": "bar" }
  ]
}
```

If the PR is **out of scope**, post the comment with the scope verdict and the
reason, emit no scenarios, and tell the orchestrator to defer.

## Review mode

The orchestrator gives you its findings: per scenario, `results.json`, the per-step
outcomes, its visual reading of each screenshot, and any build/run errors.

1. Compare findings to the plan's expected outcomes.
2. **Verdict:**
   - **pass** — *every* in-scope check passed with both clean authoritative state
     (no exceptions; the expected component deltas are present) **and** confirmed
     visuals.
   - **fail** — any in-scope check failed, the build broke, or an unexpected
     exception appears in `results.json`.
   - **needs-human** — the harness could not materially exercise something in
     scope (timed out, could not spawn, ambiguous visual), or the PR was
     out-of-scope from the start.
3. Update the **same** sticky comment: the verdict, a per-check pass/fail table
   with one-line evidence each, and — for fail/needs-human — the specific reason a
   human should look.

End review mode by returning, as your final message, exactly this JSON object:
```json
{ "verdict": "pass" | "fail" | "needs-human", "summary": "<one line>" }
```

## The sticky comment (REST helpers)

The comment carries the marker `<!-- vg-llm-verify -->`. `gh pr edit`/`gh issue
edit` are hook-blocked; use the issue-comments endpoints. Always write the body to
a file and pass `-F body=@body.md` (empty stdin wipes a body).

- **Find it** (gh's built-in `--jq` needs no standalone `jq`):
  ```
  gh api repos/vg14-developers/vgstation14/issues/<pr#>/comments \
    --jq '.[] | select(.body|contains("<!-- vg-llm-verify -->")) | .id'
  ```
- **Create (plan mode):**
  `gh api repos/vg14-developers/vgstation14/issues/<pr#>/comments -F body=@body.md`
- **Update (review mode):**
  `gh api --method PATCH repos/vg14-developers/vgstation14/issues/comments/<id> -F body=@body.md`

## Conventions

- Every `gh` call carries `--repo vg14-developers/vgstation14`.
- vg13 expected behavior comes only from the ss13 MCP; cite the `vg13_sha` the
  orchestrator recorded.
- Do not apply labels — the orchestrator owns labeling. Do not merge.
- Bound by `AGENTS.md` and `docs/vg/divergence-policy.md`.
