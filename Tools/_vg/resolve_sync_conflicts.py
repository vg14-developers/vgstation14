#!/usr/bin/env python3
"""Resolve a partially-conflicted upstream merge.

Run AFTER `git merge --no-commit upstream/master` produces conflicts. For each
conflicted path:

  - If it matches a rule in --resolutions, take 'ours' silently. 'Ours' may be
    keep-our-edit (`git checkout --ours` + stage) or keep-our-deletion
    (`git rm`), depending on the conflict shape.
  - Otherwise: snapshot upstream's version under <snapshot-dir>/<path> (so a
    reviewer can see what upstream wanted), then take 'ours' so the sync
    branch builds.

Writes a markdown report to --report describing what happened. Does NOT
commit — the caller commits.

Usage: resolve_sync_conflicts.py
         --resolutions Tools/_vg/sync-resolutions.txt
         --snapshot-dir .sync-conflicts
         --report sync-conflict-report.md
"""
import argparse
import fnmatch
import os
import subprocess
import sys


def parse_resolutions(path):
    """Return a list of (kind, pattern, reason) tuples."""
    rules = []
    with open(path, encoding="utf-8") as fh:
        for raw in fh:
            line = raw.rstrip("\r\n")
            if not line.strip() or line.lstrip().startswith("#"):
                continue
            reason = ""
            if "#" in line:
                line, reason = line.split("#", 1)
                reason = reason.strip()
            parts = line.split(None, 1)
            if len(parts) != 2:
                continue
            kind, pattern = parts[0].strip(), parts[1].strip()
            if kind not in ("path", "glob"):
                continue
            rules.append((kind, pattern, reason))
    return rules


def matches(rules, path):
    for kind, pattern, reason in rules:
        if kind == "path" and pattern == path:
            return reason or "(matched path rule)"
        if kind == "glob" and fnmatch.fnmatchcase(path, pattern):
            return reason or "(matched glob rule)"
    return None


def git(*args, check=True, capture=True):
    return subprocess.run(
        ["git", *args],
        capture_output=capture, text=True, encoding="utf-8",
        errors="replace", check=check,
    )


def conflicted_paths():
    out = git("diff", "--name-only", "--diff-filter=U").stdout
    return [p for p in out.splitlines() if p]


def porcelain_xy():
    """Return {path: xy} from `git status --porcelain` (xy = two-char status)."""
    out = git("status", "--porcelain").stdout
    rows = {}
    for line in out.splitlines():
        if len(line) < 4:
            continue
        rows[line[3:]] = line[:2]
    return rows


def snapshot_upstream(path, snapshot_dir):
    """Write upstream's blob for <path> to <snapshot_dir>/<path>.

    Returns True on success, False if upstream has no version (e.g. upstream
    deleted the file).
    """
    result = subprocess.run(
        ["git", "show", f"MERGE_HEAD:{path}"],
        capture_output=True, text=False,
    )
    if result.returncode != 0:
        return False
    dest = os.path.join(snapshot_dir, path)
    parent = os.path.dirname(dest)
    if parent:
        os.makedirs(parent, exist_ok=True)
    with open(dest, "wb") as fh:
        fh.write(result.stdout)
    return True


def take_ours(path, xy):
    """Resolve a conflict in favor of 'ours' for any conflict shape."""
    # If our side is a deletion, the file should stay deleted.
    if xy.startswith("D"):
        git("rm", "-f", "--", path)
        return
    # Otherwise keep our blob and stage it.
    git("checkout", "--ours", "--", path)
    git("add", "--", path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--resolutions", required=True)
    ap.add_argument("--snapshot-dir", required=True)
    ap.add_argument("--report", required=True)
    args = ap.parse_args()

    rules = parse_resolutions(args.resolutions)
    statuses = porcelain_xy()
    paths = conflicted_paths()

    auto_resolved = []   # (path, reason)
    snapshotted = []     # (path, upstream_existed)

    for path in paths:
        xy = statuses.get(path, "UU")
        reason = matches(rules, path)
        if reason is not None:
            take_ours(path, xy)
            auto_resolved.append((path, reason))
        else:
            upstream_existed = snapshot_upstream(path, args.snapshot_dir)
            take_ours(path, xy)
            snapshotted.append((path, upstream_existed))

    # Stage the snapshot directory if anything was written, so reviewers can
    # see upstream's version directly in the PR diff.
    if any(existed for _, existed in snapshotted):
        git("add", "--", args.snapshot_dir)

    with open(args.report, "w", encoding="utf-8") as fh:
        if auto_resolved:
            fh.write("### Auto-resolved (took ours)\n\n")
            for path, reason in auto_resolved:
                fh.write(f"- `{path}` — {reason}\n")
            fh.write("\n")
        if snapshotted:
            fh.write("### Needs manual integration\n\n")
            fh.write(
                "The sync branch builds because 'ours' was kept. Upstream's "
                "version is snapshotted at the path shown — review each one "
                "and integrate whatever's worth keeping.\n\n"
            )
            for path, existed in snapshotted:
                if existed:
                    fh.write(f"- `{path}` → see `.sync-conflicts/{path}`\n")
                else:
                    fh.write(
                        f"- `{path}` (upstream deleted; ours kept)\n"
                    )

    print(f"Auto-resolved: {len(auto_resolved)}")
    print(f"Snapshot+ours: {len(snapshotted)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
