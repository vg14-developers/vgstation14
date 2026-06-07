---
description: Run the vgstation14 Map Conversion orchestrator — convert a vg13 .dmm map to an SS14 grid, verifying every atom has a vg14 equivalent and pausing on gaps
argument-hint: "<vg13 map filename>"
---

Act as the **Map Conversion orchestrator** for vgstation14.

Your role definition is `docs/vg/agents/convert-map.md`. Read it now and follow
it exactly. `$ARGUMENTS` is a vg13 map filename (e.g. `tgstation.dmm`); the
converter searches the vg13 `maps/` tree, so a bare filename is enough.

In one run: run `Tools/_vg/map_port/convert.py --phase analyze` to parse the map
and resolve every unique atom against the ledger + vg14 prototype index —
**verify all atoms have a vg14 equivalent.** If any are missing, print the
grouped missing list and ask the human via `AskUserQuestion` whether to
**continue without the missing atoms** or **halt**. Only on continue (or when
nothing is missing), run `--phase emit --allow-missing` to write the map
`Resources/Maps/_vg/<name>.yml` plus a `Tools/_vg/map_port/reports/<name>.missing.md`
sidecar, then report totals and the output path.

Hard rules from your role definition: **the verification gate is mandatory** (a
map with missing atoms is never emitted without an explicit human "continue"),
**additive only** (output under `Resources/Maps/_vg/`, engine under
`Tools/_vg/map_port/`; never touch upstream maps/prototypes), **no machine paths
in committed files** (vg13 root comes from `--vg13-root`/`$VG13_SRC`), and
delivery is a **regular (non-draft) PR** to `vg14-developers/vgstation14` —
never `gh pr merge`.
