#!/usr/bin/env python3
"""vgstation14 divergence check.

Fails when a PR modifies or deletes upstream files outside the additive
zones without also updating docs/vg/divergence-registry.md.

Usage: python3 Tools/_VG/check_divergence.py <name-status-file>
where <name-status-file> is the output of `git diff --name-status <base>...<head>`.
"""
import sys

REGISTRY = "docs/vg/divergence-registry.md"

# Additive zones — directory prefixes that never create upstream conflict
# surface. None of these exist upstream: `.claude/` is the Claude Code config
# tree, `docs/vg/` and `docs/superpowers/` are fork process docs. Anything
# inside a `_VG/` folder is also additive (handled below).
ADDITIVE_PREFIXES = (".claude/", "docs/vg/", "docs/superpowers/")

# Fork-specific files that do not exist upstream, so editing them creates no
# conflict surface either. Mirrors the additive list documented in the header
# of docs/vg/divergence-registry.md.
ADDITIVE_FILES = frozenset((
    "AGENTS.md",
    "CLAUDE.md",
    ".github/ISSUE_TEMPLATE/03_dev_task.yml",
))


def is_additive(path):
    if path.startswith("_VG/") or "/_VG/" in path:
        return True
    if path.startswith(ADDITIVE_PREFIXES):
        return True
    if path in ADDITIVE_FILES:
        return True
    # Fork-specific CI workflows are all prefixed `vg-`.
    if path.startswith(".github/workflows/vg-") and path.endswith(".yml"):
        return True
    return False


def parse(lines):
    """Yield (status, path) pairs from `git diff --name-status` output."""
    for line in lines:
        line = line.rstrip("\r\n")
        if not line:
            continue
        parts = line.split("\t")
        status = parts[0]
        # Renames/copies look like `R100<TAB>old<TAB>new`; use the new path.
        path = parts[-1]
        yield status[0], path


def main(argv):
    if len(argv) != 2:
        print("usage: check_divergence.py <name-status-file>", file=sys.stderr)
        return 2
    try:
        with open(argv[1], encoding="utf-8") as fh:
            changes = list(parse(fh))
    except OSError as exc:
        print(f"error: cannot read '{argv[1]}': {exc}", file=sys.stderr)
        return 2

    changed_paths = {path for _, path in changes}
    registry_updated = REGISTRY in changed_paths

    # Conflict surface = modified, deleted, or renamed upstream files outside
    # the _VG zones. For renames `parse` yields the new path, so a rename into
    # a _VG/ folder is correctly treated as additive.
    divergent = sorted(
        path for status, path in changes
        if status in ("M", "D", "R")
        and path != REGISTRY
        and not is_additive(path)
    )

    if divergent and not registry_updated:
        print("ERROR: this PR changes upstream files outside the additive zones")
        print(f"but does not update {REGISTRY}.")
        print("Either move the change into a _VG/ folder, or record the")
        print("upstream edit in the divergence registry.")
        print("")
        print("Unregistered upstream changes:")
        for path in divergent:
            print(f"  - {path}")
        return 1

    if divergent:
        print(f"OK: {len(divergent)} registered upstream change(s); "
              f"{REGISTRY} updated.")
    else:
        print("OK: all changes are additive.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
