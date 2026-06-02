#!/usr/bin/env python
"""Living tracker for the vg13 -> vg14 icon port.

Canonical data: docs/vg/icon-port/tracker.tsv  (one row per vg13 DMI)
Human view:     docs/vg/icon-port/README.md     (SUMMARY block regenerated here)

The tracker exists so future agents/sessions DO NOT re-review DMIs already done.
Read it before working a DMI; update its row after. See docs/vg/icon-port/runbook.md.

Usage:
  python Tools/_vg/icon_port/tracker.py seed
      Walk the vg13 checkout, add any missing DMI as `unreviewed`, preserve
      existing reviewed/in_progress rows, rewrite sorted. Idempotent.
  python Tools/_vg/icon_port/tracker.py set <dmi> <status> <ported> <noop> <skipped> [notes...]
      Update one row. status in: unreviewed|in_progress|reviewed.
  python Tools/_vg/icon_port/tracker.py todo [N]
      Print the next N `unreviewed` DMIs (for batch planning).
  python Tools/_vg/icon_port/tracker.py summary
      Print counts and regenerate the README SUMMARY block.

vg13 checkout path: env VG13_PATH, else the default below.
"""
import os, sys, re, glob

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
TRACKER = os.path.join(REPO, "docs", "vg", "icon-port", "tracker.tsv")
README = os.path.join(REPO, "docs", "vg", "icon-port", "README.md")
VG13 = os.environ.get("VG13_PATH", r"C:\Users\tsear\Desktop\Coding\vgstation13")
COLS = ["dmi", "status", "states", "ported", "noop", "skipped", "reviewed_sha", "notes"]
STATUSES = ("unreviewed", "in_progress", "reviewed")


def count_states(path):
    """Number of icon_states in a DMI (0 if unparseable)."""
    try:
        from PIL import Image
        img = Image.open(path)
        txt = dict(getattr(img, "text", {}) or {})
        for k, v in (img.info or {}).items():
            if isinstance(v, str):
                txt.setdefault(k, v)
        desc = next((v for v in txt.values() if isinstance(v, str) and "# BEGIN DMI" in v), "")
        return len(re.findall(r'\bstate\s*=\s*"', desc))
    except Exception:
        return 0


def load():
    rows = {}
    if os.path.exists(TRACKER):
        with open(TRACKER, encoding="utf-8") as f:
            lines = f.read().splitlines()
        for line in lines[1:]:
            if not line.strip():
                continue
            parts = line.split("\t")
            parts += [""] * (len(COLS) - len(parts))
            rows[parts[0]] = dict(zip(COLS, parts))
    return rows


def save(rows):
    os.makedirs(os.path.dirname(TRACKER), exist_ok=True)
    out = ["\t".join(COLS)]
    for dmi in sorted(rows):
        r = rows[dmi]
        out.append("\t".join(str(r.get(c, "")) for c in COLS))
    with open(TRACKER, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


def seed():
    rows = load()
    found = 0
    for path in glob.glob(os.path.join(VG13, "**", "*.dmi"), recursive=True):
        rel = os.path.relpath(path, VG13).replace("\\", "/")
        found += 1
        if rel not in rows:
            rows[rel] = {"dmi": rel, "status": "unreviewed", "states": count_states(path),
                         "ported": "", "noop": "", "skipped": "", "reviewed_sha": "", "notes": ""}
        elif not rows[rel].get("states"):
            rows[rel]["states"] = count_states(path)
    save(rows)
    print(f"seeded: {found} DMIs scanned, tracker has {len(rows)} rows -> {os.path.relpath(TRACKER, REPO)}")


def set_row(dmi, status, ported, noop, skipped, notes):
    assert status in STATUSES, f"status must be one of {STATUSES}"
    rows = load()
    r = rows.get(dmi) or {"dmi": dmi, "states": ""}
    r.update({"dmi": dmi, "status": status, "ported": ported, "noop": noop,
              "skipped": skipped, "notes": notes.replace("\t", " ")})
    # stamp the vg13 commit this DMI was reviewed against (env VG13_SHA), so a
    # future vg13 bump can tell which rows predate it and need re-review.
    sha = os.environ.get("VG13_SHA", "")
    if status != "unreviewed" and sha:
        r["reviewed_sha"] = sha
    rows[dmi] = r
    save(rows)
    print(f"set {dmi}: {status} ported={ported} noop={noop} skipped={skipped} sha={r.get('reviewed_sha','')}")


def todo(n):
    rows = load()
    pend = [d for d in sorted(rows) if rows[d].get("status") == "unreviewed"]
    for d in pend[:n]:
        print(d)
    print(f"# {len(pend)} unreviewed remaining")


def summary():
    rows = load()
    n = len(rows)
    by = {s: 0 for s in STATUSES}
    tot = {"states": 0, "ported": 0, "noop": 0, "skipped": 0}
    for r in rows.values():
        by[r.get("status", "unreviewed")] = by.get(r.get("status", "unreviewed"), 0) + 1
        for k in tot:
            try:
                tot[k] += int(r.get(k) or 0)
            except ValueError:
                pass
    reviewed = by.get("reviewed", 0)
    pct = (100.0 * reviewed / n) if n else 0.0
    bar = "#" * int(pct // 5) + "-" * (20 - int(pct // 5))
    block = (
        f"- **DMIs:** {n} total | **reviewed {reviewed}** ({pct:.1f}%) "
        f"| in_progress {by.get('in_progress',0)} | unreviewed {by.get('unreviewed',0)}\n"
        f"- **Progress:** `[{bar}]`\n"
        f"- **States in reviewed DMIs:** ported {tot['ported']} | "
        f"no-op {tot['noop']} | skipped {tot['skipped']}\n"
    )
    print(block)
    if os.path.exists(README):
        t = open(README, encoding="utf-8").read()
        t2 = re.sub(r"<!--SUMMARY-->.*?<!--/SUMMARY-->",
                    "<!--SUMMARY-->\n" + block + "<!--/SUMMARY-->", t, flags=re.S)
        if t2 != t:
            open(README, "w", encoding="utf-8", newline="\n").write(t2)
            print("(README SUMMARY block updated)")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "summary"
    if cmd == "seed":
        seed()
    elif cmd == "set":
        set_row(sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5], sys.argv[6],
                " ".join(sys.argv[7:]))
    elif cmd == "todo":
        todo(int(sys.argv[2]) if len(sys.argv) > 2 else 20)
    elif cmd == "summary":
        summary()
    else:
        print(__doc__)
        sys.exit(1)
