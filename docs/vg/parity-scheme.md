# System-Catalog Parity Scheme — Design

**Date:** 2026-06-03
**Status:** Approved — catalog tracked in GitHub Issues + a Projects v2 board (no committed catalog files)
**Supersedes:** the removed per-atom parity ledger and an earlier role-centric proposal (both rejected — see Motivation)

## Problem

vgstation14 (C#/SS14) is being built to reach behavioural parity with vgstation13
(BYOND/DM). We need a way to enumerate "what is in vg13" and track how far vg14 has
reproduced it — at a granularity that is **complete** but is neither of the two things
we already tried and rejected:

- **The per-atom ledger** — one row per vg13 object/atom. Removed: too fine, too much
  churn, drowned signal in noise.
- **A role-centric index** — group every job/antag/special role by gameplay archetype and
  track parity per role. Rejected at design time by adversarial review. The decisive
  evidence: **every playable-role definition in vg13 is ~2,350 LOC — 0.3% of the
  ~753k-LOC codebase.** The systems those roles *operate* are the other 99.7%. Chemistry
  alone (`code/modules/reagents/`, ~43.7k LOC) is ~19× the size of every job definition
  combined, and 41+ random events fire from a global scheduler owned by no player at all.
  A role index structurally cannot house ungated, anyone-can-use content — spacepods,
  paintings, telescience, holodeck, away missions, disposals, fishing, gambling, vending,
  vehicles — nor world-actors (events, anomalies, weather) nor cross-cutting mechanics
  (luck, persistence, gravity).

We want a scheme that is **behavioural** (organised by what a player does, not by which
file an atom lives in), **intuitive**, and **self-updating** as a durable backlog the
`/implement` orchestrator can pull from.

## Solution overview

Track **content systems**, not roles. The organising insight: **vg13's own authors already
chunked the game into the units a player would name** — broadly one folder per system under
`code/modules/` and `code/game/`. That folder boundary is the intuitive, non-ledger
granularity we want.

Roles are not discarded — they are demoted to a **secondary lens** (a "Role View") layered
over the system catalog. The system catalog is the source of truth and drives build order;
Role Views re-introduce the integrated "what is it like to play X" check that a flat system
list structurally cannot express.

## The tracking unit: a content system

> A **parity unit** is a *content system*: a named cluster of atoms + datums + procs that
> together implement **one self-contained interaction loop** a player would recognise as
> "a thing you do" or "a thing in the game" — bundling its inputs (tools/machines), its
> rules (the datums/procs that govern it), and its outputs (effects/products) into one
> tracked entry.

"Chemistry", "Surgery", "Spacepod fabrication & flight", "Telescience", "Blood Cult ritual",
"Plant mutation", "Ore processing", "Custom paintings", "Gambling" are units. A single
wrench, a single reagent, a single seed is **not** a unit — it is *content of* a unit.

The unit definition **never references jobs**. That ownership-agnosticism is what lets one
flat catalog hold role-owned, multi-role, and orphan/world content uniformly.

### Granularity rule (the operational test)

A candidate is **one unit** iff it passes all four:

1. **Folder-anchored.** It maps to a top-level folder under `code/modules/` or `code/game/`,
   **or** a coherent sub-tree that ships its own `*-readme.dm`, fabricator, or console —
   vg13's own "this is a system" markers (e.g. `Chemistry-Readme.dm`, `rd-readme.dm`,
   xenoarch `readme.dm`).
2. **Has an interaction loop.** A player can name a verb-phrase for it ("mutate a plant",
   "build a spacepod", "summon Nar-Sie"). A pure data table with no loop of its own folds
   into its consumer.
3. **Independently reachable.** It is engaged with as a distinct activity gated by its own
   equipment/access, not merely a parameter of another unit.
4. **Atom-cluster, not atom.** A single item/recipe/mob is too fine; roll it up into the
   loop it belongs to.

**Split-one-level refinement.** When a single folder contains *multiple distinct loops* — vg13
signals this with sub-folders or a fabricator-per-thing — split into sub-units one level down,
**never deeper**:

- `code/modules/power/` → **Singularity** (`singularity/`), **Supermatter**
  (`code/modules/supermatter/`), **Solars** (`solar.dm`), **Antimatter/AME** (`antimatter/`),
  **Portable gens** (`port_gen.dm`), **APC/SMES distribution** (`apc.dm`/`smes.dm`). No player
  conflates these.
- `code/modules/research/` → **R&D protolathe/fabrication** vs **Xenoarchaeology**
  (`xenoarchaeology/`, own readme) vs **Mechanic/circuits** (`mechanic/`).
