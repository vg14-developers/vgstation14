"""Self-contained tests for the map_port package.

Run with plain Python (no pytest needed)::

    python Tools/_vg/map_port/tests/test_map_port.py

An optional end-to-end parse test runs against a real vg13 map if the vg13
source is locatable via $VG13_SRC or a sibling ../vgstation13 directory; it is
skipped (not failed) otherwise, so the suite is portable.
"""

from __future__ import annotations

import base64
import os
import pathlib
import struct
import sys

PKG = pathlib.Path(__file__).resolve().parents[1]
sys.path.insert(0, str(PKG))

import dmm  # noqa: E402
import emit  # noqa: E402
from resolve import HeuristicMatcher, Ledger, resolve_atoms  # noqa: E402


SAMPLE = '''\
"aa" = (
/turf/space,
/area)
"bb" = (
/obj/structure/table,
/turf/simulated/floor{icon_state = "white"},
/area/station)
"cc" = (
/obj/effect/decal/warning_stripes{
\ticon_state = "warning";
\ttag = "icon-warning (NORTH)"
\t},
/turf/simulated/floor/plating,
/area/station)
(1,1,1) = {"
aa
bb
"}
(2,1,1) = {"
cc
aa
"}
'''

_failures = []


def check(cond, msg):
    if cond:
        print(f"  ok: {msg}")
    else:
        print(f"  FAIL: {msg}")
        _failures.append(msg)


def test_parse_basic():
    print("test_parse_basic")
    pm = dmm.parse_dmm(SAMPLE)
    check(pm.key_len == 2, "key length detected as 2")
    check(pm.width == 2 and pm.height == 2, f"dims 2x2 (got {pm.width}x{pm.height})")
    # north-first ordering: first row of block (1,1,1) is the higher y
    check(pm.grid[(1, 2, 1)] == "aa", "(1,2,1) == aa (north-first row order)")
    check(pm.grid[(1, 1, 1)] == "bb", "(1,1,1) == bb")
    check(pm.grid[(2, 2, 1)] == "cc", "(2,2,1) == cc")
    atoms = pm.unique_atoms()
    check("/obj/structure/table" in atoms, "table atom present")
    check("/turf/simulated/floor/plating" in atoms, "plating turf present")
    check(dmm.atom_kind("/obj/structure/table") == "obj", "kind of table is obj")
    check(dmm.atom_kind("/turf/space") == "turf", "kind of turf/space is turf")
    check(dmm.atom_kind("/area/station") == "area", "kind of area is area")


def test_override_with_parens():
    print("test_override_with_parens")
    pm = dmm.parse_dmm(SAMPLE)
    cc = {a.path: a for a in pm.dictionary["cc"]}
    stripes = cc["/obj/effect/decal/warning_stripes"]
    check(stripes.overrides.get("icon_state") == "warning",
          "icon_state override parsed")
    check("NORTH" in stripes.overrides.get("tag", ""),
          "tag override with parens parsed without breaking atom split")
    check("/turf/simulated/floor/plating" in cc, "turf still split correctly")


def _decode_chunk(b64):
    raw = base64.b64decode(b64)
    tiles = {}
    i = 0
    for ly in range(16):
        for lx in range(16):
            tid = struct.unpack_from("<i", raw, i)[0]
            i += 7  # int32 + flags + variant + rot
            tiles[(lx, ly)] = tid
    return tiles


def test_chunk_encoding_roundtrip():
    print("test_chunk_encoding_roundtrip")
    tiles = {(0, 0): 89, (3, 1): 121, (15, 15): 7}
    chunks = emit._encode_chunks(tiles)
    check("0,0" in chunks, "chunk 0,0 produced")
    b64 = chunks["0,0"]
    check(b64.startswith("WQAAAAAA"),
          f"FloorSteel(89) encodes to WQAAAAAA... (got {b64[:8]})")
    decoded = _decode_chunk(b64)
    check(decoded[(0, 0)] == 89, "tile (0,0) round-trips to 89")
    check(decoded[(3, 1)] == 121, "tile (3,1) round-trips to 121")
    check(decoded[(15, 15)] == 7, "tile (15,15) round-trips to 7")
    check(len(base64.b64decode(b64)) == 16 * 16 * 7, "chunk is 1792 bytes")


def test_negative_chunk_partition():
    print("test_negative_chunk_partition")
    tiles = {(-1, -1): 89}
    chunks = emit._encode_chunks(tiles)
    check("-1,-1" in chunks, "tile (-1,-1) lands in chunk -1,-1")
    decoded = _decode_chunk(chunks["-1,-1"])
    check(decoded[(15, 15)] == 89, "tile (-1,-1) is local (15,15) of chunk -1,-1")


