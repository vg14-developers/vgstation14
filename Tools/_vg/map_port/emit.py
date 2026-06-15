"""Emit an SS14 grid map (`.yml`) from a parsed `.dmm` and resolved mappings.

Coordinate model
----------------
BYOND grid cells are 1-indexed `(x, y)` with y increasing north. We shift to a
0-indexed SS14 tile grid `(tx, ty) = (x - xmin, y - ymin)` so the map's
south-west corner sits at the origin. y stays up, so orientation is preserved.

Tile chunks
-----------
A chunk is 16x16 tiles. Each tile serializes (version 7) to **7 bytes**, in
y-outer / x-inner order:

    int32  yamlTileId   (little-endian; index into the `tilemap:` mapping)
    byte   flags
    byte   variant
    byte   rotationMirroring

This matches RobustToolbox's `MapChunkSerializer`. The `tilemap` maps integer
ids to tile prototype names; id 0 is always `Space` (the empty tile).

Entities
--------
Each resolved obj/mob atom (and wall-like turf) becomes an SS14 entity at its
tile center `pos = (tx + 0.5, ty + 0.5)`, parented to the grid. BYOND `dir` is
carried to a best-effort `rot`. Missing atoms are omitted (and logged by the
caller).
"""

from __future__ import annotations

import base64
import math
import struct

from dmm import ParsedMap
from resolve import Resolution

CHUNK = 16

# BYOND dir bitflags -> SS14 Transform rot (radians). SS14 sprites face south at
# rot 0; this is a best-effort cardinal carry-over.
_DIR_TO_ROT = {
    "2": 0.0,                      # SOUTH
    "1": math.pi,                  # NORTH
    "4": -math.pi / 2,             # EAST
    "8": math.pi / 2,             # WEST
}

# Components copied verbatim onto the grid entity so the map loads. Mirrors a
# real shuttle/grid map (Resources/Maps/Misc/terminal.yml).
_GRID_TAIL = """\
    - type: Broadphase
    - type: Physics
      bodyStatus: InAir
      angularDamping: 0.05
      linearDamping: 0.05
      fixedRotation: False
      bodyType: Dynamic
    - type: Fixtures
      fixtures: {}
    - type: OccluderTree
    - type: Gravity
      gravityShakeSound: !type:SoundPathSpecifier
        path: /Audio/Effects/alert.ogg
    - type: DecalGrid
      chunkCollection:
        version: 2
        nodes: []
    - type: SpreaderGrid
    - type: GridPathfinding"""

ENGINE_VERSION = "266.0.0"


def _floordiv(a: int, b: int) -> int:
    return a // b  # Python // is floor division (correct for negatives)


def _dir_rot(overrides: dict) -> float:
    return _DIR_TO_ROT.get(str(overrides.get("dir", "")).strip(), 0.0)


def build_grid_model(pmap: ParsedMap, resolutions: dict, z: int):
    """Turn the parsed map + resolutions into placement data.

    Returns (tiles, entities, stats):
      tiles: {(tx, ty): yaml_tile_id}
      entities: list of {proto, tx, ty, rot}
      stats: counts dict
    """
    cells = {(x, y): k for (x, y, zz), k in pmap.grid.items() if zz == z}
    if not cells:
        raise ValueError(f"no cells on z-level {z}")
    xmin = min(x for x, _ in cells)
    ymin = min(y for _, y in cells)

    # assign yaml tile ids; 0 is always Space
    tilemap: dict[str, int] = {"Space": 0}

    def tile_id(name: str) -> int:
        if name not in tilemap:
            tilemap[name] = max(tilemap.values()) + 1
        return tilemap[name]

    tiles: dict[tuple[int, int], int] = {}
    entities: list[dict] = []
    placed_entities = 0
    placed_tiles = 0
    skipped_missing = 0

    for (x, y), key in cells.items():
        tx, ty = x - xmin, y - ymin
        atoms = pmap.dictionary.get(key, [])
        turf_set = False
        for atom in atoms:
            res: Resolution | None = resolutions.get(atom.path)
            if res is None or not res.resolved:
                if res is not None and res.vg14_kind == "skip":
                    continue  # areas etc. — intentionally dropped
                skipped_missing += 1
                continue
            if res.vg14_kind == "tile":
                tiles[(tx, ty)] = tile_id(res.vg14_id)
                turf_set = True
                placed_tiles += 1
            elif res.vg14_kind == "wall":
                # wall sits on plating; the wall itself is an entity
                tiles.setdefault((tx, ty), tile_id("Plating"))
                entities.append({"proto": res.vg14_id, "tx": tx, "ty": ty,
                                 "rot": _dir_rot(atom.overrides)})
                placed_entities += 1
            elif res.vg14_kind == "entity":
                entities.append({"proto": res.vg14_id, "tx": tx, "ty": ty,
                                 "rot": _dir_rot(atom.overrides)})
                placed_entities += 1
        if not turf_set and (tx, ty) not in tiles:
            tiles[(tx, ty)] = 0  # space

    stats = {
        "placed_tiles": placed_tiles,
        "placed_entities": placed_entities,
        "skipped_missing": skipped_missing,
    }
    return tiles, tilemap, entities, stats


