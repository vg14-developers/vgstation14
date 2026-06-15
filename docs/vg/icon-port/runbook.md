# vg13 → vg14 Icon Port — Process Runbook

Repeatable process for replacing vg14 (SS14/RSI) sprites with their vg13
(BYOND/DMI) counterparts. Validated end-to-end on 3 DMIs (coins, bloodpack,
breathalyzer) on 2026-06-02.

> **One-line summary:** fan out one agent per vg13 DMI to read the `.dm` atom
> definitions and map each `icon_state` to the real *thing* it depicts, locate
> that thing's RSI+state in vg14, then deterministically copy the pixels —
> writing only genuine visual differences.
>
> **Tracker:** [`tracker.tsv`](tracker.tsv) records per-DMI status (`unreviewed`
> → `in_progress` → `reviewed`, with ported/no-op/skipped counts) so future
> agents never re-review a done DMI. **Read it before working a DMI, write it
> after.** Maintained by `Tools/_vg/icon_port/tracker.py`; see [README.md](README.md).

---

## 1. Goal & scope

- **Goal:** for every vg14 RSI that has a real vg13 counterpart, replace the
  sprite with the vg13 art. Where no vg13 counterpart exists, **leave vg14
  alone**. Do not *add* vg13 states vg14 doesn't already have ("just replace the
  existing ones").
- **Direction of truth:** vg13 `.dm` is authoritative for *what an icon is*
  (which atom uses it). This mirrors the AGENTS.md parity rule "source
  precedence: vg13 `.dm` is the sole authority," and every mapping carries a
  citable `path.dm:line`.

## 2. Key facts (verified)

| Fact | Value |
|---|---|
| vg13 checkout | sibling dir `../vgstation13` (override with `VG13_PATH`), also via ss13 MCP |
| vg13 sha (snapshot) | `8f05182163946c4133aa829e5e4ea96c1abc3d37` (`snapshot_info`) |
| vg13 DMI count | **1,178** files, ~44,246 states, mostly 32×32 |
| vg14 RSI count | **3,020** dirs under `Resources/Textures`, ~24,381 states |
| **License** | vg13 **assets are CC-BY-SA-3.0** (only vg13 *code* is AGPL-3.0) → compatible with vg14 RSIs; needs **attribution only** |
| Format gap | DMI = one spritesheet PNG + `Description` text chunk metadata. RSI = a dir of one PNG per state + `meta.json`. |

### Why naive matching fails (do not do this)

String/name matching between the two repos is **noise**, not signal — measured
three ways, all dominated by false positives:

- Only 18.7% of vg14 states share a *name* with any vg13 state; most via generic
  words (`dead` is in 103 DMIs; `seed`, `science`, `genetics`, `ninja`, `melon`
  collide across unrelated objects).
- "Single DMI contains the whole RSI state-set" → 68 candidates, several plainly
  wrong (`captain_sabre ← turf/areas.dmi`, `Moth/parts ← zone_sel.dmi`).
- "RSI name ↔ vg13 state name" → 285 hits, e.g. `backpack/genetics ← an area
  icon`, `mask/ninja ← a ninja toy`, `hat/melon ← a plant`.

**Lesson:** concept mapping is real but only recoverable from *source context*,
not strings. That is the agent's job (Phase 1).

## 3. The pipeline

```
Phase 0  Index        (deterministic, once)   -> dmi/rsi state tables
Phase 1  Map          (AGENT fan-out)         -> {dmi: states[] -> thing -> vg14 rsi+state}
Phase 2  Transfer     (deterministic)         -> overwrite only real visual diffs
Phase 3  Finalize     (deterministic + human) -> attribution, sync-resolutions, verify, PR
```

### Phase 0 — Index (deterministic)

