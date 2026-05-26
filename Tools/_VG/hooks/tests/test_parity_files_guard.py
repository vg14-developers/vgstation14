"""Tests for parity_files_guard.py hook."""
import os
import time
from pathlib import Path

import pytest

SCRIPT = "parity_files_guard.py"
LEDGER = "docs/vg/parity/ledger.yml"
COVERAGE = "docs/vg/parity/COVERAGE.md"


@pytest.fixture
def marker(tmp_path, monkeypatch):
    """Provide a temporary marker file and point the hook at it via env var."""
    state_dir = tmp_path / "state"
    state_dir.mkdir()
    marker_path = state_dir / "active-skill"
    monkeypatch.setenv("VG_ACTIVE_SKILL_MARKER", str(marker_path))

    class M:
        path = marker_path
        def set(self, value, age_seconds=0):
            marker_path.write_text(value, encoding="utf-8")
            if age_seconds:
                ts = time.time() - age_seconds
                os.utime(marker_path, (ts, ts))
        def clear(self):
            if marker_path.exists():
                marker_path.unlink()
    return M()


def test_unrelated_path_is_allowed(run_hook, marker):
    marker.clear()
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": "Content.Shared/Foo.cs", "content": "ok",
    })
    assert decision is None


def test_ledger_blocked_without_marker(run_hook, marker):
    marker.clear()
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": LEDGER, "content": "x: 1",
    })
    assert decision == "deny"


def test_ledger_allowed_with_parity_marker(run_hook, marker):
    marker.set("parity")
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": LEDGER, "content": "x: 1",
    })
    assert decision is None


def test_ledger_allowed_with_pm_marker(run_hook, marker):
    marker.set("pm")
    rc, _, _, decision = run_hook(SCRIPT, "Edit", {
        "file_path": LEDGER, "old_string": "a", "new_string": "b", "replace_all": False,
    })
    assert decision is None


def test_ledger_blocked_with_other_marker(run_hook, marker):
    marker.set("spec")
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": LEDGER, "content": "x: 1",
    })
    assert decision == "deny"


def test_ledger_blocked_with_stale_marker(run_hook, marker):
    marker.set("parity", age_seconds=3 * 60 * 60)  # 3 hours old
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": LEDGER, "content": "x: 1",
    })
    assert decision == "deny"


def test_coverage_always_blocked_even_with_pm_marker(run_hook, marker):
    marker.set("pm")
    rc, _, _, decision = run_hook(SCRIPT, "Write", {
        "file_path": COVERAGE, "content": "blah",
    })
    assert decision == "deny"


def test_coverage_always_blocked_with_parity_marker(run_hook, marker):
    marker.set("parity")
    rc, _, _, decision = run_hook(SCRIPT, "Edit", {
        "file_path": COVERAGE, "old_string": "a", "new_string": "b", "replace_all": False,
    })
    assert decision == "deny"


def test_bash_command_referencing_ledger_blocked(run_hook, marker):
    marker.clear()
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "echo 'x: 1' >> docs/vg/parity/ledger.yml",
    })
    assert decision == "deny"


def test_bash_command_referencing_ledger_allowed_with_marker(run_hook, marker):
    marker.set("parity")
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "python Tools/_VG/parity_ledger.py --update docs/vg/parity/ledger.yml",
    })
    assert decision is None


def test_bash_unrelated_command_allowed(run_hook, marker):
    marker.clear()
    rc, _, _, decision = run_hook(SCRIPT, "Bash", {
        "command": "ls docs/vg/parity/",
    })
    assert decision is None
