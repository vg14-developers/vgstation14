"""Index the set of valid vg14 prototype ids (entities and tiles).

SS14 entity/tile prototypes live in `Resources/Prototypes/**/*.yml` as YAML list
items::

    - type: entity
      id: Table
      parent: BaseStructure
      ...

    - type: tile
      id: FloorSteel
      ...

We can't safely `yaml.safe_load` these files (they use custom `!type:` tags), so
we scan line-by-line. A prototype's own `type:` and `id:` fields sit at the list
item's direct field level (two-space indent under a `- ` at column 0). Component
fields are nested deeper and are therefore ignored.

The index is cached to JSON so repeat runs are fast.
"""

from __future__ import annotations

import json
import pathlib
import re

_ITEM_RE = re.compile(r"^-\s+(.*)$")
_FIELD_TYPE_RE = re.compile(r"^  type:\s*(\S+)\s*$")
_FIELD_ID_RE = re.compile(r"^  id:\s*(\S+)\s*$")
_INLINE_TYPE_RE = re.compile(r"^type:\s*(\S+)")
_INLINE_ID_RE = re.compile(r"^id:\s*(\S+)")


def _scan_file(path: pathlib.Path, entities: set[str], tiles: set[str]) -> None:
    try:
        lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    except OSError:
        return

    cur_type: str | None = None
    cur_id: str | None = None

    def flush() -> None:
        nonlocal cur_type, cur_id
        if cur_id:
            if cur_type == "entity":
                entities.add(cur_id)
            elif cur_type == "tile":
                tiles.add(cur_id)
        cur_type = None
        cur_id = None

    for line in lines:
        item = _ITEM_RE.match(line)
        if item is not None:
            # new top-level list item
            flush()
            rest = item.group(1)
            mt = _INLINE_TYPE_RE.match(rest)
            if mt:
                cur_type = mt.group(1)
            mi = _INLINE_ID_RE.match(rest)
            if mi:
                cur_id = mi.group(1).strip('"')
            continue
        mt = _FIELD_TYPE_RE.match(line)
        if mt and cur_type is None:
            cur_type = mt.group(1)
            continue
        mi = _FIELD_ID_RE.match(line)
        if mi and cur_id is None:
            cur_id = mi.group(1).strip('"')
    flush()


def build_index(repo_root: pathlib.Path) -> dict:
    """Scan Resources/Prototypes and return {'entities': [...], 'tiles': [...]}."""
    proto_root = repo_root / "Resources" / "Prototypes"
    entities: set[str] = set()
    tiles: set[str] = set()
    for path in proto_root.rglob("*.yml"):
        _scan_file(path, entities, tiles)
    return {"entities": sorted(entities), "tiles": sorted(tiles)}


def _cache_path(repo_root: pathlib.Path) -> pathlib.Path:
    return repo_root / "Tools" / "_vg" / "map_port" / ".prototype_index.json"


def load_index(repo_root: pathlib.Path, refresh: bool = False) -> dict:
    cache = _cache_path(repo_root)
    if cache.exists() and not refresh:
        try:
            return json.loads(cache.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            pass
    index = build_index(repo_root)
    try:
        cache.write_text(json.dumps(index), encoding="utf-8")
    except OSError:
        pass
    return index


if __name__ == "__main__":
    import argparse

    ap = argparse.ArgumentParser(description="Build the vg14 prototype id index.")
    ap.add_argument("--repo-root", default=".", help="repo root (default: cwd)")
    ap.add_argument("--refresh", action="store_true", help="rebuild the cache")
    args = ap.parse_args()
    idx = load_index(pathlib.Path(args.repo_root).resolve(), refresh=args.refresh)
    print(f"entities: {len(idx['entities'])}  tiles: {len(idx['tiles'])}")
