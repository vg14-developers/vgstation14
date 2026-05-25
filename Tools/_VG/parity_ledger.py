"""Shared ledger-loading helpers for the parity tooling.

`parity_charts.py` and `parity_project_sync.py` both read
`docs/vg/parity/ledger.yml`, both validate it against `schema.json`, and
both need the wont_port-reason rule. Centralising it here keeps the two
scripts honest about what a "valid ledger row" looks like.
"""
from __future__ import annotations

import datetime as dt
import json
from pathlib import Path

import yaml
from jsonschema import Draft202012Validator


REPO_ROOT = Path(__file__).resolve().parents[2]
PARITY_DIR = REPO_ROOT / "docs" / "vg" / "parity"
SCHEMA_PATH = PARITY_DIR / "schema.json"
LEDGER_PATH = PARITY_DIR / "ledger.yml"


def load_schema() -> Draft202012Validator:
    with SCHEMA_PATH.open("r", encoding="utf-8") as f:
        return Draft202012Validator(json.load(f))


def _normalize_for_schema(value):
    """PyYAML returns dates as datetime.date; the schema expects ISO strings."""
    if isinstance(value, dt.date):
        return value.isoformat()
    if isinstance(value, dict):
        return {k: _normalize_for_schema(v) for k, v in value.items()}
    if isinstance(value, list):
        return [_normalize_for_schema(v) for v in value]
    return value


def load_ledger() -> dict:
    """Load and validate the single parity ledger file."""
    if not LEDGER_PATH.exists():
        raise SystemExit(f"Ledger not found at {LEDGER_PATH.relative_to(REPO_ROOT)}.")

    with LEDGER_PATH.open("r", encoding="utf-8") as f:
        data = yaml.safe_load(f)
    data = _normalize_for_schema(data)

    validator = load_schema()
    errors = sorted(validator.iter_errors(data), key=lambda e: e.path)
    if errors:
        msgs = "\n".join(
            f"  - {'/'.join(str(p) for p in e.path) or '<root>'}: {e.message}"
            for e in errors
        )
        raise SystemExit(f"{LEDGER_PATH.name} failed schema validation:\n{msgs}")

    for row in data.get("entities", []) + data.get("systems", []):
        if row.get("status") == "wont_port" and not row.get("notes", "").strip():
            ident = row.get("vg13_path") or row.get("id")
            raise SystemExit(
                f"{LEDGER_PATH.name}: row {ident!r} is wont_port but has no notes; explain the decision."
            )
    return data


# --- Atom-class bucketing -------------------------------------------------

# Order is the canonical display order in COVERAGE.md and the Project board.
ATOM_CLASSES = ("area", "turf", "obj", "mob", "atom", "other")


def atom_class(vg13_path: str) -> str:
    """Return the top-level branch of a vg13 atom path (obj/mob/turf/area/...)."""
    if not vg13_path.startswith("/"):
        return "other"
    first = vg13_path.split("/", 2)[1] if "/" in vg13_path[1:] else vg13_path[1:]
    if first in ATOM_CLASSES:
        return first
    return "other"
