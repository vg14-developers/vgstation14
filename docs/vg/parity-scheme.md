# System-Catalog Parity Scheme — Design

**Date:** 2026-06-03
**Status:** Approved design, pending pilot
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

## End product: tiered per-unit tracking issues

- **One durable GitHub issue per system unit.** Body = the dossier (schema below); coverage
  capabilities become task-list checkboxes. `/implement` pulls a *unit* issue — "Spacepods"
  or "Surgery" is a far better-sized work-item than a whole role.
- **Role Views are thin roll-up issues** that link their unit issues; they don't duplicate
  status.
- **Tiering** (satisfies "everything, tiered"):
  - **Tier 1 — Core systems** (Chemistry, Surgery, Atmospherics, R&D, the engines, headline
    antag-units): full dossier, full coverage checklist.
  - **Tier 2 — Secondary systems** (telescience, forensics, fishing economy, ERT, silicon):
    lighter dossier.
  - **Tier 3 — Oddities / long tail** (`luck/`, `runescape/`, `bomberman/`, joke vendors):
    one-line stub, promoted to a full dossier only when picked up.
- **Citations.** Each dossier carries vg13 source at `path.dm:line`, pulled live from the
  ss13 MCP (`find_proc`/`find_var`/`get_type`/`snapshot_info`) at authoring time. Unit
  issues are labelled `parity`, so the `## vg13 Source` block required by
  `require_vg13_source.py` is mandatory and satisfied by these citations.

### Unit dossier schema

```
# <Unit name>            e.g. "Spacepod fabrication & flight"
Tier:                    1 | 2 | 3
Domain tag(s):           engineering | medical | science | service | cargo | security |
                         command | antagonist | world/orphan | cross-cutting
Anchor path(s):          code/modules/<x>/...           (folder/sub-tree the unit maps to)
Touched-by roles:        0..n role tags (metadata only — never the index)

Core loop:               1–3 sentences: the verb-phrase a player would use.
Capabilities (coverage): - <capability 1>   (one checklist line per named sub-loop)
                         - <capability 2>
                         ...
Dependencies:            other units this needs to function (dependency closure)

Status:
  Presence:     Absent | Partial (k/n capabilities) | Present
  Reachability: Unreachable | Admin-only | In-round
  Fidelity:     Faithful | Divergent | Reimagined

## vg13 Source
- vg13_sha: <from snapshot_info>
- types/procs/vars: <path.dm:line> per cited capability
```

### Role View schema

```
# <Role name> — Role View
Archetype:               <from Appendix A>
References units:        [unit issue links]
Objective(s):            code/datums/gamemode/objectives/<x>.dm  (path.dm:line)
Loadout / uplink:        access + kit summary
Integration check:       can a normal round of this role be played faithfully end-to-end?
Rolled-up status:        derived from referenced units + integration check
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
  to `Divergent` are flagged from playtests.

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
| **Blood Cult** | role-owned but folder-scattered; tests split + a **Cultist Role View** | `code/game/gamemodes/bloodcult/`, `code/datums/gamemode/factions/bloodcult/`, `code/datums/gamemode/role/cultist.dm`, `code/datums/gamemode/objectives/summon_narsie.dm` |

**Pilot success criteria:**
- Each unit's capability checklist stays ≤ ~12 lines (proves behavioural, not ledger).
- Each capability resolves to a real `path.dm:line` via MCP (proves grounded, passes
  `require_vg13_source`).
- The triple status is unambiguous for all three (proves the axes are decidable).
- The Cultist Role View rolls up its units and adds a meaningful integration check the unit
  view didn't already cover (proves the secondary lens earns its place).

If the pilot holds, scale Tier 1 first (core systems + headline antag-units), then Tier 2,
stubbing Tier 3.

## Open questions / future work

- Exact label taxonomy for unit issues (`parity` + tier + domain) and whether Role Views need
  a distinct label.
- Whether the objective framework is one unit or one-per-objective-type.
- How `/implement` should order a unit's capability checkboxes into work-item batches.
- Whether to generate the initial catalog by a one-pass agent sweep over `code/modules/` +
  `code/game/` (folder → candidate unit) with the granularity rule applied, then human triage.

## Appendix A — Behavioural archetype taxonomy (Role View vocabulary)

Retained from the earlier proposal as the tag vocabulary for Role Views and the basis of the
archetype-hole scan. Three families, ~13 archetypes, grouped by core gameplay loop:

**Crew:** Producers · Operators · Responders · Command · Social/flavor
**Antagonists:** Covert agents · Conversion factions · Assault teams · Infection/transform ·
Growth monsters · Gimmick/reality-benders
**Special:** Silicon · Outside authority · Free spawns

(Full role→archetype mapping lives in the Role View issues, not here.)
