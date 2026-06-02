# vg13 → vg14 Icon Port

Replacing vg14 (SS14/RSI) sprites with their vg13 (BYOND/DMI) counterparts.

- **[runbook.md](runbook.md)** — the full, validated process + lessons learned.
- **[tracker.tsv](tracker.tsv)** — the living per-DMI status ledger (below).
- **`Tools/_vg/icon_port/tracker.py`** — seeds / updates / summarizes the tracker.

## Status

<!--SUMMARY-->
- **DMIs:** 1178 total | **reviewed 104** (8.8%) | in_progress 18 | unreviewed 1056
- **Progress:** `[#-------------------]`
- **States in reviewed DMIs:** ported 330 | no-op 247 | skipped 4100
<!--/SUMMARY-->

## The tracker (`tracker.tsv`)

One row per vg13 DMI so **future agents never re-review a DMI that's already
done**. Tab-separated; columns:

| Column | Meaning |
|---|---|
| `dmi` | vg13 path, e.g. `icons/obj/coins.dmi` |
| `status` | `unreviewed` → `in_progress` → `reviewed` |
| `states` | total icon_states in the DMI |
| `ported` | states whose pixels were transferred to vg14 (a real visual change) |
| `noop` | states whose vg14 counterpart already matched the vg13 art (no write) |
| `skipped` | states with no faithful vg14 counterpart (no item, dead/overlay state, different decomposition) |
| `reviewed_sha` | vg13 sha at review time |
| `notes` | terse summary |

For a `reviewed` row, `ported + noop + skipped == states`.

## How agents use it (the dedup protocol)

**Always read before working, write after.** This is wired into the runbook's
Phase 0/1/2.

1. **Plan from `unreviewed` only.** The batch planner (and any manual run) picks
   work via `python Tools/_vg/icon_port/tracker.py todo <N>` — it lists only DMIs
   still `unreviewed`. Never fan out over the whole DMI list blind.
2. **Claim:** set the DMI `in_progress` before a long batch if you want to signal
   ownership (optional for short runs).
3. **Record the outcome** once a DMI's states are mapped + transferred:
   ```
   python Tools/_vg/icon_port/tracker.py set icons/obj/coins.dmi reviewed 0 5 11 "5 already vg13 (no-op); 11 no vg14 home"
   ```
   The deterministic consolidation/transfer step does this automatically from
   each mapping agent's structured result — agents do not hand-edit the TSV
   (avoids races on a shared file).
4. **Refresh the summary:** `python Tools/_vg/icon_port/tracker.py summary`
   (updates the block above).

## Maintenance

- **Seed / top up:** `python Tools/_vg/icon_port/tracker.py seed` walks the vg13
  checkout (`VG13_PATH` env, default `C:\Users\tsear\Desktop\Coding\vgstation13`),
  adds any new DMI as `unreviewed`, and **preserves** existing reviewed rows.
  Safe to re-run after a vg13 sync.
- The TSV is sorted by `dmi` and one-row-per-line, so concurrent edits and
  reviews produce clean, conflict-light diffs.
