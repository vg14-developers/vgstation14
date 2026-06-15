"""vg13 -> vg14 map conversion CLI.

Two phases so the verification gate can pause for a human:

    convert.py <map.dmm> --phase analyze
        Parse the .dmm, resolve every unique atom against the ledger + heuristics,
        and write a report (stdout + <out>.report.json) listing resolved atoms and
        MISSING atoms (no vg14 equivalent). Never writes a map. Exit code 0; the
        report's "missing" count drives the orchestrator's approve/halt decision.

    convert.py <map.dmm> --phase emit [--allow-missing]
        Re-resolve and write the SS14 grid map to Resources/Maps/_vg/<name>.yml
        plus a <name>.missing.md sidecar. Refuses to run when atoms are missing
        unless --allow-missing is given (the orchestrator passes it only after the
        human approves "continue without the missing atoms").

The vg13 source root is taken from --vg13-root, else $VG13_SRC, else a sibling
`vgstation13` directory. No machine-specific paths are baked in.
"""

from __future__ import annotations

import argparse
import json
import os
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from dmm import parse_dmm_file  # noqa: E402
from prototypes import load_index  # noqa: E402
from resolve import HeuristicMatcher, Ledger, resolve_atoms  # noqa: E402
from emit import render_map  # noqa: E402


def find_vg13_root(arg: str | None) -> pathlib.Path:
    candidates = []
    if arg:
        candidates.append(pathlib.Path(arg))
    if os.environ.get("VG13_SRC"):
        candidates.append(pathlib.Path(os.environ["VG13_SRC"]))
    # sibling of the vg14 repo root
    repo_root = pathlib.Path(__file__).resolve().parents[3]
    candidates.append(repo_root.parent / "vgstation13")
    for c in candidates:
        if c and (c / "maps").is_dir():
            return c
    raise SystemExit(
        "could not locate the vg13 source root (looked at --vg13-root, "
        "$VG13_SRC, and ../vgstation13). Pass --vg13-root explicitly."
    )


def find_map(vg13_root: pathlib.Path, name: str) -> pathlib.Path:
    p = pathlib.Path(name)
    if p.is_file():
        return p
    maps = vg13_root / "maps"
    direct = maps / name
    if direct.is_file():
        return direct
    matches = list(maps.rglob(name if name.endswith(".dmm") else name + ".dmm"))
    if len(matches) == 1:
        return matches[0]
    if not matches:
        raise SystemExit(f"map '{name}' not found under {maps}")
    raise SystemExit(
        f"map '{name}' is ambiguous ({len(matches)} matches): "
        + ", ".join(str(m.relative_to(maps)) for m in matches[:10])
    )


def pick_z(pmap, requested: int | None) -> int:
    if requested is not None:
        return requested
    return min(pmap.z_levels)  # primary z-level


def write_missing_md(path: pathlib.Path, map_name: str, z: int, missing, skipped):
    """Write a human-readable, review-ready dump of the missing atoms."""
    lines = [f"# Missing atoms — {map_name} (z={z})", ""]
    lines.append(
        f"{len(missing)} unique atom types have no vg14 equivalent. "
        f"{len(skipped)} areas/skipped (no SS14 atom model) are listed at the end."
    )
    lines.append("")
    lines.append(
        "Review workflow: confirm a mapping by adding a row to "
        "`Tools/_vg/map_port/mapping.tsv` "
        "(`vg13_type_path<TAB>kind<TAB>vg14_kind<TAB>vg14_id<TAB>confidence<TAB>"
        "human<TAB>notes`); re-run `--phase analyze` and it moves to resolved."
    )
    lines.append("")

    by_kind: dict[str, list] = {}
    for r in missing:
        by_kind.setdefault(r.kind, []).append(r)

    for kind in sorted(by_kind):
        items = by_kind[kind]
        lines.append(f"## {kind} ({len(items)})")
        lines.append("")
        if kind == "obj":
            # sub-group obj by category (second path segment)
            by_cat: dict[str, list] = {}
            for r in items:
                segs = [s for s in r.vg13_path.split("/") if s]
                cat = segs[1] if len(segs) > 1 else segs[0]
                by_cat.setdefault(cat, []).append(r)
            for cat in sorted(by_cat):
                lines.append(f"### /obj/{cat} ({len(by_cat[cat])})")
                for r in sorted(by_cat[cat], key=lambda r: r.vg13_path):
                    lines.append(f"- `{r.vg13_path}`")
                lines.append("")
        else:
            for r in sorted(items, key=lambda r: r.vg13_path):
                lines.append(f"- `{r.vg13_path}`")
            lines.append("")

    if skipped:
        lines.append(f"## areas / skipped ({len(skipped)})")
        lines.append("")
        for r in sorted(skipped, key=lambda r: r.vg13_path):
            lines.append(f"- `{r.vg13_path}` — {r.notes}")
        lines.append("")

    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def classify(resolutions: dict):
    resolved, missing, skipped = [], [], []
    for path, res in sorted(resolutions.items()):
        if res.vg14_kind == "skip":
            skipped.append(res)
        elif res.resolved:
            resolved.append(res)
        else:
            missing.append(res)
    return resolved, missing, skipped


