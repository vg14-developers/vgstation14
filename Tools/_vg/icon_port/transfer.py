#!/usr/bin/env python
"""Deterministic vg13->vg14 icon transfer from a mapping file.

Input: a mapping JSON (list of {dmi, states:[{state, exists_in_vg14, vg14_rsi,
vg14_state, ...}]}) as produced by the Phase-1 mapping agents.

For each state with a vg14 counterpart: extract the vg13 DMI cell and overwrite
the target RSI state PNG — but ONLY when visibly different (compare-before-write;
transparent-pixel RGB differences are ignored). Multi-dir / animated states are
DEFERRED (not yet validated). Updates touched RSIs' meta.json copyright with vg13
provenance (idempotent). Emits results.json + a per-DMI summary.

Usage:
  python Tools/_vg/icon_port/transfer.py <mapping.json> [--dry] [--sha SHA]
"""
import os, re, sys, json
from PIL import Image

VG13 = os.environ.get("VG13_PATH", r"C:\Users\tsear\Desktop\Coding\vgstation13")
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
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
            cur = {"name": sm.group(1), "dirs": 1, "frames": 1}; states.append(cur); continue
        if cur is not None:
            dm = re.match(r"\s*dirs\s*=\s*(\d+)", line); fm = re.match(r"\s*frames\s*=\s*(\d+)", line)
            if dm: cur["dirs"] = int(dm.group(1))
            elif fm: cur["frames"] = int(fm.group(1))
    return img, w, h, states


def cell_offset(states, name):
    off = 0
    for s in states:
        if s["name"] == name: return off, s
        off += s["dirs"] * s["frames"]
    return None, None


def extract(img, cell, w, h):
    cols = img.width // w
    return img.crop(((cell % cols) * w, (cell // cols) * h, (cell % cols) * w + w, (cell // cols) * h + h))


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
    # 2) license: vg13 art is CC-BY-SA-3.0 -> upgrade anything that isn't CC-BY-SA
    lm = re.search(r'("license"\s*:\s*")((?:[^"\\]|\\.)*)(")', t)
    if lm and not lm.group(2).startswith("CC-BY-SA"):
        t = t[:lm.start(2)] + "CC-BY-SA-3.0" + t[lm.end(2):]; changed = True
    if changed and not dry:
        open(meta, "w", encoding="utf-8", newline="").write(t)
    return changed


def main():
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(1)
    mapping = json.load(open(sys.argv[1], encoding="utf-8"))
    dry = "--dry" in sys.argv
    sha = (sys.argv[sys.argv.index("--sha") + 1] if "--sha" in sys.argv else "HEAD")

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

            # canonical vg13 frame sequence (sequential DMI cells = canonical
            # RsiDirection order for the validated dirs-XOR-frames cases; verified
            # byte-equal to convert_dmi on barricade 4-dir + cloning 4-frame).
            new_frames = [extract(img, off + i, w, h) for i in range(ncells)]
            tgt = Image.open(tpng)
            tgt_frames = slice_frames(tgt, w, h)

            # dirs>1 AND frames>1: DMI cell interleaving (frame-major vs dir-major)
            # not yet validated -> keep deferring until a real example proves it.
            if dirs > 1 and frames > 1:
                counts["deferred"] += 1
                detail.append((name, "defer", f"dir+anim interleaving unvalidated (dirs={dirs} frames={frames})")); continue

            if len(tgt_frames) != ncells:
                counts["mismatch"] += 1
                detail.append((name, "skip", f"frame-count {ncells} (dirs={dirs} frames={frames}) != target {len(tgt_frames)} ({rsi}/{dstate})")); continue

            diffs = [visible_diff(tgt_frames[i], new_frames[i]) for i in range(ncells)]
            if any(d == -1 for d in diffs):
                counts["mismatch"] += 1; detail.append((name, "skip", f"frame size mismatch vs {rsi}/{dstate}")); continue
            total = sum(diffs)
            if total == 0:
                counts["noop"] += 1
                tag = f"-> {rsi}/{dstate}" + (f" ({ncells} frames)" if ncells > 1 else "")
                detail.append((name, "noop", tag)); continue

            # Real change. Animated (frames>1) real-changes also depend on the
            # DMI->RSI delay-unit conversion, which is still unverified -> defer
            # those; multi-dir static states (frames==1, e.g. barricade) have no
            # delays and are fully validated -> write now.
            if frames > 1:
                counts["deferred"] += 1
                detail.append((name, "defer", f"animated real-change ({total}px) — delay-unit unverified")); continue

            if not dry:
                cols = tgt.width // w; rows = tgt.height // h
                reshape_into(new_frames, cols, rows, w, h).save(tpng)
            counts["ported"] += 1
            changed = [i for i, d in enumerate(diffs) if d > 0]
            detail.append((name, "PORT", f"-> {rsi}/{dstate} ({dirs}-dir, {total}px in frames {changed})"))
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
