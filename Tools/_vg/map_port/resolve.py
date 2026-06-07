"""Resolve vg13 atom type paths to vg14 prototype ids.

Resolution tiers (in order; first hit wins):

1. **Ledger** — `mapping.tsv`, a persistent, human-auditable table that grows
   across runs. This is the authoritative source for confirmed mappings.
2. **Heuristic** — normalized name matching of the path's meaningful trailing
   segments against the vg14 id index (e.g. `/obj/structure/table/reinforced`
   -> `TableReinforced`). Turfs route to tile ids (floor/space) or wall
   entities; objs/mobs route to entity ids.

Anything unresolved is reported as **missing** by the caller, which then fans
out semantic matching and/or asks the human whether to continue without it.

The semantic tier (reading the vg13 def and choosing the closest vg14 proto via
the ss13 MCP) is driven by the orchestrator agent, not this module; new
confirmed mappings get appended to the ledger so they resolve instantly next
time.
"""

from __future__ import annotations

import csv
import pathlib
import re
from dataclasses import dataclass

from dmm import Atom, atom_kind

# path segments that are organizational, not semantic — dropped when forming
# candidate names.
_FILLER = {
    "obj",
    "turf",
    "mob",
    "area",
    "structure",
    "structures",
    "simulated",
    "item",
    "items",
    "machinery",
    "effect",
    "effects",
    "device",
    "weapon",
    "reagent_containers",
}

# vg13 turf leaf names that are floors (-> tile id) vs walls (-> wall entity).
_WALL_HINT = re.compile(r"wall|grille|window|girder", re.IGNORECASE)
_SPACE_HINT = re.compile(r"(^|/)space($|/)|/turf/space", re.IGNORECASE)


def normalize(s: str) -> str:
    return re.sub(r"[^a-z0-9]", "", s.lower())


@dataclass
class Resolution:
    vg13_path: str
    kind: str  # turf|obj|mob|area
    vg14_kind: str  # tile|entity|wall|skip|missing
    vg14_id: str | None
    confidence: str  # high|medium|low|none
    source: str  # ledger|heuristic|semantic|human|none
    notes: str = ""

    @property
    def resolved(self) -> bool:
        return self.vg14_kind not in ("missing",) and self.vg14_id is not None


class Ledger:
    """The persistent atom -> vg14 mapping table (`mapping.tsv`)."""

    COLUMNS = [
        "vg13_type_path",
        "kind",
        "vg14_kind",
        "vg14_id",
        "confidence",
        "source",
        "notes",
    ]

    def __init__(self, path: pathlib.Path):
        self.path = path
        self.rows: dict[str, dict] = {}
        if path.exists():
            with path.open(encoding="utf-8", newline="") as fh:
                for row in csv.DictReader(fh, delimiter="\t"):
                    key = row.get("vg13_type_path", "").strip()
                    if key:
                        self.rows[key] = row

    def get(self, path: str) -> Resolution | None:
        row = self.rows.get(path)
        if not row:
            return None
        vg14_id = (row.get("vg14_id") or "").strip() or None
        vg14_kind = (row.get("vg14_kind") or "").strip() or "missing"
        return Resolution(
            vg13_path=path,
            kind=(row.get("kind") or atom_kind(path)),
            vg14_kind=vg14_kind,
            vg14_id=vg14_id,
            confidence=(row.get("confidence") or "high"),
            source="ledger",
            notes=(row.get("notes") or ""),
        )

    def upsert(self, res: Resolution) -> None:
        self.rows[res.vg13_path] = {
            "vg13_type_path": res.vg13_path,
            "kind": res.kind,
            "vg14_kind": res.vg14_kind,
            "vg14_id": res.vg14_id or "",
            "confidence": res.confidence,
            "source": res.source,
            "notes": res.notes,
        }

    def save(self) -> None:
        with self.path.open("w", encoding="utf-8", newline="") as fh:
            writer = csv.DictWriter(fh, fieldnames=self.COLUMNS, delimiter="\t")
            writer.writeheader()
            for key in sorted(self.rows):
                writer.writerow(self.rows[key])


class HeuristicMatcher:
    def __init__(self, index: dict):
        self.entities = {normalize(i): i for i in index["entities"]}
        self.tiles = {normalize(i): i for i in index["tiles"]}

    def _candidates(self, path: str) -> list[str]:
        segs = [s for s in path.split("/") if s and s not in _FILLER]
        cands: list[str] = []
        # trailing-segment combos, longest first (table/reinforced ->
        # tablereinforced, then reinforced)
        for length in range(len(segs), 0, -1):
            cands.append(normalize("".join(segs[-length:])))
        # also the meaningful leaf alone
        if segs:
            cands.append(normalize(segs[-1]))
        # de-dup preserving order
        seen: set[str] = set()
        out = []
        for c in cands:
            if c and c not in seen:
                seen.add(c)
                out.append(c)
        return out

    def match(self, atom: Atom) -> Resolution:
        path = atom.path
        kind = atom_kind(path)

        if kind == "area":
            # SS14 has no /area atom model; reported separately, not "missing".
            return Resolution(path, kind, "skip", None, "none", "heuristic",
                              "areas have no direct SS14 atom equivalent")

        if kind == "turf":
            if _SPACE_HINT.search(path):
                return Resolution(path, kind, "tile", "Space", "high", "heuristic",
                                  "space turf")
            if _WALL_HINT.search(path):
                # wall/window/grille -> entity
                for c in self._candidates(path):
                    if c in self.entities:
                        return Resolution(path, kind, "wall", self.entities[c],
                                          "medium", "heuristic", "wall-like turf")
                return Resolution(path, kind, "missing", None, "none", "heuristic",
                                  "wall-like turf, no entity match")
            # floor turf -> tile
            for c in self._candidates(path):
                if c in self.tiles:
                    return Resolution(path, kind, "tile", self.tiles[c], "medium",
                                      "heuristic", "floor turf")
            return Resolution(path, kind, "missing", None, "none", "heuristic",
                              "floor turf, no tile match")

        # obj / mob -> entity
        for c in self._candidates(path):
            if c in self.entities:
                conf = "high" if c == self._candidates(path)[0] else "medium"
                return Resolution(path, kind, "entity", self.entities[c], conf,
                                  "heuristic", "")
        return Resolution(path, kind, "missing", None, "none", "heuristic",
                          "no entity match")


def resolve_atoms(
    atoms: dict[str, Atom], ledger: Ledger, matcher: HeuristicMatcher
) -> dict[str, Resolution]:
    out: dict[str, Resolution] = {}
    for path, atom in atoms.items():
        led = ledger.get(path)
        if led is not None:
            out[path] = led
            continue
        out[path] = matcher.match(atom)
    return out
