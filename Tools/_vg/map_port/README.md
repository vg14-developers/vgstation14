# map_port — vg13 `.dmm` → SS14 grid map converter

Engine behind the `/convert-map` skill (`docs/vg/agents/convert-map.md`).
Converts a BYOND/SS13 `.dmm` map into an SS14 grid `.yml`, with a mandatory
**atom-equivalence verification** step: every unique atom in the source map must
resolve to a vg14 prototype, or it is reported as *missing* and the human
decides whether to continue without it or halt.

## Layout

| File | Role |
|------|------|
| `dmm.py` | Parse `.dmm` (key dictionary + grid) into atoms and a tile grid. Handles TGM and standard layouts, quote/brace-aware override parsing. |
| `prototypes.py` | Index all vg14 entity ids and tile ids from `Resources/Prototypes/**`. Cached to `.prototype_index.json`. |
| `resolve.py` | Resolve atom type paths to vg14 ids via the ledger, then deterministic name heuristics. |
| `emit.py` | Render the SS14 grid YAML: `tilemap`, base64 tile chunks (format 7, 7 bytes/tile), and one entity per mapped atom. |
| `convert.py` | CLI orchestrator with `--phase analyze` / `--phase emit`. |
| `mapping.tsv` | Persistent, human-auditable atom→vg14 ledger. Grows across runs. |
| `reports/` | `<name>.report.json` + reviewable `<name>.missing.md` per run. Kept here (not under `Resources/Maps/`, which is map-schema-validated in CI). |
| `tests/test_map_port.py` | Self-contained test suite (`python tests/test_map_port.py`). |

## Usage

```bash
# 1. Analyze: verify atoms, list anything missing. Writes a report; emits nothing.
python Tools/_vg/map_port/convert.py tgstation.dmm --phase analyze

# 2. Emit: write Resources/Maps/_vg/<name>.yml. --allow-missing required if gaps remain.
python Tools/_vg/map_port/convert.py tgstation.dmm --phase emit --allow-missing
```

Only valid map `.yml` files may live under `Resources/Maps/`; reports and the
reviewable missing-atom dumps go to `Tools/_vg/map_port/reports/` so the map
schema CI validator (which globs `.*Resources/Maps/.*`) doesn't try to parse
them as maps.

The vg13 source root is found via `--vg13-root`, then `$VG13_SRC`, then a sibling
`../vgstation13`. No machine paths are baked in.

## The ledger (`mapping.tsv`)

Tab-separated, one row per vg13 type path:

```
vg13_type_path	kind	vg14_kind	vg14_id	confidence	source	notes
```

- `kind`: `turf` / `obj` / `mob` / `area`
- `vg14_kind`: `tile` (floor/space turf), `wall` (wall-like turf → entity),
  `entity` (obj/mob), `skip` (areas — no SS14 atom model), `missing`
- `source`: `ledger` / `heuristic` / `semantic` / `human`

The ledger is authoritative: a confirmed row resolves instantly and overrides the
heuristic. To correct or add a mapping, edit the row (set `source` = `human`).

## Scope / fidelity

Best-effort geometry + entities. Carried: turf grid → tiles, walls/objs/mobs →
entities, BYOND `dir` → SS14 `rot`. Not carried (reported, not faked): var
overrides beyond facing, stacked draw order, `/area` translation, non-primary
z-levels.

## Format notes

- SS14 tile chunks are 16×16, **version 7, 7 bytes per tile**, y-outer/x-inner:
  `int32 yamlTileId` (LE) + `byte flags` + `byte variant` + `byte rotationMirroring`.
  Tile id 0 is always `Space`. (Source: RobustToolbox `MapChunkSerializer`.)
- `.dmm` grid blocks are north-first: the first text row of a block is its
  highest y. BYOND is 1-indexed; output is shifted so the SW corner is at origin.
