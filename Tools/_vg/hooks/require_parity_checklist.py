#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard requiring a vg13 Parity Checklist on feature PRs.

Wired into .claude/settings.json as a Bash PreToolUse hook. Reads the raw
payload on stdin. When the Bash command actually invokes `gh pr create`, the PR
body must contain a `## vg13 Parity Checklist` heading (see
docs/vg/agents/work-item.md, "Required PR-body artifacts"). This is the forcing
function against silently-incomplete ports: the author must enumerate every
ledger behaviour and mark it ported / deferred / wont-port before the PR exists.

Every behaviour deferred out of scope must cite its tracking issue
(`deferred (#123)`). An out-of-scope item with no issue is a silent gap, not a
scope decision (see "Confirm scope and file issues" in work-item.md), so a
checklist table row that says `deferred` without a `#<issue>` is blocked too.

Detection is token-based, with shell comments stripped and `gh` required in
command position, so a command that merely *mentions* `gh pr create` inside a
`#` comment, a quoted string, a grep pattern, or as an argument to echo/printf
is NOT blocked. One level of `bash -c "..."` / `sh -c "..."` is unwrapped so the
guard is not trivially bypassed.

Bypass for non-feature PRs: add one of
  --label documentation | chore | docs | infra | ci | meta | human-curated
          | no-parity-checklist
(`documentation` is the live repo label; the rest are recognised for forward
compatibility if/when they are added to the repo.)

This is a guardrail, not a hard gate - a PR opened via the web UI bypasses it,
same as require_vg13_source.py.
"""
import json
import re
import shlex
import sys

HEADING_RE = re.compile(r"^##\s+vg13\s+Parity\s+Checklist\b", re.MULTILINE | re.IGNORECASE)
DEFERRED_RE = re.compile(r"\bdeferred\b", re.IGNORECASE)
ISSUE_RE = re.compile(r"#\d+")
BYPASS_LABELS = {"documentation", "chore", "docs", "infra", "ci", "meta",
                 "human-curated", "no-parity-checklist"}
SHELLS = {"bash", "sh", "zsh", "dash", "ash"}
# Shell control operators that put the following word back in command position.
OPERATORS = {"&&", "||", ";", ";;", "|", "|&", "&", "(", ")", "{", "}", "\n"}

REASON_NO_CHECKLIST = """\
Blocked: a feature PR must include a vg13 Parity Checklist in its body.

Required body contents (see docs/vg/agents/work-item.md):
  ## vg13 Parity Checklist
  ledger row: docs/vg/parity/ledger.yml#<vg13_path>  (vg13_sha <sha>)

  | vg13 behaviour (path.dm:line) | status | note |
  | ... | ported / deferred (#issue) / wont-port (reason) | ... |

One row per behaviour in the atom's ledger behaviors[]; every row marked
ported, deferred (#issue), or wont-port (reason). A behaviour that is neither
shipped nor listed is a gap, not a decision.

Bypass for a non-feature PR: add --label documentation (the live repo label),
or one of chore | docs | infra | ci | meta | human-curated | no-parity-checklist."""

REASON_DEFERRED_NO_ISSUE = """\
Blocked: a deferred behaviour must cite its tracking issue.

The Parity Checklist has a row marked `deferred` with no `#<issue>` number. An
out-of-scope item must be filed as an issue and referenced as `deferred (#123)`
(see "Confirm scope and file issues" in docs/vg/agents/work-item.md) - otherwise
the deferral is a silent gap. File the issue, cite it in the row, and retry."""


def deny(reason):
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def tokenize(command):
    """Split a shell command into tokens, honouring `#` comments.

    Returns the token list, or None on a parse error (unbalanced quote) so the
    caller can fail open.
    """
    lexer = shlex.shlex(command, posix=True)
    lexer.whitespace_split = True
    lexer.commenters = "#"
    try:
        return list(lexer)
    except ValueError:
        return None


def _matches_at(tokens, i):
    """True if `gh pr create` starts at index i AND `gh` is in command position."""
    return (
        i + 2 < len(tokens)
        and tokens[i] == "gh"
        and tokens[i + 1] == "pr"
        and tokens[i + 2] == "create"
        and (i == 0 or tokens[i - 1] in OPERATORS)
    )


def _find(tokens):
    return any(_matches_at(tokens, i) for i in range(len(tokens)))


def gh_pr_create_tokens(command):
    """Return the token list of a `gh pr create` invocation, or None.

    Unwraps one level of `<shell> -c "<inner>"` so a wrapped invocation is still
    seen. Returns the token list that actually contains the invocation (the
    outer command, or the unwrapped inner command) so labels/body parse from it.
    """
    tokens = tokenize(command)
    if tokens is None:
        return None
    if _find(tokens):
        return tokens
    for i in range(1, len(tokens) - 1):
        if tokens[i] == "-c" and tokens[i - 1] in SHELLS:
            inner = tokenize(tokens[i + 1])
            if inner is not None and _find(inner):
                return inner
    return None


def extract_labels_and_body(tokens):
    """Return (labels: set[str], body: str | None) from `gh pr create` tokens."""
    labels = set()
    body = None
    i = 0
    while i < len(tokens):
        tok = tokens[i]
        if tok == "--label" and i + 1 < len(tokens):
            labels.add(tokens[i + 1])
            i += 2
            continue
        if tok.startswith("--label="):
            labels.add(tok.split("=", 1)[1])
            i += 1
            continue
        if tok == "--body" and i + 1 < len(tokens):
            body = tokens[i + 1]
            i += 2
            continue
        if tok.startswith("--body="):
            body = tok.split("=", 1)[1]
            i += 1
            continue
        if tok == "--body-file" and i + 1 < len(tokens):
            try:
                with open(tokens[i + 1], "r", encoding="utf-8") as fh:
                    body = fh.read()
            except OSError:
                body = ""
            i += 2
            continue
        i += 1
    return labels, body


def deferred_rows_without_issue(body):
    """Checklist table rows marked `deferred` that cite no `#<issue>` number."""
    bad = []
    for line in body.splitlines():
        stripped = line.strip()
        if not stripped.startswith("|"):
            continue
        if DEFERRED_RE.search(stripped) and not ISSUE_RE.search(stripped):
            bad.append(stripped)
    return bad


def main():
    try:
        payload = json.loads(sys.stdin.read())
    except json.JSONDecodeError:
        sys.exit(0)
    if payload.get("tool_name") != "Bash":
        sys.exit(0)
    command = (payload.get("tool_input") or {}).get("command", "") or ""

    tokens = gh_pr_create_tokens(command)
    if tokens is None:
        sys.exit(0)

    labels, body = extract_labels_and_body(tokens)
    if labels & BYPASS_LABELS:
        sys.exit(0)

    body = body or ""
    if not HEADING_RE.search(body):
        deny(REASON_NO_CHECKLIST)
    if deferred_rows_without_issue(body):
        deny(REASON_DEFERRED_NO_ISSUE)
    sys.exit(0)


if __name__ == "__main__":
    main()
