#!/usr/bin/env python3
"""Regenerate docs/vg/parity/COVERAGE.md from the parity ledger.

Reads `docs/vg/parity/ledger.yml`, validates it against schema.json,
computes per-atom-class coverage metrics, and writes a single
human-readable COVERAGE.md with mermaid charts and tables.

Usage:
    python Tools/_VG/parity_charts.py            # regenerate in place
    python Tools/_VG/parity_charts.py --check    # exit 1 if regen would change anything

Dependencies: pyyaml, jsonschema. Installed by the CI workflow.
"""
from __future__ import annotations

import argparse
import datetime as dt
import sys
from dataclasses import dataclass, field
from pathlib import Path

from parity_ledger import ATOM_CLASSES, PARITY_DIR, REPO_ROOT, atom_class, load_ledger


OUTPUT_PATH = PARITY_DIR / "COVERAGE.md"

FRESH_DAYS = 30
AGING_DAYS = 90
PARTIAL_WEIGHT = 0.5

# Bucket label used for system rows (which have no /atom/ path).
SYSTEMS_BUCKET = "systems"


@dataclass
class BucketStats:
    name: str
    total: int = 0              # excludes wont_port
    complete: int = 0
    partial: int = 0
    missing: int = 0
    wont_port: int = 0
    top_gaps: list[tuple[str, int]] = field(default_factory=list)

    @property
    def coverage_pct(self) -> float:
        if self.total == 0:
            return 0.0
        numer = self.complete + PARTIAL_WEIGHT * self.partial
        return 100.0 * numer / self.total


def collect_stats(data: dict) -> list[BucketStats]:
    buckets: dict[str, BucketStats] = {
        name: BucketStats(name=name) for name in ATOM_CLASSES
    }
    buckets[SYSTEMS_BUCKET] = BucketStats(name=SYSTEMS_BUCKET)

    for sys_row in data.get("systems", []):
        b = buckets[SYSTEMS_BUCKET]
        s = sys_row["status"]
        if s == "wont_port":
            b.wont_port += 1
            continue
        b.total += 1
        if s == "complete":
            b.complete += 1
        elif s == "partial":
            b.partial += 1
        elif s == "missing":
            b.missing += 1

    for ent in data.get("entities", []):
        bucket = buckets[atom_class(ent["vg13_path"])]
        s = ent["status"]
        if s == "wont_port":
            bucket.wont_port += 1
            continue
        bucket.total += 1
        if s == "complete":
            bucket.complete += 1
        elif s == "partial":
            bucket.partial += 1
        elif s == "missing":
            bucket.missing += 1
        missing_behaviors = sum(
            1 for b in (ent.get("behaviors") or [])
            if b["status"] in {"missing", "partial"}
        )
        if s == "missing" and missing_behaviors == 0:
            missing_behaviors = 1
        if missing_behaviors > 0:
            bucket.top_gaps.append((ent["vg13_path"], missing_behaviors))

    for bucket in buckets.values():
        bucket.top_gaps.sort(key=lambda g: g[1], reverse=True)
        bucket.top_gaps = bucket.top_gaps[:5]

    return [
        buckets[name] for name in (*ATOM_CLASSES, SYSTEMS_BUCKET)
        if buckets[name].total + buckets[name].wont_port > 0
    ]


def ascii_bar(pct: float, width: int = 24) -> str:
    filled = round(width * pct / 100)
    return "█" * filled + "░" * (width - filled)


def render_mermaid_overall(buckets: list[BucketStats]) -> str:
    if not buckets:
        return "_Ledger is empty._\n"
    names = ", ".join(f'"{b.name}"' for b in buckets)
    bars = ", ".join(f"{b.coverage_pct:.0f}" for b in buckets)
    return (
        "```mermaid\n"
        "xychart-beta\n"
        '    title "Coverage % by atom class"\n'
        f"    x-axis [{names}]\n"
        '    y-axis "Coverage %" 0 --> 100\n'
        f"    bar [{bars}]\n"
        "```\n"
    )


def render_status_breakdown(buckets: list[BucketStats]) -> str:
    lines = [
        "| Class | Coverage | Complete | Partial | Missing | Won't port |",
        "|-------|---------:|---------:|--------:|--------:|-----------:|",
    ]
    for b in buckets:
        lines.append(
            f"| {b.name} | {b.coverage_pct:.0f}% | {b.complete} | {b.partial} | "
            f"{b.missing} | {b.wont_port} |"
        )
    return "\n".join(lines) + "\n"


