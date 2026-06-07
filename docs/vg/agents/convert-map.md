# Map Conversion orchestrator

## Purpose

Convert a vg13 (BYOND/SS13) `.dmm` map into an SS14 grid map for vgstation14 —
but only after **verifying that every atom in the source map has a vg14
equivalent**. The verification is the point: missing atoms are surfaced to the
human, who decides whether to continue without them or halt. Nothing is silently
dropped.

The detailed design is `docs/vg/map-port/design.md`; the engine is
`Tools/_vg/map_port/`.

## Inputs

`$ARGUMENTS` is a vg13 map **filename**, e.g. `tgstation.dmm` or
`salvage_shuttle.dmm` (the converter searches the vg13 `maps/` tree, so a bare
filename is enough; a relative subpath also works).

## Where it runs / prerequisites

- The vg13 source checkout must be reachable. The converter finds it via
  `--vg13-root`, then `$VG13_SRC`, then a sibling `../vgstation13`. Pass
  `--vg13-root` explicitly if those don't apply. **Never commit a machine path.**
- The `ss13` MCP gives live vg13 type definitions, used for the optional
  semantic-matching tier.
- Python 3 (standard library only; PyYAML optional, used only to sanity-check
  output).

## Process

Run from the repo root.

1. **Analyze.** Run the analyze phase:

   ```
   python Tools/_vg/map_port/convert.py "$ARGUMENTS" --phase analyze
   ```

   This parses the `.dmm`, builds/uses the cached vg14 prototype index, resolves
   every unique atom through the ledger + deterministic heuristics, and writes
   `Tools/_vg/map_port/reports/<name>.report.json` and a reviewable
   `<name>.missing.md` dump, plus a printed summary: `resolved`, `missing`, and
   `areas/skipped`. Read the report. (Reports live outside `Resources/Maps/`
   because that tree is map-schema-validated in CI.)

2. **(Optional) semantic escalation.** For maps where the missing list is small
   enough to be worth it, fan out sub-agents over the `missing` atoms (batched,
   `model: opus`). Each agent reads the vg13 type via the `ss13` MCP
   (`get_type`, `path_lookup`) and finds the closest vg14 prototype (entity or
   tile), or declares no match. Append every **confirmed** mapping to
   `Tools/_vg/map_port/mapping.tsv` with `source` = `semantic`, then re-run
   analyze so those atoms move from missing → resolved. Be conservative — a
   wrong mapping is worse than a reported gap. For a full station, skip this and
   take the gate straight to the human.

3. **Verification gate (the centerpiece).** If `missing` > 0, present the missing
   atoms grouped by kind (turf/obj/mob), then ask the human via
   **`AskUserQuestion`** — a single decision:

   - **Continue without the N missing atoms** — those atoms are omitted from the
     output (and logged); everything mapped is emitted.
   - **Halt** — stop. Write nothing but the analysis report.

   Do not decide this yourself. If `missing` == 0, skip the gate.

4. **Emit** (only on Continue, or when nothing was missing):

   ```
   python Tools/_vg/map_port/convert.py "$ARGUMENTS" --phase emit --allow-missing
   ```

   (`--allow-missing` is required only when the human approved continuing with
   gaps.) This writes the map `Resources/Maps/_vg/<name>.yml`, a
   `Tools/_vg/map_port/reports/<name>.missing.md` sidecar listing every omitted
   atom, and grows `mapping.tsv` with this run's resolved mappings.

5. **Sanity-check** the output: it must be valid YAML with `meta` (format 7,
   category Grid), `tilemap`, `grids`, and `entities`. The package tests
   (`python Tools/_vg/map_port/tests/test_map_port.py`) must still pass.

6. **Report** to the user: dimensions, atom totals (unique / resolved / missing /
   areas), the output path, the missing sidecar, and ledger growth.

## Scope gate

If the user has not already said what to do about gaps, the **only** scope
decision you make is to ask (step 3). Never bundle a side quest (e.g. "I'll also
port these 12 missing items as new prototypes") into this run without the user
explicitly choosing it — file or surface it instead.

## Hard rules

- **The verification gate is mandatory.** A map with missing atoms is never
  emitted without an explicit human "continue".
- **Additive only.** Output goes under `Resources/Maps/_vg/`; engine code stays
  in `Tools/_vg/map_port/`. Don't edit upstream maps or prototypes.
- **No machine paths in committed files** — vg13 root comes from a flag/env var.
- **Best-effort fidelity, honest reporting.** Only `dir`→`rot` is carried;
  var overrides, stacked draw order, and `/area` translation are out of scope
  and reported, not faked.
- **Delivery is a regular (non-draft) PR** to `vg14-developers/vgstation14`;
  every `gh` call carries `--repo vg14-developers/vgstation14`. Never
  `gh pr merge`.