- `code/modules/surgery/` → stays **one unit**. Its ~14 files are all the same loop (operation
  steps, same tools, same table); per-organ entries would be an atom-ledger.

**Calibration guards:**
- *Over-split risk* — Chemistry: do **not** split per-reagent or per-recipe. One unit = the
  synthesis loop. (Reagent grenades / chem dartgun are arguably their own combat loops —
  promote to sub-units only if separately tracked, else fold in.)
- *Under-split risk* — Power: "power" as one unit hides five unrelated engines; the
  sub-folder/fabricator signal forces the split.

## Status model: three axes, not a checkbox

Each unit carries a **triple status**, mapping directly onto rules already in `AGENTS.md`:

| Axis | Values | Catches |
|---|---|---|
| **Presence** | `Absent` / `Partial (coverage)` / `Present` | not built vs partly built |
| **Reachability** | `Unreachable` / `Admin-only` / `In-round` | "ported but no map/recipe spawn" — the *reachability-over-admin-spawn* rule |
| **Fidelity** | `Faithful` / `Divergent` / `Reimagined` | "built but doesn't behave/feel like vg13" — where re-implementation review attention goes |

**A unit is "at parity" only when `Present (full coverage)` AND `In-round` AND `Faithful`.**
The three axes are three different work queues — build, map/wire, and re-tune — and must
not be collapsed.

### Coverage = named sub-loops, not an atom count

`Partial` carries a **coverage fraction over the unit's named sub-loops/capabilities**, not
over its atoms. This is the line that keeps the scheme behavioural rather than a ledger:

- Surgery coverage = operations reachable (e.g. "6/14 operations"), **not** 200 organ atoms.
- Chemistry coverage = "dispenser ✓ · ChemMaster ✓ · centrifuge ✗ · grenades ✗ · reaction
  set partial", **not** 400 reagents enumerated.

A unit dossier lists the handful of capabilities that define the loop; each is one checklist
line. Atom-level breadth (e.g. "251 toys") is tracked as a single *content-completeness count*
line inside its unit, never as 251 rows.

## Role Views: the secondary lens

A **Role View** is a thin overlay — not a second ledger — that *references* the units a role
draws on, plus its objective and loadout:

- Sourced from `code/datums/gamemode/role/*.dm` (+ `factions/`, `objectives/`).
- Example — **Cultist** = references {Blood Cult ritual, Spell system (cult subset),
  Soulstone, Constructs} + objective {`summon_narsie`} + the conversion loop.
- Each referenced unit keeps its single status entry; the Role View **rolls up** those
  statuses and adds the one check the unit catalog cannot: **integration / felt-identity** —
  "can you play a faithful Cultist round end-to-end?"
- A role is "at parity" when every referenced unit is at parity **and** its objective +
  loadout + conversion loop are reachable and faithful.

This gives two queryable axes over one dataset: *"what % of system X is ported"* (drives
build order, avoids duplicate work on shared systems) and *"can you play a faithful Wizard
round"* (drives playtesting and felt-identity gaps).

The behavioural **archetype taxonomy** from the earlier proposal survives here, demoted to
its proper job: the **tagging vocabulary for Role Views** and the basis for a periodic
*archetype-hole scan* (Appendix A).

## End product: GitHub Issues + a Projects v2 board (no catalog files)

The catalog is **not** committed to the repo. An earlier pilot stored one dossier *file*
per unit under `docs/vg/parity/`; that was abandoned because a living status catalog
committed as files is the wrong medium — every status change is a commit, a shared index
is a merge-conflict magnet, and the churn buries signal. Git is for things written once;
status that flips as work lands belongs in an issue tracker built for concurrent mutation.

So the catalog splits along the immutable/mutable line:

- **Each unit is one durable GitHub issue.** The issue *body* is the dossier — the
  **immutable vg13 evidence** (core loop, capabilities, `path.dm:line` citations), written
  once and essentially never edited. Citations are pulled live from the ss13 MCP
  (`find_proc`/`find_var`/`get_type`/`snapshot_info`) at authoring time. Unit issues are
  labelled `parity`, so the `## vg13 Source` block required by `require_vg13_source.py` is
  mandatory and satisfied by these citations. `/implement` pulls a *unit* issue —
  "Spacepods" or "Surgery" is a far better-sized work-item than a whole role.
