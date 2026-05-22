#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard for GitHub CLI pull-request commands.

Wired into .claude/settings.json as a `Bash` PreToolUse hook. Reads the raw
hook payload on stdin and, for two mistakes agents make repeatedly, prints a
PreToolUse "deny" decision on stdout so the call never runs:

  1. `gh pr create` while the branch carries an unregistered upstream edit.
     Without this the VG: Divergence check only fails *after* the PR is open,
     costing a round trip. The check shells out to Tools/_VG/check_divergence.py
     - the exact script CI runs - so the local gate never drifts from CI.
  2. `gh pr edit` / `gh issue edit`. These fail against this repo: `gh`
     queries the deprecated Projects-classic GraphQL API and errors out.
     Agents must use the REST API (`gh api`) instead.

Anything else - and any environment error (no git, no network) - allows the
call. The hook is a fast local pre-flight; CI stays the authoritative gate.

Implemented in Python, not shell, so it is immune to CRLF line-ending
mangling on Windows checkouts.
"""
import json
import os
import subprocess
import sys
import tempfile

EDIT_REASON = """\
Blocked: 'gh pr edit' and 'gh issue edit' fail against this repo.
gh queries the deprecated Projects-classic GraphQL API and errors out. Use the
REST API instead:
  - Labels:     gh api -X POST repos/vg14-developers/vgstation14/issues/N/labels -f 'labels[]=NAME'
  - Title/body: gh api -X PATCH repos/vg14-developers/vgstation14/pulls/N -f title='...' -f body='...'
  - Assignees:  gh api -X POST repos/vg14-developers/vgstation14/issues/N/assignees -f 'assignees[]=USER'
A PR and an issue share one number namespace, so the /issues/ endpoint serves
labels and assignees for PRs too."""


def deny(reason):
    """Print a PreToolUse deny decision and exit."""
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def allow():
    """Emit nothing - the harness allows the call by default."""
    sys.exit(0)


def git(*args):
    """Run a git command; return stdout on success, or None on any failure."""
    try:
        out = subprocess.run(
            ("git",) + args, capture_output=True, text=True,
            encoding="utf-8", errors="replace", timeout=30)
    except (OSError, subprocess.SubprocessError):
        return None
    return out.stdout if out.returncode == 0 else None


def check_pr_create():
    """Deny `gh pr create` if the branch has an unregistered upstream edit."""
    root = git("rev-parse", "--show-toplevel")
    if not root:
        allow()  # not a git repo / git missing - fail open
    os.chdir(root.strip())
    # Refresh the base so the diff matches what CI sees; ignore offline failure.
    git("fetch", "-q", "origin", "master")
    diff = git("diff", "--name-status", "origin/master...HEAD")
    if diff is None:
        allow()  # no origin/master to compare against - fail open

    checker = os.path.join("Tools", "_VG", "check_divergence.py")
    fh = tempfile.NamedTemporaryFile(
        "w", suffix=".txt", delete=False, encoding="utf-8")
    try:
        fh.write(diff)
        fh.close()
        result = subprocess.run(
            (sys.executable, checker, fh.name), capture_output=True,
            text=True, encoding="utf-8", errors="replace", timeout=30)
    except (OSError, subprocess.SubprocessError):
        allow()  # checker could not run - fail open
    finally:
        fh.close()
        os.unlink(fh.name)

    if result.returncode == 0:
        allow()
    report = (result.stdout + result.stderr).strip()
    deny(
        "Blocked: the VG: Divergence check would fail for this PR.\n\n"
        + report
        + "\n\nFix it before opening the PR: move the change into a _VG/ "
        "additive zone, or record the upstream edit in "
        "docs/vg/divergence-registry.md - and make sure that file is "
        "committed as part of this PR.")


def main():
    payload = sys.stdin.read()
    if "gh pr edit" in payload or "gh issue edit" in payload:
        deny(EDIT_REASON)
    if "gh pr create" in payload:
        check_pr_create()
    allow()


if __name__ == "__main__":
    main()
