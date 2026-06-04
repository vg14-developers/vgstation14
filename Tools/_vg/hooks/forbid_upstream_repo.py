#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard forbidding operations against the upstream repo.

Wired into .claude/settings.json as a Bash PreToolUse hook. Reads the raw
hook payload on stdin. Denies any Bash command that would touch
`space-wizards/space-station-14` (the upstream parent of this fork):

- Explicit `space-wizards/space-station-14` references in any command.
- `gh` subcommands that default to the parent repo when no `--repo` is given
  (`pr`, `issue`, `release`, `run`, `workflow`, `label`, `browse`, `project`,
  `api`, `search`, `cache`, `attestation`, `ruleset`) — unless the command
  explicitly names the fork `vg14-developers/vgstation14` or its owner
  `vg14-developers` (the latter for owner-scoped subcommands that take no
  `owner/repo` slug, e.g. `gh project --owner vg14-developers`).
- `git push` / `git pull` against the `upstream` git remote. Read-only
  `git fetch upstream` is allowed so agents can still sync.

This catches the common footgun: from a fork checkout, `gh issue list` and
similar silently hit the upstream repo because the GitHub CLI's repo
resolution prefers the parent. Agents must always pass
`--repo vg14-developers/vgstation14` (or `-R …`).
"""
import json
import re
import shlex
import sys

UPSTREAM_REPO = "space-wizards/space-station-14"
FORK_REPO = "vg14-developers/vgstation14"
FORK_OWNER = "vg14-developers"

# gh subcommands that operate on a repo and default to the parent repo when
# no --repo is given. Agents must include --repo / -R or reference the fork
# inline (e.g., `gh api repos/vg14-developers/vgstation14/...`).
GH_REPO_SUBCOMMANDS = {
    "pr", "issue", "release", "run", "workflow", "label",
    "browse", "project", "api", "search", "cache", "attestation",
    "ruleset",
}

# gh subcommands that don't operate on the current-repo context.
GH_SAFE = {
    "auth", "config", "extension", "alias", "completion",
    "help", "status", "gist", "secret", "ssh-key", "gpg-key",
    "variable", "repo", "co", "org",
}

UPSTREAM_REASON = (
    f"Blocked: command references upstream {UPSTREAM_REPO}. "
    f"vgstation14 work targets {FORK_REPO} only — never the upstream repo."
)

GIT_UPSTREAM_REASON = (
    "Blocked: 'git push' / 'git pull' against the 'upstream' remote is "
    f"forbidden. The 'upstream' remote points at {UPSTREAM_REPO}; vgstation14 "
    f"work targets {FORK_REPO} only. Read-only 'git fetch upstream' is allowed."
)


def gh_missing_repo_reason(sub):
    hint = (f"--owner {FORK_OWNER}" if sub == "project"
            else f"--repo {FORK_REPO} (or -R {FORK_REPO})")
    return (
        f"Blocked: 'gh {sub} ...' defaults to the upstream parent repo "
        f"({UPSTREAM_REPO}) because this checkout is a fork. Re-run with "
        f"{hint}, or name the fork owner '{FORK_OWNER}' inline. For 'gh api', "
        f"embed the fork in the path: 'repos/{FORK_REPO}/...'."
    )


def deny(reason):
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def split_pipeline(command):
    """Coarse split on shell separators so each piece can be tokenised."""
    return re.split(r"\|\||&&|[|;&]", command)


def find_subcommand(args):
    """Return the first non-flag token in args, or None."""
    for a in args:
        if not a.startswith("-"):
            return a
    return None


def check_gh(tokens):
    """Validate a single tokenised `gh ...` invocation."""
    try:
        gh_idx = tokens.index("gh")
    except ValueError:
        return
    args = tokens[gh_idx + 1:]
    sub = find_subcommand(args)
    if sub is None or sub in GH_SAFE or sub not in GH_REPO_SUBCOMMANDS:
        return
    # Accept the fork's repo slug, or its owner (for owner-scoped subcommands
    # like `gh project --owner vg14-developers`, which carry no owner/repo
    # slug), appearing anywhere in the args.
    joined = " ".join(args)
    if FORK_REPO in joined or FORK_OWNER in joined:
        return
    # `gh project` subcommands that act on an explicit Projects v2 node ID
    # (--id / --project-id / --field-id) are scoped to that opaque global ID,
    # not to a repo, so gh can't default them to the upstream parent. Some of
    # them take no --owner at all (e.g. `field-delete --id <FIELD_ID>`), so the
    # owner can't appear inline — accept the node-ID form. A node ID names no
    # repo, so this cannot reach the upstream repo.
    if sub == "project" and any(
        a in ("--id", "--project-id", "--field-id") for a in args
    ):
        return
    deny(gh_missing_repo_reason(sub))


def check_git_remote(tokens):
    """Block 'git push' / 'git pull' against the upstream remote."""
    try:
        git_idx = tokens.index("git")
    except ValueError:
        return
    args = tokens[git_idx + 1:]
    # Skip leading 'git' global flags (e.g., -c key=val, -C path).
    i = 0
    while i < len(args) and args[i].startswith("-"):
        if args[i] in ("-c", "-C") and i + 1 < len(args):
            i += 2
        else:
            i += 1
    if i >= len(args):
        return
    sub = args[i]
    if sub not in ("push", "pull"):
        return
    # Find the first positional after the subcommand - that's the remote name.
    j = i + 1
    while j < len(args):
        a = args[j]
        if a.startswith("-"):
            # Skip flag (and its value if it takes one).
            if a in ("-o", "--push-option", "--receive-pack", "--repo",
                    "--exec", "-u", "--set-upstream-to") and j + 1 < len(args):
                j += 2
            else:
                j += 1
            continue
        if a == "upstream":
            deny(GIT_UPSTREAM_REASON)
        return


def main():
    try:
        payload = json.loads(sys.stdin.read())
    except json.JSONDecodeError:
        sys.exit(0)
    if payload.get("tool_name") != "Bash":
        sys.exit(0)
    command = (payload.get("tool_input") or {}).get("command", "") or ""

    if UPSTREAM_REPO in command:
        deny(UPSTREAM_REASON)

    for piece in split_pipeline(command):
        try:
            tokens = shlex.split(piece, posix=True)
        except ValueError:
            continue
        if not tokens:
            continue
        if "gh" in tokens:
            check_gh(tokens)
        if "git" in tokens:
            check_git_remote(tokens)
    sys.exit(0)


if __name__ == "__main__":
    main()
