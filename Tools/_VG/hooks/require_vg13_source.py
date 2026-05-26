#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard requiring vg13 source citations on parity issues.

Wired into .claude/settings.json as a Bash PreToolUse hook. Reads the raw
payload on stdin. When the Bash command is `gh issue create` carrying either
the `parity` or `needs-spec` label, the issue body must contain a
`## vg13 Source` heading and at least one `path.dm:<line>` citation.

Bypass: add `--label human-curated`.
"""
import json
import re
import shlex
import sys

SUBCOMMAND_RE = re.compile(r"\bgh\s+issue\s+create\b")
HEADING_RE = re.compile(r"^##\s+vg13\s+Source\b", re.MULTILINE | re.IGNORECASE)
CITATION_RE = re.compile(r"[\w/.\-]+\.dm:\d+")
TRIGGER_LABELS = {"parity", "needs-spec"}
BYPASS_LABEL = "human-curated"

REASON = """\
Blocked: parity / needs-spec issues must include a vg13 source citation.

Required body contents:
  ## vg13 Source
  - vg13_sha: <from snapshot_info>
  - procs:
    - code/modules/<...>.dm:<line> (proc/<name>)
  - types:
    - /obj/item/<...> (code/modules/<...>.dm:<line>)

Minimum: a `## vg13 Source` heading and at least one `path.dm:<line>` line.

Bypass (human-curated issues): add `--label human-curated`."""


def deny(reason):
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def _decode_escape_sequences(s):
    """Expand literal \\n, \\t, \\r sequences (produced by Python repr()) into real chars.

    When a multiline string is embedded in a shell command via f-string with !r,
    shlex.split sees the string with literal backslash-n rather than real newlines.
    This restores them so that regex anchors like ^ work correctly under MULTILINE.
    """
    return s.replace("\\n", "\n").replace("\\t", "\t").replace("\\r", "\r")


def extract_labels_and_body(command):
    """Return (labels: set[str], body: str | None) from a parsed `gh issue create` command."""
    try:
        tokens = shlex.split(command, posix=True)
    except ValueError:
        return set(), None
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
            body = _decode_escape_sequences(tokens[i + 1])
            i += 2
            continue
        if tok.startswith("--body="):
            body = _decode_escape_sequences(tok.split("=", 1)[1])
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


def main():
    try:
        payload = json.loads(sys.stdin.read())
    except json.JSONDecodeError:
        sys.exit(0)
    if payload.get("tool_name") != "Bash":
        sys.exit(0)
    command = (payload.get("tool_input") or {}).get("command", "") or ""
    if not SUBCOMMAND_RE.search(command):
        sys.exit(0)

    labels, body = extract_labels_and_body(command)
    if not (labels & TRIGGER_LABELS):
        sys.exit(0)
    if BYPASS_LABEL in labels:
        sys.exit(0)

    body_text = body or ""
    if not HEADING_RE.search(body_text) or not CITATION_RE.search(body_text):
        deny(REASON)
    sys.exit(0)


if __name__ == "__main__":
    main()
