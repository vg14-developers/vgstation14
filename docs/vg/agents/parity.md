# Parity Catalog orchestrator

## Purpose

One run that keeps the parity catalog current: **discover** vg13 content systems
that aren't tracked yet and file up to **10** of them as `parity` issues,
**reconcile** the board status of already-tracked units against current vg14,
**verify** both, then **report**. Spawns two sub-agents (discover-and-file,
reconcile), checks their work itself, and stops at a report.

`/parity [focus]` — `focus` is an optional filter scoping the discovery sweep to a
folder or domain (e.g. `code/modules/power` or `medical`); omit it to sweep the
whole tree.

The catalog model is `docs/vg/parity-scheme.md`: a **unit** is a content system
(folder-anchored interaction loop), the **issue body** is the immutable vg13
evidence, and **all mutable status lives in Projects v2 board fields** — never in
the body, never in a committed file.

## Where it runs

Local, contributor-invoked via `/parity`. Autonomous through discovery, filing
(≤10), reconcile, and verification; it stops at a report. It does not build code
and opens no PRs, so its sub-agents need no worktree isolation.

## The human gate

- **Caps, never floods.** At most **10 new units filed per run**. Discoveries
  beyond 10 are reported, not filed.
- **Fidelity is never set mechanically.** Presence / Reachability / Coverage are
  mechanically checkable and may be written; **Fidelity** is a judgment call —
  the reconcile agent *proposes* a change and flags it for human/playtest
  confirmation, it never writes it.
- **The `needs-playtest` label marks the fidelity gate.** When a unit reaches
  `Presence = Present` AND `Reachability = In-round` AND has no human-confirmed
  Fidelity, the reconcile agent applies the `needs-playtest` label — the durable,
  queryable marker that build + map-wire are done and only the human "does it feel
  like vg13?" playtest remains. The agent **only adds** this label; a **human
  removes it** after playtest (when they set Fidelity). The agent never sets
  Fidelity and never removes the label.
- **No destructive issue ops.** Agents create `parity` issues and may add the
  `needs-playtest` label to a tracked unit; they never close, otherwise relabel,
  or edit existing issues outside their own run's filings.

## Board write authority

The catalog's status lives on the org-owned Projects v2 board **"vgstation14
Parity"** (`vg14-developers` project #3; field schema and setup in
`docs/vg/parity/board-setup.md`). Board writes **work in this environment** —
verified: the contributor token reads and mutates Projects v2 over GraphQL, and the
repo's upstream-guard hook permits the projects subcommand when it targets the fork
owner (`--owner vg14-developers`). So **board-write is the normal mode** — agents
add items and set fields directly via `gh project item-create` / `item-edit`.

A run still **preflights** board-write with a no-op probe, so a contributor whose
token lacks Projects access degrades gracefully instead of erroring:

- **`board-write`** (default) — the probe succeeds; agents write the board.
- **`issue-only`** (fallback) — the probe fails; agents file issues and emit a
  **board-change plan** for a human to apply. The run is still useful.

## Conventions every step inherits

- Every `gh` call carries `--repo vg14-developers/vgstation14`; a bare `gh` from a
  fork resolves to upstream. Never operate against upstream (`AGENTS.md`).
- Read issues with explicit `--json` fields — bare `gh issue view` hits the
  deprecated Projects-classic field and errors.
- Call ss13 MCP `snapshot_info` once; cite the returned `vg13_sha` in every issue.
- Ground every capability in **live vg13 source** read through the ss13 MCP
  (`list_dir`/`search_files`/`find_proc`/`get_type`/`read_file`) — never from
  memory. A new `parity` issue must carry a `## vg13 Source` block (the
  `require_vg13_source.py` hook enforces it) and must pass
  `Tools/_vg/parity/validate_dossier.py` before filing.

## Process

### 0. Preflight

1. `snapshot_info` → record `vg13_sha`.
2. Snapshot the tracking set — every existing unit, to dedup against:
   ```
   gh issue list --repo vg14-developers/vgstation14 --label parity --state all \
     --json number,title,body --limit 500
   ```
3. Probe board-write auth (a no-op `gh api graphql` field read, then a scratch
   mutation if reading works). Set `MODE = board-write | issue-only`. Report the
   mode chosen and why.

### 1. Fan out the two agents (in parallel)

- **Agent A — Discover & file** (`model: opus`), brief below. Files ≤10 new units.
- **Agent B — Reconcile board** (`model: opus`), brief below. Updates tracked units.

They are independent (A adds new units, B touches existing ones), so run them
concurrently and join.

### 2. Check their work

- **For each unit A filed:** re-run `validate_dossier.py` on the body; confirm each
  `path.dm:line` citation actually resolves via the ss13 MCP; confirm the unit was
  **not** already in the preflight tracking set (no double-file); confirm the run
  total is ≤10. A bad entry is sent back to A to fix (≤2 retries); if still bad,
  close that issue and flag it in the report — never leave a malformed `parity`
  issue standing.
