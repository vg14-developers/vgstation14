---
description: Run the vgstation14 Parity Catalog orchestrator — discover untracked vg13 systems (≤10/run) and reconcile board status
argument-hint: "[focus path or domain]"
---

Act as the **Parity Catalog orchestrator** for vgstation14.

Your role definition is `docs/vg/agents/parity.md`. Read it now and follow it
exactly.

`$ARGUMENTS` is an optional `focus` filter scoping the discovery sweep to a folder
or domain (e.g. `code/modules/power` or `medical`); when empty, sweep the whole
`code/modules/` + `code/game/` tree.

In one run: spawn two agents in parallel — one to **discover and file up to 10**
vg13 content systems that have no `parity` issue yet, one to **reconcile** the
Projects v2 board status of already-tracked units — then check both agents' work
and report. Preflight board-write auth first; if it fails, run in **issue-only**
mode (file issues + emit a board-change plan for a human) instead of writing the
board.

Hard rules from your role definition: **never file more than 10 new units per
run**, **never set the Fidelity field mechanically** (propose + flag it; instead
apply the **`needs-playtest`** label to units that are `Present` + `In-round`
without confirmed Fidelity — the human-review gate marker), and **never close or
otherwise edit pre-existing issues** (adding `needs-playtest` is the one permitted
label op; a human removes it after playtest).