def test_resolution():
    print("test_resolution")
    index = {"entities": ["Table", "WallSolid"], "tiles": ["Space", "Plating"]}
    matcher = HeuristicMatcher(index)
    pm = dmm.parse_dmm(SAMPLE)
    # empty ledger
    led = Ledger(PKG / "tests" / ".nonexistent_ledger.tsv")
    res = resolve_atoms(pm.unique_atoms(), led, matcher)
    check(res["/obj/structure/table"].vg14_id == "Table",
          "table -> Table (entity)")
    check(res["/obj/structure/table"].vg14_kind == "entity", "table kind entity")
    check(res["/turf/space"].vg14_id == "Space", "turf/space -> Space tile")
    check(res["/area/station"].vg14_kind == "skip", "area -> skip")
    check(not res["/obj/effect/decal/warning_stripes"].resolved,
          "warning_stripes unresolved (missing)")


def test_render_map():
    print("test_render_map")
    index = {"entities": ["Table"], "tiles": ["Space", "Plating"]}
    matcher = HeuristicMatcher(index)
    pm = dmm.parse_dmm(SAMPLE)
    led = Ledger(PKG / "tests" / ".nonexistent_ledger.tsv")
    res = resolve_atoms(pm.unique_atoms(), led, matcher)
    yaml_text, stats = emit.render_map(pm, res, z=1, name="sample")
    check("meta:" in yaml_text and "tilemap:" in yaml_text, "has meta + tilemap")
    check("  0: Space" in yaml_text, "Space is tile id 0")
    check("- proto: Table" in yaml_text, "Table entity emitted")
    check("category: Grid" in yaml_text, "emitted as a Grid")
    check(stats["placed_entities"] >= 1, "at least one entity placed")
    # the Plating turf tile should appear in the tilemap
    check("Plating" in yaml_text, "Plating tile referenced")


def test_real_map_optional():
    print("test_real_map_optional (skips if vg13 source absent)")
    root = os.environ.get("VG13_SRC")
    candidates = []
    if root:
        candidates.append(pathlib.Path(root))
    candidates.append(PKG.parents[2].parent / "vgstation13")
    vg13 = next((c for c in candidates if (c / "maps").is_dir()), None)
    if vg13 is None:
        print("  skip: vg13 source not found")
        return
    salvage = vg13 / "maps" / "fixedvaults" / "salvage_shuttle.dmm"
    if not salvage.is_file():
        print("  skip: salvage_shuttle.dmm not found")
        return
    pm = dmm.parse_dmm_file(salvage)
    check(pm.width == 20 and pm.height == 15,
          f"salvage_shuttle is 20x15 (got {pm.width}x{pm.height})")
    atoms = pm.unique_atoms()
    check("/obj/structure/table" in atoms, "salvage has a table")
    check("/turf/space" in atoms, "salvage has space")
    check(any(p.startswith("/obj/machinery/door") for p in atoms),
          "salvage has a door machine")


def test_schema_validation_optional():
    print("test_schema_validation_optional (skips if yamale/schema absent)")
    try:
        import yaml
        import yamale
        from yamale.validators import DefaultValidators, Validator
    except ImportError:
        print("  skip: yamale not installed")
        return
    schema_path = PKG.parents[2] / "RobustToolbox" / "Schemas" / "mapfile.yml"
    if not schema_path.is_file():
        print("  skip: mapfile.yml schema not found (submodule not checked out)")
        return
    for L in (yaml.SafeLoader, getattr(yaml, "CSafeLoader", yaml.SafeLoader)):
        yaml.add_multi_constructor("!type:", lambda l, s, n: None, Loader=L)
        yaml.add_multi_constructor("", lambda l, s, n: None, Loader=L)

    class Component(Validator):
        tag = "comp"

        def _is_valid(self, value):
            return isinstance(value, dict) and "type" in value

    validators = DefaultValidators.copy()
    validators[Component.tag] = Component
    schema = yamale.make_schema(str(schema_path), validators=validators)

    index = {"entities": ["Table"], "tiles": ["Space", "Plating"]}
    pm = dmm.parse_dmm(SAMPLE)
    led = Ledger(PKG / "tests" / ".nonexistent_ledger.tsv")
    res = resolve_atoms(pm.unique_atoms(), led, HeuristicMatcher(index))
    yaml_text, _ = emit.render_map(pm, res, z=1, name="sample")
    tmp = PKG / "tests" / ".rendered_sample.yml"
    tmp.write_text(yaml_text, encoding="utf-8")
    try:
        data = yamale.make_data(str(tmp))
        yamale.validate(schema, data)
        check(True, "rendered map passes the SS14 map schema")
    except Exception as e:  # noqa: BLE001
        check(False, f"rendered map FAILED schema: {type(e).__name__}: {e}")
    finally:
        tmp.unlink(missing_ok=True)


def main():
    for fn in [
        test_parse_basic,
        test_override_with_parens,
        test_chunk_encoding_roundtrip,
        test_negative_chunk_partition,
        test_resolution,
        test_render_map,
        test_real_map_optional,
        test_schema_validation_optional,
    ]:
        fn()
    print()
    if _failures:
        print(f"FAILED ({len(_failures)}): " + "; ".join(_failures))
        return 1
    print("ALL TESTS PASSED")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