- **For B's diffs:** spot-check a sample of status changes against evidence (does
  vg14 actually have / lack the claimed capability?). Confirm no Fidelity field was
  written — only proposed — and that `needs-playtest` was applied to exactly the
  units now at `Present` + `In-round` without confirmed Fidelity.

### 3. Report

A single report with:

| Unit | Issue | Tier · Domain | Initial status | Citations |
| ---- | ----- | ------------- | -------------- | --------- |

for the new units (≤10), plus:

- **Reconciled** — `unit · field · old → new · evidence` for each status change B
  made (or planned, in `issue-only` mode).
- **Needs human judgment** — units newly labelled `needs-playtest` (built &
  in-round, awaiting the fidelity playtest), proposed Fidelity changes, ambiguous
  granularity calls, and discoveries **beyond the 10-cap** that were deferred.
- **Run mode** — `board-write` or `issue-only`; if the latter, the full
  board-change plan to apply by hand.

---

## Agent A brief — Discover & file (cap 10)

Find content systems present in vg13 with **no** existing `parity` issue, and file
up to **10**.

1. **Sweep.** Walk `code/modules/` + `code/game/` (or the `focus` filter) via the
   ss13 MCP. Apply the granularity rule from `docs/vg/parity-scheme.md`:
   folder-anchored · has an interaction loop · independently reachable ·
   atom-cluster-not-atom; split one level deeper only when a folder holds several
   loops (the `power/` engines), never per-atom.
2. **Dedup.** Drop any candidate already in the orchestrator's tracking snapshot
   (match on unit name / anchor path).
3. **Rank & cap.** Order the remainder by player-facing impact, how grounded the
   loop is, and how contained it is; take the top **≤10**. Report the rest as
   deferred — do not file them.
4. **Author.** For each picked unit, draft the body from
   `docs/vg/parity/templates/unit-dossier.md`: core loop, ≤~12 behavioural
   capabilities, and a `## vg13 Source` block with a real `path.dm:line` per
   capability (live MCP, never memory). Validate with `validate_dossier.py`; fix
   until it passes.
5. **File.**
   ```
   gh issue create --repo vg14-developers/vgstation14 --label parity \
     --title "<Unit name>" --body-file <draft>
   ```
   Then discard the draft file — the issue is canonical.
6. **Status.** Judge the unit's initial board fields (Kind=Unit; Tier; Domain; and
   a quick vg14 check for Presence / Reachability / Coverage — default Presence
   `Absent` if unported; Fidelity left unset/`—` for a human).
   - `MODE = board-write`: add the issue to the board and set those fields.
   - `MODE = issue-only`: return the intended field values for the board-change
     plan; do not attempt a board write.

Return `{unit, issue#, anchor, tier, domain, initial fields, citations}` per unit.
**Never exceed 10.**

## Agent B brief — Reconcile board (all tracked units)

Bring every tracked unit's *mechanical* status in line with current vg14.

1. For each existing `parity` unit issue in the tracking snapshot, determine the
   current vg14 state from the vg14 repo (C#/YAML), using the issue body's
   capabilities as the checklist:
   - **Presence** — Absent / Partial / Present (is the loop built? how much?).
   - **Reachability** — Unreachable / Admin-only / In-round (map/recipe spawn vs
     admin-only).
   - **Coverage** — named sub-loops done / total.
2. **Fidelity** — propose a change only as a *flag* with reasoning; never write it
   (it needs human/playtest confirmation).
3. **Mark the human-review gate.** For each unit now at `Presence = Present` AND
   `Reachability = In-round` with no human-confirmed Fidelity, apply the
   `needs-playtest` label (see *The human gate*). Ensure the label exists first,
   creating it if missing:
   ```
   gh label create needs-playtest --repo vg14-developers/vgstation14 \
     --color FBCA04 \
     --description "Built & in-round; awaiting human playtest to confirm vg13 fidelity (parity human-review gate)." \
     2>/dev/null || true
   ```
   Then add it **without disturbing existing labels** — the `gh issue edit` path is
   hook-blocked here, so use the REST labels endpoint:
   ```
   gh api --method POST \
     repos/vg14-developers/vgstation14/issues/<N>/labels -f 'labels[]=needs-playtest'
   ```
   Never *remove* the label (human-only, post-playtest) and never set Fidelity. In
   `MODE = issue-only`, list the units that *should* be labelled instead of writing.
4. Apply:
   - `MODE = board-write`: update Presence / Reachability / Coverage on the board.
   - `MODE = issue-only`: emit a diff `{unit, field, old → new, evidence}`.

Return the diff set, the Fidelity flags, and the `needs-playtest` labels added, for
the orchestrator's report.

## Relationship to the other roles

- Reads `docs/vg/parity-scheme.md` (the catalog model) and uses
  `docs/vg/parity/templates/` + `Tools/_vg/parity/validate_dossier.py` (the rails).
- The board and its auth are documented in `docs/vg/parity/README.md` and the
  scheme's automation note.
- Bound by `AGENTS.md` and `docs/vg/divergence-policy.md` like every agent: vg13
  content comes only from the ss13 MCP, and the run grounds every claim in cited
  source.