def render_progress_bars(buckets: list[BucketStats]) -> str:
    if not buckets:
        return ""
    width = max(len(b.name) for b in buckets)
    lines = ["```"]
    for b in buckets:
        lines.append(
            f"{b.name.ljust(width)}  {ascii_bar(b.coverage_pct)}  "
            f"{b.coverage_pct:5.1f}%  ({b.complete}/{b.total})"
        )
    lines.append("```")
    return "\n".join(lines) + "\n"


def render_recency(last_scan: dt.date) -> str:
    days = (dt.date.today() - last_scan).days
    if days <= FRESH_DAYS:
        bucket = "🟢 fresh"
    elif days <= AGING_DAYS:
        bucket = "🟡 aging"
    else:
        bucket = "🔴 stale"
    return (
        f"Last `/parity` batch: **{last_scan.isoformat()}** ({days} day(s) ago, {bucket}). "
        f"Areas are fresh ≤{FRESH_DAYS}d, aging ≤{AGING_DAYS}d, stale beyond. "
        "A stale ledger is the signal to run `/parity` again.\n"
    )


def render_top_gaps(buckets: list[BucketStats], limit: int = 15) -> str:
    flat: list[tuple[str, str, int]] = []
    for b in buckets:
        for path, n in b.top_gaps:
            flat.append((b.name, path, n))
    flat.sort(key=lambda r: r[2], reverse=True)
    flat = flat[:limit]
    if not flat:
        return "_No entity-level gaps recorded._\n"
    lines = [
        "| Class | vg13 path | Missing behaviors |",
        "|-------|-----------|------------------:|",
    ]
    for cls, path, n in flat:
        lines.append(f"| {cls} | `{path}` | {n} |")
    return "\n".join(lines) + "\n"


def render_overall_summary(buckets: list[BucketStats]) -> str:
    if not buckets:
        return "_Ledger is empty._"
    total = sum(b.total for b in buckets)
    complete = sum(b.complete for b in buckets)
    partial = sum(b.partial for b in buckets)
    missing = sum(b.missing for b in buckets)
    wont = sum(b.wont_port for b in buckets)
    weighted = sum(b.complete + PARTIAL_WEIGHT * b.partial for b in buckets)
    overall = 100.0 * weighted / total if total else 0.0
    return (
        f"**Overall coverage:** {overall:.1f}% across {total} tracked rows — "
        f"{complete} complete, {partial} partial, {missing} missing, {wont} won't-port."
    )


def render(data: dict) -> str:
    last_scan = dt.date.fromisoformat(data["last_scan"])
    buckets = collect_stats(data)

    today = dt.date.today().isoformat()
    parts: list[str] = [
        "# Parity coverage",
        "",
        f"_Last regenerated **{today}** by `Tools/_VG/parity_charts.py`. "
        "Do not edit by hand; the post-merge CI job rewrites this file._",
        "",
        "## Overall",
        "",
        render_overall_summary(buckets),
        "",
        render_mermaid_overall(buckets),
        "",
        render_progress_bars(buckets),
        "",
        "## Status breakdown",
        "",
        render_status_breakdown(buckets),
        "",
        "## Recency",
        "",
        render_recency(last_scan),
        "",
        "## Top gaps",
        "",
        "Entities with the most missing or partial behaviors — useful as PR-sized starting points.",
        "",
        render_top_gaps(buckets),
    ]
    return "\n".join(parts).rstrip() + "\n"


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true", help="Exit 1 if COVERAGE.md would change.")
    args = ap.parse_args()

    data = load_ledger()
    rendered = render(data)

    if args.check:
        existing = OUTPUT_PATH.read_text(encoding="utf-8") if OUTPUT_PATH.exists() else ""
        if existing != rendered:
            print(
                f"COVERAGE.md is out of date. Run: python {Path(__file__).relative_to(REPO_ROOT)}",
                file=sys.stderr,
            )
            return 1
        return 0

    OUTPUT_PATH.write_text(rendered, encoding="utf-8")
    print(f"Wrote {OUTPUT_PATH.relative_to(REPO_ROOT)}.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
