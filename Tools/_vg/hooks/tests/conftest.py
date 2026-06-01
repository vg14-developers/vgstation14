"""Shared pytest helpers for hook tests."""
import json
import subprocess
import sys
from pathlib import Path

import pytest

HOOKS_DIR = Path(__file__).resolve().parents[1]


@pytest.fixture
def run_hook():
    """Invoke a hook script with a PreToolUse payload, return (returncode, stdout, stderr, decision_or_None)."""
    def _run(script_name, tool_name, tool_input):
        payload = json.dumps({
            "session_id": "test",
            "tool_name": tool_name,
            "tool_input": tool_input,
        })
        proc = subprocess.run(
            [sys.executable, str(HOOKS_DIR / script_name)],
            input=payload,
            capture_output=True,
            text=True,
            timeout=5,
        )
        decision = None
        if proc.stdout.strip():
            try:
                out = json.loads(proc.stdout)
                decision = out.get("hookSpecificOutput", {}).get("permissionDecision")
            except json.JSONDecodeError:
                pass
        return proc.returncode, proc.stdout, proc.stderr, decision
    return _run
