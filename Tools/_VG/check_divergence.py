#!/usr/bin/env python3
"""vgstation14 PR-time divergence advisory.

Compares the PR's non-additive file changes against the committed divergence
lockfile (`.github/vg-divergence.lock`, regenerated post-merge by
`vg-divergence-update.yml`) and reports whether the PR introduces NEW
divergence (files not previously in the upstream conflict surface).

Always exits 0 — this is an advisory, not a gate. The lockfile is the
authoritative record and is maintained automatically.

Usage: check_divergence.py <name-status-file>
where <name-status-file> is the output of
`git diff --name-status <base>...<head>` for the PR.
"""
import sys

LOCKFILE = ".github/vg-divergence.lock"

# Kept in sync with compute_divergence.py.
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


def load_lockfile():
    try:
        with open(LOCKFILE, encoding="utf-8") as fh:
            return {line.split("\t", 1)[0]
                    for line in fh.read().splitlines() if line}
    except OSError:
        return set()


def parse_diff(lines):
    for line in lines:
        line = line.rstrip("\r\n")
        if not line:
            continue
        parts = line.split("\t")
        status = parts[0][0]
        path = parts[-1]
        yield status, path


def main(argv):
    if len(argv) != 2:
        print("usage: check_divergence.py <name-status-file>", file=sys.stderr)
        return 2
    with open(argv[1], encoding="utf-8") as fh:
        changes = list(parse_diff(fh))

    already_divergent = load_lockfile()

    non_additive = sorted({
        path for status, path in changes
        if status in ("M", "D", "R") and not is_additive(path)
    })

    if not non_additive:
        print("OK: all changes are additive.")
        return 0

    new_divergent = [p for p in non_additive if p not in already_divergent]
    revisited = [p for p in non_additive if p in already_divergent]

    if new_divergent:
        print("Notice: this PR adds the following files to the upstream "
              "divergence surface:")
        for p in new_divergent:
            print(f"  + {p}")
        print("")
        print("If any of these can live in _VG/, prefer that — it avoids "
              "future upstream-merge conflicts. Otherwise the lockfile will "
              "be refreshed automatically when this PR merges; no manual "
              "registry update needed.")

    if revisited:
        if new_divergent:
            print("")
        print("Already-divergent files this PR re-edits (no new conflict "
              "surface):")
        for p in revisited:
            print(f"  ~ {p}")

    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
