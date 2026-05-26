#!/usr/bin/env python3
"""vgstation14 - PreToolUse guard for parity ledger and coverage files.

Wired into .claude/settings.json as a Write/Edit/Bash PreToolUse hook. Blocks
writes to `docs/vg/parity/ledger.yml` unless the active skill is `parity` or
`pm` (per the marker file at .claude/state/active-skill). Blocks all writes
to `docs/vg/parity/COVERAGE.md` - that file is regenerated post-merge by CI
(`Tools/_VG/parity_charts.py`).

Marker file is treated as stale (= no active skill) after 2 hours.
"""
import json
import os
import sys
import time
from pathlib import Path

LEDGER = "docs/vg/parity/ledger.yml"
COVERAGE = "docs/vg/parity/COVERAGE.md"
ALLOWED_SKILLS = {"parity", "pm"}
STALE_AFTER_SECONDS = 2 * 60 * 60  # 2 hours

DEFAULT_MARKER = Path(
    os.environ.get("CLAUDE_PROJECT_DIR", ".")
) / ".claude" / "state" / "active-skill"

LEDGER_REASON_TEMPLATE = """\
Blocked: writes to {path} are restricted to /parity and /pm runs.

No active skill marker found (or marker is stale / for a different skill).
Marker file: .claude/state/active-skill (must contain `parity` or `pm`).

If you are running /parity or /pm and saw this anyway, the skill failed to
write its marker - start the skill from scratch via the Skill tool."""

COVERAGE_REASON = """\
Blocked: docs/vg/parity/COVERAGE.md is regenerated post-merge by CI.
Run `python Tools/_VG/parity_charts.py` locally only - do not commit edits.
The post-merge job in CI rewrites this file from ledger.yml automatically."""


def deny(reason):
    json.dump({"hookSpecificOutput": {
        "hookEventName": "PreToolUse",
        "permissionDecision": "deny",
        "permissionDecisionReason": reason,
    }}, sys.stdout)
    sys.exit(0)


def marker_path():
    env_override = os.environ.get("VG_ACTIVE_SKILL_MARKER")
    if env_override:
        return Path(env_override)
    return DEFAULT_MARKER


def active_skill():
    """Return the active skill name, or None if no fresh marker exists."""
    p = marker_path()
    if not p.exists():
        return None
    try:
        mtime = p.stat().st_mtime
    except OSError:
        return None
    if (time.time() - mtime) > STALE_AFTER_SECONDS:
        return None
    try:
        return p.read_text(encoding="utf-8").strip() or None
    except OSError:
        return None


def normalize(path):
    return (path or "").replace("\\", "/")


def touches(target, path_or_command):
    return target in normalize(path_or_command)


def check_target(target_path, ledger_reason):
    skill = active_skill()
    if skill in ALLOWED_SKILLS:
        return
    deny(ledger_reason.format(path=target_path))


def main():
    try:
        payload = json.loads(sys.stdin.read())
    except json.JSONDecodeError:
        sys.exit(0)
    tool_name = payload.get("tool_name", "")
    tool_input = payload.get("tool_input", {}) or {}

    if tool_name in ("Write", "Edit"):
        path = normalize(tool_input.get("file_path", ""))
        if path.endswith(COVERAGE):
            deny(COVERAGE_REASON)
        if path.endswith(LEDGER):
            check_target(LEDGER, LEDGER_REASON_TEMPLATE)
        sys.exit(0)

    if tool_name == "Bash":
        command = tool_input.get("command", "") or ""
        if touches(COVERAGE, command):
            deny(COVERAGE_REASON)
        if touches(LEDGER, command):
            check_target(LEDGER, LEDGER_REASON_TEMPLATE)
        sys.exit(0)

    sys.exit(0)


if __name__ == "__main__":
    main()