- **All mutable status lives in Projects v2 board fields, never in the body or a file.**
  Flipping `Presence: Absent → Partial` is a field change on the board — it touches no file
  and no issue body, so it can never conflict. The fields:

  | Field | Type | Values |
  |---|---|---|
  | **Kind** | single-select | Unit · Role View |
  | **Tier** | single-select | 1 (core) · 2 (secondary) · 3 (long tail) |
  | **Domain** | single-select | engineering · medical · science · service · cargo · security · command · antagonist · world-orphan · cross-cutting |
  | **Presence** | single-select | Absent · Partial · Present |
  | **Reachability** | single-select | Unreachable · Admin-only · In-round |
  | **Fidelity** | single-select | Faithful · Divergent · Reimagined |
  | **Coverage** | number | 0–100 (named sub-loops done / total) |

  (The Unit/Role-View discriminator is the board field **Kind**, not "Type" — GitHub
  reserves `Type` as a built-in Projects v2 field name, so it can't be created.)

  "**At parity**" is the saved board view `Presence = Present AND Reachability = In-round
  AND Fidelity = Faithful`. The three status axes are three work queues (build · map/wire ·
  re-tune); **Tier** drives order; **Domain** groups the board by department. Tiering still
  satisfies "everything, tiered": Tier 1 = core systems (Chemistry, Surgery, Atmospherics,
  R&D, the engines, headline antag-units); Tier 2 = secondary (telescience, forensics, ERT,
  silicon); Tier 3 = long-tail oddities (`luck/`, joke vendors), a one-line stub until
  picked up.
- **Role Views are `Kind = Role View` issues** that link their unit issues via a task list;
  their rolled-up status is read from the referenced unit issues plus the integration check,
  not stored.
- **The repo keeps only the immutable rails:** this scheme, the issue-body templates
  (`docs/vg/parity/templates/`), and the pre-flight validator
  (`Tools/_vg/parity/validate_dossier.py`). These change rarely and never conflict.

> **Automation note.** Board writes work from a contributor token — verified: it reads and
> mutates Projects v2 over GraphQL — and the repo's upstream-guard hook permits `gh project
> --owner vg14-developers`. So agents both file `parity` issues *and* write the board; see
> `docs/vg/parity/board-setup.md` for the field schema. (`/parity` still preflights
> board-write and falls back to issue-only + a board-change plan if a contributor's token
> lacks Projects access.)

### Unit issue body (the dossier — evidence only)

The body carries only the immutable vg13 evidence; classification and status are board
fields (table above). Canonical skeleton: `docs/vg/parity/templates/unit-dossier.md`,
machine-checked by the pre-flight validator.

```
# <Unit name>            e.g. "Spacepod fabrication & flight"

**Anchor path(s):** code/modules/<x>/...        (folder/sub-tree the unit maps to)

## Core loop
1–3 sentences: the verb-phrase a player would use.

## Capabilities
- <capability 1>        (one checklist line per named sub-loop, ≤ ~12)
- <capability 2>

## Dependencies
other units this needs to function (dependency closure)

## vg13 Source
- vg13_sha: <from snapshot_info>
- <path.dm:line> per cited capability
```

### Role View issue body

`Kind` and `Archetype` are board fields; rolled-up status is read from the referenced unit
issues. Canonical skeleton: `docs/vg/parity/templates/role-view.md`.

```
# <Role name> — Role View

## References units
- [unit issue links]            (task list — drives the roll-up)

## Objective(s)
- code/datums/gamemode/objectives/<x>.dm:line  — win condition

## Loadout / uplink
access + kit summary

## Integration check
can a normal round of this role be played faithfully end-to-end?
```

## Complementary methods

- **Wiki as naming aid & cross-check, not enumeration source.** The ss13.moe wiki largely
  mirrors the folder structure in player-facing language — good for a unit's *label* and a
  completeness sanity-check. It is **not** the granularity rule: its page sizes are wildly
  inconsistent, it lags/omits unglamorous code, mixes guides/lore with features, and
  documents /tg/-lineage content vg13 forked away from. **Code folder tree is the source of
  truth; wiki is a secondary index.**
- **Dependency-closure tracking.** A unit can't reach parity until its dependency units do
  (Chemistry ⊃ reagents+machines; Blood Cult ⊃ spells+soulstone+constructs+objective).
  Each dossier links its closure; this reconnects to content-parity without a flat ledger.
- **Archetype-hole scan.** Periodic top-down pass over Role Views asking "which archetypes
  are empty/thin in vg14?" — catches whole missing categories (e.g. vg14 has nothing in
  *Conversion factions* beyond Rev; almost nothing in *Growth monsters* beyond Dragon).
- **Objective-framework parity.** The antag objective system (steal/assassinate/escape/
  convert/survive) is shared infrastructure; track it as its own unit, separate from
  individual antags.
- **Human playtest probes.** For units/roles present in both, the final "does it *feel* like
  vg13?" gate stays human (per the project's no-in-game-automation rule). Fidelity downgrades
  to `Divergent` are flagged from playtests. A unit that is `Present` + `In-round` but whose
  Fidelity is not yet human-confirmed carries the **`needs-playtest`** label — the queryable
  marker that build + map-wire are done and only the human playtest remains. The `/parity`
  reconcile agent adds it; a human removes it after playtesting (when they set Fidelity).

## Honest weaknesses & mitigations

A pure system decomposition loses things a role view would have foregrounded:

1. **Felt round-arc identity** of "being a Traitor/Cultist" — an experience composed of many
   units, not a folder. → *Mitigation:* Role View integration check.
2. **Cross-cutting meta-loops** like the traitor uplink (curating a budget of items from a
   dozen folders) — owned by no folder. → *Mitigation:* model the uplink/objective framework
   as its own unit; Role View references it.
3. **Emergent/social systems** (paranoia, command authority, validhunting culture) — no folder,
   no atoms. → *Accepted loss:* surfaced only via playtest probes, never auto-tracked.
4. **Mechanic-vs-objective decoupling** (a system 100% present but the objective that motivates
   it unported). → *Mitigation:* Reachability axis + objective-framework unit.
5. **Cross-unit balance/tuning** (Atmos × Fire × Surgery × Cryo jointly producing the medical
   feel). → *Accepted loss at unit level;* caught by playtest.

## Pilot

Before scaling, seed the catalog with a spread that exercises every path, prove the dossier +
triple-status format, then review:

| Unit | Why it's in the pilot | Anchor |
|---|---|---|
| **Spacepods** | pure-orphan, role-less content (the gap that killed the role scheme) | `code/modules/spacepods/` |
| **Chemistry** | big shared multi-role system; tests coverage-as-capabilities | `code/modules/reagents/` |
| **Blood Cult** | role-owned but folder-scattered; tests split + a **Cultist Role View** | `code/datums/gamemode/factions/bloodcult/` (`_README_.dm`) + `code/game/objects/items/soulstone.dm`; role datum + `summon_narsie` objective tracked via the Cultist Role View |

**Pilot success criteria:**
- Each unit's capability checklist stays ≤ ~12 lines (proves behavioural, not ledger).
- Each capability resolves to a real `path.dm:line` via MCP (proves grounded, passes
  `require_vg13_source`).
- The triple status is unambiguous for all three (proves the axes are decidable).
- The Cultist Role View rolls up its units and adds a meaningful integration check the unit
  view didn't already cover (proves the secondary lens earns its place).

The pilot held — 44/44 citations fidelity-checked against vg13 source, the triple status was
decidable for all three units, and the Cultist Role View added a real integration check the
unit view didn't cover. Its dossiers are filed as `parity` issues (Spacepods = #263), not
committed files. Scale Tier 1 first (core systems + headline antag-units), then Tier 2,
stubbing Tier 3.

## Open questions / future work

- **Resolved:** the catalog's canonical home is GitHub Issues + the Projects v2 board, not
  committed files (the file-based pilot was dropped for merge-conflict churn — see *End
  product*). Tier/Domain/status are board fields rather than labels, so the only label
  needed is `parity` (+ optionally one marking Role-View issues).
- Whether the objective framework is one unit or one-per-objective-type.
- How `/implement` should order a unit's capability checkboxes into work-item batches.
- Tooling to manage the catalog at scale — a sweep that proposes units folder-by-folder and a
  per-unit authoring/validate/file helper; the README runbook documents the current manual
  flow until those exist.
- Scaling: generate the initial catalog by a one-pass agent sweep over `code/modules/` +
  `code/game/` (folder → candidate unit) with the granularity rule applied, then human triage.

## Appendix A — Behavioural archetype taxonomy (Role View vocabulary)

Retained from the earlier proposal as the tag vocabulary for Role Views and the basis of the
archetype-hole scan. Three families, ~13 archetypes, grouped by core gameplay loop:

**Crew:** Producers · Operators · Responders · Command · Social/flavor
**Antagonists:** Covert agents · Conversion factions · Assault teams · Infection/transform ·
Growth monsters · Gimmick/reality-benders
**Special:** Silicon · Outside authority · Free spawns

(Full role→archetype mapping lives in the Role View issues, not here.)
