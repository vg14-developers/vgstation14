# vg13 → vg14 Map Conversion Skill — Design

**Date:** 2026-06-07
**Status:** Approved (design); implementation pending
**Skill name:** `/convert-map`

## Problem

vgstation14 (an SS14 fork) is porting content from vgstation13 (BYOND/SS13).
Maps are a large surface: an SS13 `.dmm` map references hundreds of **atoms**
(typed object instances) that may or may not yet have an equivalent in vg14.
We want a repeatable tool that ingests a vg13 `.dmm` map by filename and emits
an SS14 map — but only after **verifying that every atom in the source map has a
vg14 equivalent**, surfacing any gaps to a human before producing partial output.

The atom-equivalence verification is the centerpiece. The conversion output is
best-effort (geometry + entities), and missing atoms are reported, not silently
dropped.

## Definitions

- **Atom** — an instance of a BYOND type under `/turf`, `/obj`, `/mob`, or
  `/area`, referenced in a `.dmm` by full type path (e.g.
  `/obj/structure/table/reinforced`) with optional initial var overrides
  (`{dir = 4}`).
- **Unique atom set** — the set of distinct type paths in a map's key
  dictionary. The verification operates over this set (not per-cell), so it
  scales to a full station.
- **Equivalent** — a vg13 atom *has an equivalent* when its type path resolves
  to an existing vg14 prototype id (an **entity** id for objs/mobs/walls, or a
  **tile** id for floor/space turfs) at or above a confidence threshold.
- **Missing atom** — a unique atom that does not resolve to any vg14 prototype.

## Source & target formats

### vg13 `.dmm` (input)
- **Key dictionary:** `"aa" = (/turf/space)` … each key maps to an ordered list
  of atom type paths; the last is normally an `/area`. Var overrides appear
  inline: `/obj/structure/table{dir = 1}`.
- **Grid body:** `(1,1,1) = {" ... "}` blocks; the quoted body is rows of
  concatenated keys. BYOND grid origin `(1,1)` is bottom-left; file rows run
  top-to-bottom (decreasing y).

### SS14 map (output)
- YAML with `meta` (format, category), `tilemap` (int → tile id), and
  `entities` grouped by `proto:`.
- A grid entity carries `MapGrid.chunks`, each a 16×16 chunk whose `tiles:`
  field is **base64 of a packed per-tile struct** (Tile id + flags + variant;
  exact byte layout to be read from RobustToolbox during implementation — this
  is the highest-risk detail for producing a *loadable* file).
- Converted SS13 maps are emitted as `category: Grid` (a single grid entity),
  matching how shuttle/station-template maps are stored
  (`Resources/Maps/Dungeon/Templates/3x5.yml`).
- Valid tile ids come from `Resources/Prototypes/Tiles/**`; valid entity ids
  from `Resources/Prototypes/Entities/**` (`- type: tile` / `- type: entity`
  with `id:`).

## Architecture

Mirrors this repo's two-tier skill pattern (thin command → role def → scripts):

1. **`.claude/commands/convert-map.md`** — thin entrypoint. Frontmatter
   `description` + `argument-hint: "<map filename>"`. Body: "Act as the Map
   Conversion orchestrator… read `docs/vg/agents/convert-map.md` and follow it
   exactly. `$ARGUMENTS` is the vg13 map filename."
2. **`docs/vg/agents/convert-map.md`** — full role definition: the pipeline,
   the verification gate, the approve/halt protocol, hard rules.
3. **`Tools/_vg/map_port/`** — deterministic Python helpers (no LLM):
   - `parse_dmm.py` — `.dmm` → JSON (key dictionary, grid cells, unique atom
     set tagged turf/obj/mob/area with overrides).
   - `index_prototypes.py` — scan `Resources/Prototypes/**` → cached JSON index
     of all entity ids and tile ids (with sprite/name hints for matching).
   - `resolve_atoms.py` — apply ledger + deterministic name heuristics; emit
     resolved / unresolved buckets. (Semantic matching of the remainder is done
     by the orchestrator via fan-out agents, then fed back in.)
   - `emit_map.py` — resolved mapping + parsed dmm → SS14 `.yml` (meta,
     tilemap, base64 chunks with BYOND→SS14 coordinate transform, one entity per
     mapped atom with BYOND `dir`→`rot`).
   - `mapping.tsv` — **persistent atom→vg14 ledger**, grows across runs (same
     philosophy as `Tools/_vg/icon_port/tracker.tsv`). Columns:
     `vg13_type_path`, `kind` (turf/obj/mob/area), `vg14_kind`
     (tile/entity/wall/skip), `vg14_id`, `confidence`, `source`
     (ledger/heuristic/semantic/human), `notes`.