Parse every DMI's `Description` chunk (PIL: the text chunk containing
`# BEGIN DMI`) for ordered `state` names + per-state `dirs`/`frames`/`delay`,
and every RSI `meta.json` for states + size. Reference impl:
`_iconport_scratch/index.py`. Output: `index.json` (state tables) — feeds the
batch planner and the transfer step.

Then seed the tracker: `python Tools/_vg/icon_port/tracker.py seed` registers all
1,178 DMIs as `unreviewed` (idempotent — preserves any existing `reviewed` rows,
safe to re-run after a vg13 sync).

### Phase 1 — Map (AGENT fan-out, the core)

**One agent per DMI** (see batching note). The agent reads vg13 `.dm` source —
**it does NOT look at pixels**. For each `icon_state`:

1. Find the atom that binds it: `icon = '<dmi>'` + `icon_state = "<state>"`.
   Atoms inherit `icon` from a parent and override `icon_state` per subtype —
   resolve with ss13 MCP `search_files` / `get_type` / `find_var`. Record the
   atom type path, `name`/`desc`, and `path.dm:line`. Some states are
   overlays/`flick()` frames / dead legacy with **no referencing atom** — that
   is a valid finding (→ skip).
2. Name the **thing** (the concrete object: "gold coin", "cut blood pack").
3. Locate it in vg14: search `Resources/Prototypes/**/*.yml` for an entity whose
   `sprite:`+`state:` depict the thing, and `Resources/Textures/**/*.rsi/meta.json`
   for the matching state. Record the exact RSI dir + vg14 state name, or mark
   absent.

**Agent prompt template** (generalized from the validated test):

