#!/usr/bin/env python3
"""Compute the vgstation14 upstream-divergence set.

Diffs `<upstream-ref>...HEAD` and prints every file that contributes to the
fork's upstream conflict surface: modified, deleted, or renamed-out-of-upstream
paths outside the additive zones. Output is `path<TAB>status` per line, sorted
by path, suitable as the body of `.github/vg-divergence.lock`.

Renames are recorded as two rows when applicable: the old path as `D` (if it
was an upstream file) and the new path with status `R` (if the new location is
also an upstream file). Renames that move an upstream file into an additive
zone are therefore recorded as a deletion of the old path only.

Usage: compute_divergence.py [<upstream-ref>]
       default upstream-ref: upstream/master
"""
import subprocess
import sys

ADDITIVE_PREFIXES = (".claude/", "docs/vg/", "docs/superpowers/")
ADDITIVE_FILES = frozenset((
    "AGENTS.md",
    "CLAUDE.md",
    ".github/ISSUE_TEMPLATE/03_dev_task.yml",
    ".github/vg-divergence.lock",
))


def is_additive(path):
    if path.startswith("_VG/") or "/_VG/" in path:
        return True
    if path.startswith(ADDITIVE_PREFIXES):
        return True
    if path in ADDITIVE_FILES:
        return True
    if path.startswith(".github/workflows/vg-") and path.endswith(".yml"):
        return True
    return False


def compute(upstream_ref):
    raw = subprocess.run(
        ["git", "diff", "--name-status", f"{upstream_ref}...HEAD"],
        capture_output=True, text=True, encoding="utf-8", errors="replace",
        check=True,
    ).stdout

    rows = set()
    for line in raw.splitlines():
        if not line:
            continue
        parts = line.split("\t")
        status = parts[0][0]  # collapse R100 -> R, C75 -> C

        if status == "A":
            continue  # net-new file, no upstream version to conflict with

        if status in ("R", "C"):
            old_path, new_path = parts[1], parts[2]
            if not is_additive(old_path):
                rows.add((old_path, "D"))
            if not is_additive(new_path):
                rows.add((new_path, status))
            continue

        path = parts[-1]
        if is_additive(path):
            continue
        rows.add((path, status))

    return sorted(rows)


def main(argv):
    ref = argv[1] if len(argv) > 1 else "upstream/master"
    for path, status in compute(ref):
        print(f"{path}\t{status}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