def main() -> int:
    ap = argparse.ArgumentParser(description="Convert a vg13 .dmm map to SS14.")
    ap.add_argument("map", help="vg13 map filename (e.g. tgstation.dmm)")
    ap.add_argument("--phase", choices=["analyze", "emit"], default="analyze")
    ap.add_argument("--allow-missing", action="store_true",
                    help="emit even though some atoms have no vg14 equivalent")
    ap.add_argument("--vg13-root", default=None)
    ap.add_argument("--repo-root", default=None, help="vg14 repo root (default: auto)")
    ap.add_argument("--z", type=int, default=None, help="z-level to convert")
    ap.add_argument("--out", default=None, help="output map path (emit phase)")
    ap.add_argument("--reports-dir", default=None,
                    help="where the .report.json / .missing.md go "
                         "(default: Tools/_vg/map_port/reports/; never under "
                         "Resources/Maps, which is map-schema-validated)")
    ap.add_argument("--refresh-index", action="store_true")
    args = ap.parse_args()

    repo_root = (pathlib.Path(args.repo_root).resolve() if args.repo_root
                 else pathlib.Path(__file__).resolve().parents[3])
    vg13_root = find_vg13_root(args.vg13_root)
    map_path = find_map(vg13_root, args.map)
    map_stem = map_path.stem

    pmap = parse_dmm_file(map_path)
    z = pick_z(pmap, args.z)

    index = load_index(repo_root, refresh=args.refresh_index)
    ledger_path = pathlib.Path(__file__).resolve().parent / "mapping.tsv"
    ledger = Ledger(ledger_path)
    matcher = HeuristicMatcher(index)

    atoms = pmap.unique_atoms(z=z)
    resolutions = resolve_atoms(atoms, ledger, matcher)
    resolved, missing, skipped = classify(resolutions)

    out_dir = pathlib.Path(args.out).parent if args.out else (
        repo_root / "Resources" / "Maps" / "_vg")
    # Reports/sidecars must NOT live under Resources/Maps — the map schema CI
    # validator globs `.*Resources/Maps/.*` and would try to parse them as maps.
    reports_dir = (pathlib.Path(args.reports_dir) if args.reports_dir
                   else pathlib.Path(__file__).resolve().parent / "reports")
    report_path = reports_dir / f"{map_stem}.report.json"

    print(f"map: {map_path.name}  ({pmap.width}x{pmap.height}, "
          f"z-levels {pmap.z_levels}, converting z={z})")
    print(f"unique atoms (z={z}): {len(atoms)}")
    print(f"  resolved: {len(resolved)}   missing: {len(missing)}   "
          f"areas/skipped: {len(skipped)}")

    if args.phase == "analyze":
        reports_dir.mkdir(parents=True, exist_ok=True)
        report = {
            "map": map_path.name,
            "z": z,
            "counts": {
                "unique_atoms": len(atoms),
                "resolved": len(resolved),
                "missing": len(missing),
                "skipped": len(skipped),
            },
            "missing": [
                {"path": r.vg13_path, "kind": r.kind, "notes": r.notes}
                for r in missing
            ],
            "resolved": [
                {"path": r.vg13_path, "kind": r.kind, "vg14_kind": r.vg14_kind,
                 "vg14_id": r.vg14_id, "confidence": r.confidence,
                 "source": r.source}
                for r in resolved
            ],
            "skipped": [{"path": r.vg13_path, "notes": r.notes} for r in skipped],
        }
        report_path.write_text(json.dumps(report, indent=2), encoding="utf-8")
        missing_md = reports_dir / f"{map_stem}.missing.md"
        write_missing_md(missing_md, map_path.name, z, missing, skipped)
        print(f"\nreport written: {report_path}")
        print(f"reviewable missing-atom dump: {missing_md}")
        if missing:
            print(f"\n=== {len(missing)} MISSING ATOMS (no vg14 equivalent) ===")
            by_kind: dict[str, list[str]] = {}
            for r in missing:
                by_kind.setdefault(r.kind, []).append(r.vg13_path)
            for kind in sorted(by_kind):
                print(f"\n[{kind}] {len(by_kind[kind])}")
                for p in sorted(by_kind[kind]):
                    print(f"  {p}")
        return 0

    # ---- emit phase ----
    if missing and not args.allow_missing:
        print(f"\nREFUSING to emit: {len(missing)} atoms have no vg14 equivalent.\n"
              "Re-run with --allow-missing to emit anyway (missing atoms omitted).",
              file=sys.stderr)
        return 2

    out_path = (pathlib.Path(args.out) if args.out
                else out_dir / f"{map_stem}.yml")
    out_dir.mkdir(parents=True, exist_ok=True)
    reports_dir.mkdir(parents=True, exist_ok=True)

    header = (f"Converted from vg13 {map_path.name} by Tools/_vg/map_port.\n"
              f"{len(resolved)} atom types mapped; {len(missing)} omitted "
              f"(no vg14 equivalent); {len(skipped)} areas/skipped.")
    yaml_text, stats = render_map(pmap, resolutions, z, map_stem, header)
    out_path.write_text(yaml_text, encoding="utf-8")

    # missing sidecar (kept out of Resources/Maps so the schema validator
    # doesn't try to parse it as a map)
    sidecar = reports_dir / f"{map_stem}.missing.md"
    ml = [f"# Atoms omitted from {out_path.name}", ""]
    ml.append(f"Converted from vg13 `{map_path.name}` (z={z}).")
    ml.append(f"{len(missing)} atom types had no vg14 equivalent and were omitted:")
    ml.append("")
    for r in sorted(missing, key=lambda r: (r.kind, r.vg13_path)):
        ml.append(f"- `{r.vg13_path}` ({r.kind}) — {r.notes}")
    sidecar.write_text("\n".join(ml) + "\n", encoding="utf-8")

    # grow the ledger with this run's heuristic hits (auditable, source-tagged)
    for r in resolved:
        if r.source != "ledger":
            ledger.upsert(r)
    ledger.save()

    print(f"\nemitted: {out_path}")
    print(f"  tiles placed: {stats['placed_tiles']}  "
          f"entities placed: {stats['placed_entities']}  "
          f"atom-instances skipped (missing): {stats['skipped_missing']}")
    print(f"  missing sidecar: {sidecar}")
    print(f"  ledger updated: {ledger_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
