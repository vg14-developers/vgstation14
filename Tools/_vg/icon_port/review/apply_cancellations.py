#!/usr/bin/env python
"""Revert the icons a reviewer cancelled, using the gallery's manifest.

Reads <gallery>/manifest.json (baseline + every reviewed state) and
<gallery>/cancellations.json (the ticked paths), then in the working tree:

  1. restores each cancelled PNG to its baseline (pre-port) pixels;
  2. for any .rsi whose *entire* reviewed state set was cancelled, also restores
     that RSI's meta.json to baseline (drops the now-unused vg13 attribution);
     an RSI with some states kept keeps its meta;
  3. removes the cancelled PNG paths from Tools/_vg/sync-resolutions.txt.

It does NOT commit or push — the orchestrator stages, shows the diff, and commits
after the human's approval gate. Idempotent: re-running with the same inputs is a
no-op once the files already match baseline.

Usage: python apply_cancellations.py [--gallery DIR] [--repo-path PATH] [--dry-run]
"""
import argparse
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SYNC_REL = "Tools/_vg/sync-resolutions.txt"


def git_out(args, repo_root):
    r = subprocess.run(["git", *args], cwd=repo_root, capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError(f"git {' '.join(args)} failed: {r.stderr}")
    return r.stdout


def plan_reverts(entries, cancel):
    """Pure planner. Given all reviewed `entries` (each {path}) and the `cancel`
    set of paths, return (pngs, metas): the PNGs to restore and the meta.json
    files to restore (one per fully-cancelled .rsi dir)."""
    cancel = set(cancel)
    by_dir = {}            # .rsi dir -> set(all reviewed paths)
    cancelled_by_dir = {}  # .rsi dir -> set(cancelled paths)
    for e in entries:
        d = os.path.dirname(e["path"])
        by_dir.setdefault(d, set()).add(e["path"])
    pngs = []
    for e in entries:
        if e["path"] in cancel:
            pngs.append(e["path"])
            cancelled_by_dir.setdefault(os.path.dirname(e["path"]), set()).add(e["path"])
    metas = [f"{d}/meta.json" for d, c in cancelled_by_dir.items() if c == by_dir[d]]
    return sorted(pngs), sorted(metas)


def prune_sync(sync_path, cancel):
    if not os.path.exists(sync_path):
        return 0
    cancel = set(cancel)
    kept, removed = [], 0
    with open(sync_path, encoding="utf-8") as f:
        for line in f:
            s = line.strip()
            if s.startswith("path "):
                p = s[5:].split("#")[0].strip()
                if p in cancel:
                    removed += 1
                    continue
            kept.append(line)
    if removed:
        with open(sync_path, "w", encoding="utf-8", newline="\n") as f:
            f.writelines(kept)
    return removed


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--gallery", default=os.path.join(HERE, ".gallery"))
    ap.add_argument("--repo-path", default=HERE)
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()

    repo_root = git_out(["rev-parse", "--show-toplevel"], a.repo_path).strip()
    manifest = json.load(open(os.path.join(a.gallery, "manifest.json"), encoding="utf-8"))
    cpath = os.path.join(a.gallery, "cancellations.json")
    if not os.path.exists(cpath):
        sys.exit(f"no cancellations.json in {a.gallery} — nothing submitted yet")
    cancel = json.load(open(cpath, encoding="utf-8")).get("cancel", [])
    if not cancel:
        print("cancellations.json lists 0 icons — nothing to revert.")
        return

    baseline = manifest["baseline"]
    pngs, metas = plan_reverts(manifest["entries"], cancel)
    unknown = sorted(set(cancel) - {e["path"] for e in manifest["entries"]})

    print(f"baseline = {baseline}")
    print(f"reverting {len(pngs)} PNG(s); restoring {len(metas)} fully-cancelled meta.json")
    if unknown:
        print(f"WARNING: {len(unknown)} cancelled path(s) not in manifest (ignored):")
        for p in unknown:
            print("  ", p)
    if a.dry_run:
        for p in pngs + metas:
            print("  would restore:", p)
        return

    for p in pngs + metas:
        subprocess.run(["git", "checkout", baseline, "--", p], cwd=repo_root, check=True)
    removed = prune_sync(os.path.join(repo_root, SYNC_REL), cancel)

    print(f"restored {len(pngs)} PNG(s) + {len(metas)} meta.json to baseline; "
          f"pruned {removed} sync-resolutions line(s).")
    print("staged nothing - review `git status`, then commit behind the approval gate.")


if __name__ == "__main__":
    main()
