#!/usr/bin/env python
"""Deterministic vg13->vg14 icon transfer from a mapping file.

Input: a mapping JSON (list of {dmi, states:[{state, exists_in_vg14, vg14_rsi,
vg14_state, ...}]}) as produced by the Phase-1 mapping agents.

For each state with a vg14 counterpart: extract the vg13 DMI cell and overwrite
the target RSI state PNG — but ONLY when visibly different (compare-before-write;
transparent-pixel RGB differences are ignored). Multi-dir AND animated states
(dirs>1 AND frames>1) are handled by transposing the DMI's frame-major cell
sequence into RobustToolbox's direction-major RSI order before compare/write
(see dmi_cells_to_rsi_order / the cell-order note on it). Animated real-changes
also rewrite the target meta.json `delays` from the vg13 DMI `delay` (BYOND
deciseconds -> RSI seconds, /10; see dmi_delays_to_rsi). Updates touched RSIs'
meta.json copyright with vg13 provenance (idempotent). Emits results.json + a
per-DMI summary.

Usage:
  python Tools/_vg/icon_port/transfer.py <mapping.json> [--dry] [--sha SHA]
"""
import os, re, sys, json
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
VG13 = os.environ.get("VG13_PATH", os.path.join(REPO, os.pardir, "vgstation13"))
VG14T = os.path.join(REPO, "Resources", "Textures")


def dmi_load(path):
    img = Image.open(path).convert("RGBA")
    raw = Image.open(path)
    txt = dict(getattr(raw, "text", {}) or {})
    for k, v in (raw.info or {}).items():
        if isinstance(v, str): txt.setdefault(k, v)
    desc = next((v for v in txt.values() if isinstance(v, str) and "# BEGIN DMI" in v), "")
    w = h = 32
    m = re.search(r"\bwidth\s*=\s*(\d+)", desc);  w = int(m.group(1)) if m else 32
    m = re.search(r"\bheight\s*=\s*(\d+)", desc); h = int(m.group(1)) if m else 32
    states, cur = [], None
    for line in desc.splitlines():
        sm = re.match(r'\s*state\s*=\s*"((?:[^"\\]|\\.)*)"', line)
        if sm:
            cur = {"name": sm.group(1), "dirs": 1, "frames": 1, "delay": ""}; states.append(cur); continue
        if cur is not None:
            dm = re.match(r"\s*dirs\s*=\s*(\d+)", line); fm = re.match(r"\s*frames\s*=\s*(\d+)", line)
            dl = re.match(r"\s*delay\s*=\s*(.+)", line)
            if dm: cur["dirs"] = int(dm.group(1))
            elif fm: cur["frames"] = int(fm.group(1))
            elif dl: cur["delay"] = dl.group(1).strip()
    return img, w, h, states


def dmi_delay_to_rsi(d):
    """Convert one BYOND DMI per-frame delay to an RSI delay (seconds).

    BYOND animation `delay` is in *ticks* and one tick is 1/10 s (a decisecond),
    so the RSI delays-list (which RobustToolbox reads in seconds) is delay / 10.
    Confirmed first-hand against the canonical `convert_dmi` renderer: converting
    icons/effects/effects.dmi[mustard] (DMI delay [2,2,2,2]) yields a meta.json
    with delays [[2.0,2.0,2.0,2.0],...] — the raw tick count copied verbatim as
    seconds, i.e. a 10x-too-slow animation. That passthrough is the bug this /10
    corrects; BYOND's documented tick = 1/10 s is the conversion factor."""
    return float(d) / 10.0


def dmi_delays_to_rsi(delay):
    """Convert a state's whole DMI `delay` (a list, or the raw comma-string from
    the Description chunk, or empty) into an RSI per-frame delays list in seconds.
    Empty/None -> []. See dmi_delay_to_rsi for the /10 deciseconds->seconds rule."""
    if not delay:
        return []
    if isinstance(delay, str):
        parts = [p.strip() for p in delay.split(",") if p.strip() != ""]
    else:
        parts = list(delay)
    return [dmi_delay_to_rsi(p) for p in parts]


def cell_offset(states, name):
    off = 0
    for s in states:
        if s["name"] == name: return off, s
        off += s["dirs"] * s["frames"]
    return None, None