def _encode_chunks(tiles: dict[tuple[int, int], int]) -> dict[str, str]:
    """Group tiles into 16x16 chunks; base64-encode each (version 7)."""
    chunks: dict[tuple[int, int], dict[tuple[int, int], int]] = {}
    for (tx, ty), tid in tiles.items():
        cx, cy = _floordiv(tx, CHUNK), _floordiv(ty, CHUNK)
        lx, ly = tx - cx * CHUNK, ty - cy * CHUNK
        chunks.setdefault((cx, cy), {})[(lx, ly)] = tid

    out: dict[str, str] = {}
    for (cx, cy), local in chunks.items():
        if not any(v != 0 for v in local.values()):
            continue  # skip all-space chunks (matches engine's no-empty-chunk rule)
        buf = bytearray()
        for ly in range(CHUNK):
            for lx in range(CHUNK):
                tid = local.get((lx, ly), 0)
                buf += struct.pack("<i", tid)
                buf += bytes((0, 0, 0))  # flags, variant, rotationMirroring
        out[f"{cx},{cy}"] = base64.b64encode(bytes(buf)).decode("ascii")
    return out


def render_map(
    pmap: ParsedMap,
    resolutions: dict,
    z: int,
    name: str,
    header_comment: str = "",
) -> tuple[str, dict]:
    """Render the SS14 grid map YAML. Returns (yaml_text, stats)."""
    tiles, tilemap, entities, stats = build_grid_model(pmap, resolutions, z)
    chunk_b64 = _encode_chunks(tiles)

    grid_uid = 1
    next_uid = 2

    lines: list[str] = []
    if header_comment:
        for cl in header_comment.strip("\n").split("\n"):
            lines.append(f"# {cl}".rstrip())

    # ---- meta ----
    total_entities = 1 + len(entities)
    lines += [
        "meta:",
        "  format: 7",
        "  category: Grid",
        f"  engineVersion: {ENGINE_VERSION}",
        '  forkId: ""',
        '  forkVersion: ""',
        f"  entityCount: {total_entities}",
        "maps: []",
        "grids:",
        f"- {grid_uid}",
        "orphans:",
        f"- {grid_uid}",
        "nullspace: []",
    ]

    # ---- tilemap (id -> name) ----
    lines.append("tilemap:")
    for tname, tid in sorted(tilemap.items(), key=lambda kv: kv[1]):
        lines.append(f"  {tid}: {tname}")

    # ---- entities ----
    lines.append("entities:")
    # grid entity
    lines += [
        '- proto: ""',
        "  entities:",
        f"  - uid: {grid_uid}",
        "    components:",
        "    - type: MetaData",
        f"      name: {name}",
        "    - type: Transform",
        "      parent: invalid",
        "    - type: MapGrid",
        "      chunks:",
    ]
    for ind, b64 in sorted(chunk_b64.items()):
        lines += [
            f"        {ind}:",
            f"          ind: {ind}",
            f"          tiles: {b64}",
            "          version: 7",
        ]
    for tail in _GRID_TAIL.split("\n"):
        lines.append(tail)

    # placed entities, grouped by proto
    by_proto: dict[str, list[dict]] = {}
    for e in entities:
        by_proto.setdefault(e["proto"], []).append(e)
    for proto in sorted(by_proto):
        lines.append(f"- proto: {proto}")
        lines.append("  entities:")
        for e in by_proto[proto]:
            uid = next_uid
            next_uid += 1
            posx = e["tx"] + 0.5
            posy = e["ty"] + 0.5
            lines.append(f"  - uid: {uid}")
            lines.append("    components:")
            lines.append("    - type: Transform")
            if abs(e["rot"]) > 1e-9:
                lines.append(f"      rot: {e['rot']} rad")
            lines.append(f"      pos: {posx},{posy}")
            lines.append(f"      parent: {grid_uid}")

    return "\n".join(lines) + "\n", stats
