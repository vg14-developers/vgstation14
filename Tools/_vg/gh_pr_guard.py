#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard for GitHub CLI pull-request commands.

Wired into .claude/settings.json as a `Bash` PreToolUse hook. Reads the raw
hook payload on stdin and denies `gh pr edit` / `gh issue edit`, which fail
against this repo: `gh` queries the deprecated Projects-classic GraphQL API
and errors out. Agents must use the REST API (`gh api`) instead.

Anything else is allowed.

Implemented in Python, not shell, so it is immune to CRLF line-ending
mangling on Windows checkouts.
"""
import json
import sys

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


def main():
    payload = sys.stdin.read()
    if "gh pr edit" in payload or "gh issue edit" in payload:
        deny(EDIT_REASON)
    sys.exit(0)


if __name__ == "__main__":
    main()