def extract(img, cell, w, h):
    """Crop one DMI sheet cell by linear index (row-major, wrapping at the DMI
    sheet width). A state's cells occupy `off .. off+dirs*frames-1` in the DMI's
    own storage order, which is FRAME-MAJOR (all directions of frame 0, then all
    directions of frame 1, ...): DMI linear index k = frame*dirs + dir. That is
    NOT the canonical RobustToolbox RSI order when a state has both dirs>1 AND
    frames>1 — see dmi_cells_to_rsi_order, which transposes it."""
    cols = img.width // w
    return img.crop(((cell % cols) * w, (cell // cols) * h, (cell % cols) * w + w, (cell // cols) * h + h))


def dmi_cells_to_rsi_order(cells, dirs, frames):
    """Transpose a state's DMI cell sequence into canonical RobustToolbox RSI
    order.

    Cell-order facts, verified byte-equal against the canonical `convert_dmi`
    renderer (vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37) on three
    independent states — icons/effects/effects.dmi[mustard] (4 dir x 4 frame),
    icons/effects/blood.dmi[hitsplatter1] (4 dir x 11 frame, all cells distinct),
    and icons/effects/effects.dmi[extinguish] (8 dir x 4 frame):

      * BYOND DMI sheet order is FRAME-MAJOR: linear cell k = frame*dirs + dir
        (every direction of frame 0, then every direction of frame 1, ...).
      * RobustToolbox RSI order is DIRECTION-MAJOR: frame index j = dir*frames +
        frame (every frame of dir 0, then every frame of dir 1, ...). convert_dmi
        writes the per-state PNG `frames` wide x `dirs` tall, and RsiLoading reads
        it row-major, so row = direction, column = frame.

    These coincide only when dirs == 1 or frames == 1 (the dirs-XOR-frames cases
    already shipped); for dirs>1 AND frames>1 they differ by a transpose, which is
    why a naive sequential copy mis-ordered the cells. `cells` is the frame-major
    list from extract(); the return is the direction-major list to compare against
    / write into the target RSI."""
    out = [None] * (dirs * frames)
    for frame in range(frames):
        for d in range(dirs):
            out[d * frames + frame] = cells[frame * dirs + d]
    return out


def slice_frames(png, w, h):
    """Slice an RSI state PNG into its frames in canonical (row-major) order.
    The RobustToolbox loader reads frames wrapping at the PNG's OWN width
    (srcWidth = width / size.x; see RsiLoading.cs GenerateAtlas), so we do the
    same — this is layout-agnostic: a 4-frame state stored 128x32 or 64x64 both
    yield the same linear [f0,f1,f2,f3] sequence."""
    im = png.convert("RGBA")
    cols = im.width // w
    n = cols * (im.height // h)
    return [im.crop(((i % cols) * w, (i // cols) * h, (i % cols) * w + w, (i // cols) * h + h)) for i in range(n)]


def reshape_into(frames, cols, rows, w, h):
    """Lay a canonical frame sequence into a cols x rows grid (row-major) — used
    to write into the target RSI's EXISTING grid so only changed cells move."""
    out = Image.new("RGBA", (cols * w, rows * h), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        out.paste(fr, ((i % cols) * w, (i // cols) * h))
    return out


def visible_diff(a, b):
    a = a.convert("RGBA"); b = b.convert("RGBA")
    if a.size != b.size: return -1
    n = 0
    for x, y in zip(a.getdata(), b.getdata()):
        if x[3] == 0 and y[3] == 0: continue
        if x != y: n += 1
    return n


def opaque_count(im):
    """Number of non-transparent (alpha > 0) pixels in an image — the "ink" of a
    sprite. Used by the symmetric opaque-ratio guard to detect overlay/
    decomposition mismatches (issue #380)."""
    return sum(1 for px in im.convert("RGBA").getdata() if px[3] > 0)


def rsi_license(rsi_rel):
    """The `license` string of a target RSI's meta.json ("" if unreadable). Used to
    refuse porting vg13 (CC-BY-SA) art into a NonCommercial (CC-BY-NC*) RSI, whose
    ShareAlike-incompatible terms a vg13 sprite would silently violate (issue #380)."""
    meta = os.path.join(VG14T, rsi_rel.replace("/", os.sep), "meta.json")
    if not os.path.exists(meta):
        return ""
    try:
        m = re.search(r'"license"\s*:\s*"((?:[^"\\]|\\.)*)"', open(meta, encoding="utf-8").read())
        return m.group(1) if m else ""
    except Exception:
        return ""


def is_noncommercial(lic):
    """True when a license string is NonCommercial (CC-BY-NC / CC-BY-NC-SA / ...).
    vg13 art is CC-BY-SA-3.0, which is ShareAlike-INCOMPATIBLE with NC — a wave-2
    bug wrongly "upgraded" three NC RSIs to CC-BY-SA. We never port into / relicense
    these (issue #380)."""
    u = (lic or "").upper()
    return "-NC" in u or "NONCOMMERCIAL" in u


def norm_rsi(p):
    p = p.replace("\\", "/")
    for pre in ("Resources/Textures/", "Resources\\Textures\\"):
        if p.startswith(pre): p = p[len(pre):]
    return p


def update_attribution(rsi_rel, sha, dry):
    """Idempotently credit vg13 in copyright AND ensure the RSI license is at
    least CC-BY-SA-3.0 (vg13 assets are CC-BY-SA-3.0; a more-permissive license
    like CC0-1.0 must be upgraded once the RSI contains vg13 art)."""
    meta = os.path.join(VG14T, rsi_rel.replace("/", os.sep), "meta.json")
    if not os.path.exists(meta): return False
    t = open(meta, encoding="utf-8").read()
    changed = False
    # 1) copyright credit (skip if already present)
    if "vgstation13" not in t:
        note = (" Some icons taken from vgstation13 at "
                f"https://github.com/vgstation-coders/vgstation13/tree/{sha}/icons.")
        m = re.search(r'("copyright"\s*:\s*")((?:[^"\\]|\\.)*)(")', t)
        if m:
            t = t[:m.end(2)] + note + t[m.end(2):]; changed = True
    # 2) license: vg13 art is CC-BY-SA-3.0 -> upgrade a genuinely MORE-permissive
    #    target (CC0, CC-BY, MIT, ...) to CC-BY-SA-3.0. Leave CC-BY-SA* as-is, and
    #    NEVER touch a NonCommercial (CC-BY-NC*) license: NC is ShareAlike-
    #    INCOMPATIBLE, not more permissive, so relabelling it CC-BY-SA would be
    #    false (the wave-2 bug). NC targets are refused upstream in main() anyway.
    lm = re.search(r'("license"\s*:\s*")((?:[^"\\]|\\.)*)(")', t)
    if lm and not lm.group(2).startswith("CC-BY-SA") and not is_noncommercial(lm.group(2)):
        t = t[:lm.start(2)] + "CC-BY-SA-3.0" + t[lm.end(2):]; changed = True
    if changed and not dry:
        open(meta, "w", encoding="utf-8", newline="").write(t)
    return changed


def update_state_delays(rsi_rel, dstate, dirs, per_frame_secs, dry):
    """Set one RSI state's per-direction `delays` (seconds) from the vg13 source,
    via a JSON round-trip on just that state's object (the frame *pixels* are
    written separately by the PNG path; this only fixes the timing metadata).

    RSI stores delays as a list-of-lists: one per-frame list *per direction*. A
    BYOND state has a single per-frame `delay` shared across all its directions,
    so we replicate the converted list `dirs` times. No-op (returns False) when
    the source has no delay (a static or default-timed state) or the value is
    already what we'd write."""
    if not per_frame_secs:
        return False
    meta = os.path.join(VG14T, rsi_rel.replace("/", os.sep), "meta.json")
    if not os.path.exists(meta):
        return False
    data = json.load(open(meta, encoding="utf-8"))
    want = [list(per_frame_secs) for _ in range(max(dirs, 1))]
    changed = False
    for s in data.get("states", []):
        if s.get("name") != dstate:
            continue
        if s.get("delays") != want:
            s["delays"] = want
            changed = True
        break
    if changed and not dry:
        # 2-space indent matches convert_dmi output and the bulk of vg14 metas;
        # this is a whole-state-table rewrite (delays are nested lists that a
        # surgical regex can't safely touch), accepted only for states we port.
        with open(meta, "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=2)
            f.write("\n")
    return changed


def main():
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(1)
    mapping = json.load(open(sys.argv[1], encoding="utf-8"))
    dry = "--dry" in sys.argv
    sha = (sys.argv[sys.argv.index("--sha") + 1] if "--sha" in sys.argv else "HEAD")
    # Symmetric opaque-pixel ratio guard (issue #380): a faithful 1:1 sprite swap
    # keeps roughly the same "ink"; a ratio far from 1 in EITHER direction signals
    # an overlay/decomposition mismatch (sparse vg13 overlay -> baked vg14 sprite,
    # or a full vg13 box -> a vg14 per-count overlay). Defaults bracket the wave-1/2
    # real ports; out-of-band ports are reclassified `mismatch` (surfaced, not written).
    ratio_lo = float(sys.argv[sys.argv.index("--ratio-lo") + 1]) if "--ratio-lo" in sys.argv else 0.55
    ratio_hi = float(sys.argv[sys.argv.index("--ratio-hi") + 1]) if "--ratio-hi" in sys.argv else 1.80
    # --no-delay-only: confine animated-timing syncs to states that ALSO change
    # pixels; never retime a pixel-identical sprite (the deferred sub-case).
    no_delay_only = "--no-delay-only" in sys.argv

    results, touched = [], {}
    for entry in mapping:
        dmi = entry["dmi"]
        counts = {"ported": 0, "noop": 0, "skipped": 0, "deferred": 0, "mismatch": 0}
        detail = []
        img = w = h = states = None
        for st in entry.get("states", []):
            name = st["state"]
            if not st.get("exists_in_vg14") or not st.get("vg14_rsi") or not st.get("vg14_state"):
                counts["skipped"] += 1; detail.append((name, "skip", "no vg14 counterpart")); continue
            if img is None:
                img, w, h, states = dmi_load(os.path.join(VG13, dmi.replace("/", os.sep)))
            off, sinfo = cell_offset(states, name)
            if off is None:
                counts["skipped"] += 1; detail.append((name, "skip", "state not in dmi")); continue
            dirs, frames = sinfo["dirs"], sinfo["frames"]
            ncells = dirs * frames
            rsi = norm_rsi(st["vg14_rsi"]); dstate = st["vg14_state"]
            tpng = os.path.join(VG14T, rsi.replace("/", os.sep), dstate + ".png")
            if not os.path.exists(tpng):
                counts["mismatch"] += 1; detail.append((name, "skip", f"target png missing: {rsi}/{dstate}")); continue

            # Canonical vg13 frame sequence. extract() returns cells in the DMI's
            # frame-major storage order; dmi_cells_to_rsi_order transposes them
            # into RobustToolbox's direction-major RSI order. For dirs==1 OR
            # frames==1 (the dirs-XOR-frames cases) the transpose is identity, so
            # already-ported static/single-dir states are unaffected; for dirs>1
            # AND frames>1 it is the de-interleaving that the defer guard waited
            # on, now validated byte-equal to convert_dmi (see
            # dmi_cells_to_rsi_order / test_transfer.py).
            dmi_cells = [extract(img, off + i, w, h) for i in range(ncells)]
            new_frames = dmi_cells_to_rsi_order(dmi_cells, dirs, frames)
            tgt = Image.open(tpng)
            tgt_frames = slice_frames(tgt, w, h)

            if len(tgt_frames) != ncells:
                counts["mismatch"] += 1
                detail.append((name, "skip", f"frame-count {ncells} (dirs={dirs} frames={frames}) != target {len(tgt_frames)} ({rsi}/{dstate})")); continue

            diffs = [visible_diff(tgt_frames[i], new_frames[i]) for i in range(ncells)]
            if any(d == -1 for d in diffs):
                counts["mismatch"] += 1; detail.append((name, "skip", f"frame size mismatch vs {rsi}/{dstate}")); continue
            total = sum(diffs)

            # --- Guardrails (issue #380) run BEFORE any write (pixels OR delays) ---
            # so a guard-rejected state is never mutated in any way.
            # (1) NonCommercial target: CC-BY-NC* is ShareAlike-INCOMPATIBLE with
            #     vg13's CC-BY-SA — never paint vg13 art into it / relicense it /
            #     touch its timing.
            lic = rsi_license(rsi)
            if is_noncommercial(lic):
                counts["skipped"] += 1
                detail.append((name, "skip", f"NC-target license {lic!r} (incompatible w/ CC-BY-SA) -> {rsi}/{dstate}"))
                continue
            # (2) Symmetric opaque-pixel ratio: an overlay/decomposition mismatch
            #     shows as src/tgt ink diverging in EITHER direction. Only meaningful
            #     for a real pixel port (total>0) — a pixel-identical state can't be
            #     a decomposition mismatch. Reclassify as `mismatch` (never written).
            if total > 0:
                so = sum(opaque_count(f) for f in new_frames)
                to = sum(opaque_count(f) for f in tgt_frames)
                ratio = (so / to) if to else float("inf")
                if not (ratio_lo <= ratio <= ratio_hi):
                    counts["mismatch"] += 1
                    detail.append((name, "skip", f"opaque-ratio {ratio:.2f} (src={so} tgt={to}) outside [{ratio_lo},{ratio_hi}] -> {rsi}/{dstate}"))
                    continue

            # State is APPROVED. Sync animated timing (frames>1): vg13 DMI `delay`
            # (deciseconds) -> RSI `delays` (seconds), /10. With --no-delay-only, do
            # this ONLY alongside a real pixel port (total>0): replacing the frames
            # carries their timing along. A delays-only change on a pixel-identical
            # state is the deferred animated-timing sub-case and is left for its own
            # focused pass, so a pixel-reskin wave never silently retimes existing art.
            per_frame_secs = dmi_delays_to_rsi(sinfo.get("delay", "")) if frames > 1 else []
            do_delays = bool(per_frame_secs) and (total > 0 or not no_delay_only)
            delays_changed = update_state_delays(rsi, dstate, dirs, per_frame_secs, dry) if do_delays else False

            if total == 0:
                if delays_changed:
                    counts["ported"] += 1
                    detail.append((name, "PORT", f"-> {rsi}/{dstate} (delays only: {per_frame_secs})"))
                    touched.setdefault(rsi, set()).add(dmi)
                else:
                    counts["noop"] += 1
                    tag = f"-> {rsi}/{dstate}" + (f" ({ncells} frames)" if ncells > 1 else "")
                    detail.append((name, "noop", tag))
                continue

            if not dry:
                cols = tgt.width // w; rows = tgt.height // h
                reshape_into(new_frames, cols, rows, w, h).save(tpng)
            counts["ported"] += 1
            changed = [i for i, d in enumerate(diffs) if d > 0]
            dtag = f", delays {per_frame_secs}" if delays_changed else ""
            detail.append((name, "PORT", f"-> {rsi}/{dstate} ({dirs}-dir x {frames}-frame, {total}px in frames {changed}{dtag})"))
            touched.setdefault(rsi, set()).add(dmi)
        status = "reviewed" if (counts["deferred"] == 0 and counts["mismatch"] == 0) else "in_progress"
        results.append({"dmi": dmi, "status": status, "counts": counts, "detail": detail})
        line = " ".join(f"{k}={v}" for k, v in counts.items() if v)
        print(f"[{status:11}] {dmi}: {line or 'nothing'}")
        for nm, tag, msg in detail:
            print(f"      {tag:5} {nm}: {msg}")

    attr = []
    for rsi in sorted(touched):
        if update_attribution(rsi, sha, dry):
            attr.append(rsi)
    if attr:
        print("\nattribution added to:", ", ".join(attr))

    out = os.path.join(os.path.dirname(sys.argv[1]), "transfer_results.json")
    json.dump({"results": results, "touched": {k: sorted(v) for k, v in touched.items()}},
              open(out, "w", encoding="utf-8"), indent=2)
    tot = {k: sum(r["counts"][k] for r in results) for k in ("ported", "noop", "skipped", "deferred", "mismatch")}
    print(f"\nTOT(states): {tot}   touched RSIs: {len(touched)}   {'(DRY RUN)' if dry else ''}")
    print("results ->", os.path.relpath(out, REPO) if out.startswith(REPO) else out)


if __name__ == "__main__":
    main()