```
You map vg13 (BYOND/DM) icon states to the real "thing" each depicts, then
locate that thing in vg14 (SS14). Be precise and HONEST — a wrong match is worse
than a skip.

DMI: <dmi_path>  icon_states: <list>
vg13: ss13 MCP checkout (sha <sha>), also on disk at <vg13_path>.
vg14: cwd <vg14_path>.

Tools: ToolSearch `select:mcp__ss13__search_files,mcp__ss13__get_type,
mcp__ss13__find_var,mcp__ss13__read_file` for vg13; Grep/Glob/Read for vg14.
DO NOT render or look at sprites — use the DM atom definition for context.

Per icon_state: (1) find the vg13 atom (handle inherited `icon`), cite
path.dm:line, give name/desc; (2) identify the thing; (3) find the vg14 RSI
(relative to Resources/Textures/) + exact state name, or mark absent. States
with no atom (overlays, flick frames, dead legacy) -> exists_in_vg14:false.
Be conservative: if decompositions differ and there's no faithful 1:1 state,
mark absent and explain.

Return ONE ```json block: {"dmi":..., "states":[{"state","vg13_atom",
"dm_source","thing","exists_in_vg14","vg14_rsi","vg14_state","confidence",
"notes"}]} — every state exactly once; vg14_* null when absent.
```

**What the test proved this catches that strings can't:** rejected `candy.rsi`'s
`coin` as a *chocolate* coin (food); identified 4 `bloodpack.dmi` states as dead
legacy with no atom; declined to force vg13's 2-level fill onto vg14's 5-level
decomposition.

**Plan from the tracker (dedup):** pull the work-list from
`python Tools/_vg/icon_port/tracker.py todo <N>` — it returns only `unreviewed`
DMIs, so re-runs and parallel sessions never duplicate a done DMI. Never fan out
over the raw DMI list.

**Batching (required) — ≤ 50 agents per run.** Hard cap: **no more than 50
mapping agents per workflow run**, so the fan-out doesn't exhaust the 5-hour
usage window in a burst. (The Workflow's own ceiling is 1,000; 50 is the binding
limit here.) Within a run, pack DMIs per agent to keep quality high — aim
~120–150 states/agent — so 50 agents cover ~6k states ≈ 150–300 DMIs per run.
Use `pipeline()`/`parallel()` with the structured-output `schema`; consolidate
returns into `mapping.json`. Then run **successive waves** (≤50 agents each) over
the next `unreviewed` slice — the tracker dedups across waves, so all 1,178
finish in ~4–8 paced runs with zero rework. **Pre-filter optional:** DMIs whose every
state is generic/HUD/turf and whose thing obviously has no item form can be
dropped before fan-out, but when unsure, send the agent — false *skips* silently
lose icons.

**Record outcomes (dedup):** as each DMI's states are mapped + transferred, the
deterministic consolidation step writes its row back to the tracker —
`tracker.py set <dmi> reviewed <ported> <noop> <skipped> "<notes>"` — derived
from the agent's structured result and the transfer counts. Agents never
hand-edit the TSV (avoids races); the pipeline owns the writes.

### Phase 2 — Transfer (deterministic)

For each mapping with `exists_in_vg14: true`:

1. **Extract the vg13 cell(s).** DMI cells fill the sheet left-to-right,
   top-to-bottom in `Description` state order; each state consumes `dirs×frames`
   cells. First cell index of a state = `Σ(dirs_i × frames_i)` over preceding
   states. `cols = sheet_width / icon_w`; `(col,row) = (idx % cols, idx // cols)`.
   Crop `icon_w × icon_h`.
2. **Compare-before-write — skip no-ops.** Compute a **visible** diff: pixels
   where *either* alpha > 0 and RGBA differ (treat both-fully-transparent as
   equal). If visible-diff == 0, **do not write** (the sprite is already vg13
   art; only transparent-pixel RGB differs, which is a huge byte-diff but zero
   visual change). This is why the 5 coins in the test were no-ops.
3. **Write** the cell to `<vg14_rsi>/<vg14_state>.png` only when visibly
   different. For 1×1 single-frame states (the overwhelming majority of item
   icons) this is a plain cell copy; sizes must match the target RSI's
   `size` (skip + log if not — RSI size is per-file).

**Multi-direction / animated states** (dirs > 1 or frames > 1). Two of the three
sub-cases are now **validated** (barricade 4-dir + cloning 4-frame, 2026-06-02):

- **Direction order is identical** in DMI and RSI: `S,N,E,W,SE,SW,NE,NW`
  (RobustToolbox `RsiDirection` enum values 0–7 — `Robust.Shared/Graphics/RSI/
  RsiDirection.cs`). No reordering.
- **Per-state PNG layout is read row-major, wrapping at the PNG's *own* width**
  (`srcWidth = image.Width / size.x`; `RsiLoading.cs::GenerateAtlas`). A state's
  cell count = Σ of its `delays`-list lengths; cells map **direction-major**
  (all of dir0's frames, then dir1's…). Consequence: **identical frames can be
  stored in different layouts** (cloning pods are 64×64 in vg14 but 128×32 from
  `convert_dmi`). So **compare frame-by-frame in canonical order — never on raw
  PNG bytes** (a whole-PNG diff false-positives on layout alone).
- **Extraction is just sequential DMI cells** for the validated cases: a state's
  `dirs×frames` cells, read in sheet order, already equal the canonical RSI
  sequence. Verified **byte-equal to `convert_dmi`** on all 4 barricade
  directions — two independent methods agreeing. (`convert_dmi` remains a good
  cross-check / fallback; it stamps license + delays too.)
- **Writing:** lay the canonical frames into the **target's existing grid**
  (`cols = target.w/32`) so only changed cells move — the barricade port touched
  only the West cell (207px), leaving S/N/E and the 64×64 dims untouched.
- **Direction-count is a mapping check, not just a transfer detail:** a 4-dir
  source mapped onto a 1-dir target (the agent's original `barricade→barricade`)
  is a real error — `transfer.py` now reports a frame-count **mismatch** rather
  than mis-writing. The 4-dir vg13 `barricade` belongs to vg14's 4-dir
  `barricade_directional`.

**Still deferred (unvalidated):** (a) `dirs > 1` **AND** `frames > 1` together —
the DMI cell interleaving (frame-major vs direction-major) isn't pinned down; (b)
**animated real-changes** — the DMI `delay` → RSI `delays` (seconds) unit
conversion is unresolved (`convert_dmi` passes the value through unchanged, e.g.
`delay=2 → 2.0`, but vg14's existing animated metas suggest `÷10`; no animated
state was a real change in the demo, so none was written). `transfer.py` defers
both with explicit messages. Tracked for resolution (see Open items).

Reference impl: `Tools/_vg/icon_port/transfer.py` (durable; 1×1 + multi-dir
paths, compare-before-write). Scratch validation scripts: `_iconport_scratch/`
(`compare_multidir.py`, `xcheck_barricade.py`).

### Phase 3 — Finalize

- **Attribution (CC-BY-SA requires it).** For each touched RSI, append vg13
  provenance to `meta.json` `copyright` **surgically** (text edit, not a JSON
  round-trip — `coins.rsi` uses 2-space indent, `medical.rsi` uses tabs; a
  reformat explodes the diff). Example added:
  `". Bloodpack icon taken from vgstation13 at https://github.com/vgstation-coders/vgstation13/blob/<sha>/icons/obj/bloodpack.dmi"`.
- **License upgrade.** vg13 art is **CC-BY-SA-3.0**, so any RSI that receives a
  vg13 sprite must be **at least** CC-BY-SA-3.0. If the target RSI's existing
  `"license"` is *more permissive* (e.g. `CC0-1.0`, or MIT), **upgrade it to
  `CC-BY-SA-3.0`** — a CC0 declaration on a file now containing CC-BY-SA art is
  incorrect. If it already starts with `CC-BY-SA` (3.0/4.0), leave it.
  `transfer.py::update_attribution` does this automatically (only for RSIs it
  ports *that run* — see the re-run caveat in Lesson 11). Matches the repo
  convention (`barricades.rsi`, all vg13-derived RSIs are CC-BY-SA-3.0).
- **Divergence policy.** Touched RSIs are mostly **upstream** files (not `_vg/`).
  Per AGENTS.md: add each overwritten upstream path to
  `Tools/_vg/sync-resolutions.txt` so fork art wins on upstream sync; label the
  PR `tier:upstream-edit`; branch from `master` (never PR from `master`).
- **Verify:** `git status` count == intended change count; spot-check a contact
  sheet of old-vs-new; `dotnet build` (RSI meta must parse). Report the full
  list of changed icons + every skip with its reason (no silent drops).

## 4. Lessons learned (so this is trivial next time)

1. **Map from source, never from names.** String matching is a false-positive
   factory; the `.dm` atom def is the ground truth. (§2)
2. **Agents don't need pixels.** `icon` + `icon_state` in the atom def is enough
   to name the thing *and* yields the required `path.dm:line` citation for free.
3. **Compare-before-write.** A DMI cell vs the existing RSI PNG differ in ~90% of
   *bytes* purely from transparent-pixel RGB under `alpha=0`. Diff only the
   **visible** pixels, or you'll churn thousands of files with zero visual change.
4. **`git checkout` to revert, not PIL re-save.** Re-saving a loaded image
   re-encodes the PNG (new bytes, identical pixels) and still shows as modified.
   To undo a no-op write, restore exact bytes with `git checkout -- <path>`.
5. **Some vg14 sprites are already vg13-derived** (e.g. `coins.rsi` is attributed
   to vgstation13) → those come out as no-ops automatically. Others are
   tg/cev-eris art (e.g. `medical.rsi/bloodpack`) → real swaps. The no-op filter
   sorts them without special-casing. It even surfaced a *pre-existing*
   inconsistency (vg14's cut bag was vg13 art while the uncut bag was tg art).
6. **Surgical meta.json edits.** Files use mixed tabs/spaces; only touch the
   `copyright` value.
7. **Pace the fan-out — ≤50 agents per run.** Cap at 50 mapping agents per
   workflow run to protect the 5-hour usage window; pack ~120–150 states/agent
   and run successive waves (the tracker makes them resumable). Workflow's own
   ceiling is 1,000, but 50 is the binding limit here.
8. **Conservative agents win.** Telling the agent "a wrong match is worse than a
   skip" produced the correct dead-legacy and different-decomposition skips.
9. **Beware runtime color-tint BASE sprites.** Some vg13 sprites are deliberately
   untinted and get a `color = "#..."` multiplied on at runtime per subtype
   (e.g. `curtain.dmi` `closed`/`open_1`: base is white, variants apply medical
   teal `#B8F5E3`, black `#222`, shower blue…). vg14 often bakes the color into
   the sprite (and may add translucency, as the SS14 curtain redesign does).
   Porting the raw vg13 base over a baked-color vg14 sprite is a **visual
   regression** — flat/untinted result. Treat these as **skips** (or a future
   tint-aware path), not ports. Tell: the vg13 atom's parent has no `color` but
   subtypes set one. This is the failure mode behind a "MED-confidence" curtain
   match — which leads to:
10. **Pixel-preview MED-confidence matches before writing.** High-confidence 1×1
    matches can auto-apply; anything the agent marks `confidence: med` (or a
    same-thing-but-redesigned case) gets a quick old-vs-new contact sheet first
    (`_iconport_scratch/preview3b.py` pattern: vg13-cell ∥ vg14-state on a
    checkerboard). The curtain regression above was caught exactly this way.
11. **A re-run reclassifies ported → no-op.** `transfer.py` is idempotent: once a
    sprite is written, a second run sees it as visually identical and logs `noop`
    (and won't re-touch the RSI, so `update_attribution` won't re-fire). So:
    drive the tracker + license fix from the **first** run's `transfer_results.json`,
    and if you must re-run (e.g. after a code fix), set tracker counts from
    net-vs-`git HEAD`, not the clobbered results file. Fix already-written metas
    directly.
12. **Guardrails are now in `transfer.py` (issue #380, promoted wave 3).** Two
    automatic regression filters, plus an ordering rule:
    - **Symmetric opaque-pixel ratio** (`--ratio-lo`/`--ratio-hi`, default
      `[0.55, 1.80]`): a faithful 1:1 swap keeps roughly the same "ink"; a ratio
      far from 1 in EITHER direction flags an overlay/decomposition mismatch
      (sparse vg13 overlay → baked vg14 sprite, OR full vg13 box → vg14 per-count
      overlay). Out-of-band ports are reclassified `mismatch` (surfaced, never
      written). Catches both directions the one-sided wave-2 check missed.
    - **NonCommercial target skip**: a vg13 (CC-BY-SA) sprite is never painted
      into a `CC-BY-NC*` RSI (ShareAlike-incompatible) and `update_attribution`
      never relicenses one — fixes the wave-2 bug that wrongly relaxed 3 NC RSIs.
    - **Guards run BEFORE any write** (pixels OR delays), so a guard-rejected state
      is left completely untouched. (Earlier the delay sync ran first and mutated a
      ratio-rejected state's `delays` even though its pixels were skipped.)
    - **`--no-delay-only`**: confine animated-timing syncs to states that ALSO
      change pixels — never silently retime a pixel-identical sprite (that is the
      deferred animated-timing sub-case, for its own focused pass). Use it on a
      pixel-reskin wave.
    These are locked by `test_transfer.py` (`TestGuardrails`). Pixel review is still
    the safety net for same-ratio-but-wrong cases (different object, color-tint
    base, redesign).

## 5. Repeat-it checklist (TL;DR)

```
0. Confirm ss13 MCP: snapshot_info -> note the sha. (tracker.py is durable in
   Tools/_vg/icon_port/; index/transfer tooling in _iconport_scratch/.)
1. python index.py                                # index.json (dmi/rsi state tables)
   python Tools/_vg/icon_port/tracker.py seed      # register all DMIs as unreviewed
2. python Tools/_vg/icon_port/tracker.py todo N    # work-list = UNREVIEWED only
                                                   # <=50 agents/run, ~120-150 states each; run waves
3. Workflow: 1 mapping agent per DMI/batch (prompt template §Phase 1, schema
   output) -> consolidate to mapping.json.
4. (multi-dir/animated) transfer.py handles dirs-XOR-frames + frame-aware no-ops;
   dirs>1 AND frames>1, and animated real-changes, are still auto-DEFERRED.
   For convert_dmi cross-checks, approve CC-BY-SA-3.0 once via preview_asset_licenses.
5. python Tools/_vg/icon_port/transfer.py mapping.json   # extract + frame-aware compare + skip no-ops
6. tracker.py set <dmi> reviewed <ported> <noop> <skipped> "..."  # per DMI, from the
   transfer result ; then tracker.py summary
7. Append vg13 attribution to each touched RSI meta.json (surgical).
8. Add touched upstream paths to Tools/_vg/sync-resolutions.txt.
9. git status (== intended count), contact-sheet spot check, dotnet build.
10. Branch off master, PR labelled tier:upstream-edit, list changes + skips.
```

## 6. Open items / risks before the full run

- [x] **Multi-dir static + frame-aware no-op transfer — VALIDATED** (barricade
      4-dir port + cloning 4-frame no-ops, 2026-06-02; see Phase 2).
- [ ] **Two transfer sub-cases still deferred** (tracked in issue #228):
      (a) `dirs > 1` AND `frames > 1` cell interleaving; (b) animated
      real-change DMI-`delay` → RSI-`delays` unit conversion (passthrough vs ÷10).
      `transfer.py` auto-defers both; resolve before any wave that hits them.
- [ ] **Batch planner** — pull `unreviewed` from the tracker
      (`tracker.py todo`), pack ~120–150 states/agent, **cap 50 agents/run**,
      iterate in waves.
- [ ] **Promote `index.py`** from `_iconport_scratch/` into `Tools/_vg/icon_port/`
      (`tracker.py` + `transfer.py` already promoted there).
- [ ] **Size-mismatch policy** — what to do when a vg13 state isn't 32×32 or the
      target RSI size differs (current: skip + log).
- [ ] **Scale of upstream edits** — potentially hundreds of upstream RSIs; expect
      a large `sync-resolutions.txt` and a big `tier:upstream-edit` PR (consider
      splitting by folder).

## 7. Current state (2026-06-02)

Pipeline validated on the 3-DMI test, a 10-DMI paced run, **and the multi-dir /
animated mechanic** (Phase 2). Tracker seeded with all 1,178 DMIs; **13 reviewed,
0 in_progress**; **3 sprites ported** (the framework PR's demo):
- `Objects/Specific/Medical/medical.rsi/bloodpack.png` (tg→vg13) + meta — 1×1.
- `Objects/Tools/scissors.rsi/icon.png` (barber scissors; replaced red-cross
  trauma-shear art) + meta (license CC0-1.0 → **CC-BY-SA-3.0**) — 1×1.
- `Structures/barricades.rsi/barricade_directional.png` (West cell only, 207px;
  vg13 4-dir `barricade` → corrected target) — **multi-dir**.

Validation outcomes: the 4 cloning pods are frame-by-frame **no-ops** (vg14's
tg-port already matches vg13, despite differing PNG layouts — proving the
frame-aware comparison); the barricade is a real 4-dir port (S/N/E identical,
West updated); 2 curtain states **judgment-skipped** (color-tint base, Lesson 9).
Direct DMI extraction was confirmed **byte-equal to `convert_dmi`** on all 4
barricade directions. Remaining before the full run: the two deferred sub-cases
(Open items) and the batch planner. Full run **not yet launched**.