## Pipeline (orchestrator process)

1. **Resolve input** — map `$ARGUMENTS` (a filename like `tgstation.dmm`) to a
   path under the vg13 checkout `maps/` tree; validate it exists. Error & halt
   if not found.
2. **Parse** — `parse_dmm.py` → `atoms.json` (unique atom set + grid).
3. **Index** — `index_prototypes.py` (cached) → vg14 id index.
4. **Resolve atoms** through tiers:
   - (a) **Ledger** lookup (`mapping.tsv`) — instant, accumulates.
   - (b) **Deterministic heuristic** — normalized leaf-name match to a vg14 id
     (`/obj/structure/table` → `Table`). Turfs split: floor/space/plating →
     **tile id**; wall/window turfs → **wall entity**.
   - (c) **Semantic agent matching** — for the remainder, fan out agents that
     read the vg13 type def via the `ss13` MCP and pick the closest vg14
     prototype (or declare no match). Batched to bound cost.
   - (d) Anything still unresolved → **missing**.
   - `/area` atoms are reported in a separate "structurally different / handled
     by design" bucket (SS14 has no `/area` atom model), so they don't drown the
     real content gaps.
5. **Verification gate (centerpiece)** — if the missing set is non-empty, print
   a grouped report (kind · type path · why unmatched · nearest near-miss), then
   **`AskUserQuestion`: "Continue without the N missing atoms" / "Halt"**.
   - **Halt** → write the missing-atom report to disk and stop. No map emitted.
   - **Continue** → proceed, placing only mapped atoms; missing atoms are
     omitted and logged in a sidecar `<name>.missing.md` + a header comment in
     the output map.
6. **Emit** — `emit_map.py` → `Resources/Maps/_vg/<name>.yml` (additive `_vg`
   zone per the repo golden rule). Coordinate transform handles BYOND row order
   → SS14 chunk order; `dir`→`rot` for facing.
7. **Persist** — write newly resolved atoms back into `mapping.tsv`.
8. **Report** — totals (atoms / mapped / missing), output path, ledger growth.

## Error handling

- Missing/unreadable input `.dmm` → error, halt.
- Garbled `.dmm` (no key dictionary or no grid block) → error with the offending
  line, halt.
- Missing vg14 prototype index → build it (don't fail).
- Output map already exists → write to a `.new` sibling and report, rather than
  clobber.
- Unmappable kinds (areas, exotic turfs) → logged, non-fatal.
- The verification gate is the only interactive pause; everything else runs
  unattended.

## Testing

Before the real run:
- `parse_dmm.py` against a known small map (`salvage_shuttle.dmm`): assert the
  extracted unique atom set matches a hand-checked expectation.
- Base64 chunk encoding round-trips (encode → decode → identical tile grid),
  validated against a real SS14 chunk struct.
- A synthetic atom with no possible match is correctly flagged **missing** and
  triggers the gate.
- `emit_map.py` output parses as valid YAML with the required top-level keys.

Then the real run on `tgstation.dmm` exercises the full pipeline and the
approve/halt pause (a full station will surface a large missing-atom list).

## Delivery

A regular (non-draft) PR to `vg14-developers/vgstation14` containing the skill,
role def, scripts, the ledger, and the sample output/report produced by the run.

## Out of scope (this iteration)

- Translating var overrides into vg14 component values (only `dir`→`rot` is
  carried).
- Stacked draw-order layering fidelity.
- Faithful `/area` translation.
- Multi-z-level maps beyond emitting each z as a grid (initial focus: the
  primary z-level).
These remain tracked against the open parity effort, not silently dropped.
