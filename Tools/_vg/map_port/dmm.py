"""Parser for BYOND/SS13 `.dmm` map files (standard and TGM variants).

A `.dmm` has two sections:

1. A *key dictionary* mapping short string keys to an ordered list of atoms::

       "aa" = (
       /obj/structure/table,
       /turf/simulated/floor{icon_state = "white"},
       /area/shuttle/salvage/start)

   Each atom is a BYOND type path under /turf, /obj, /mob, or /area, with an
   optional `{var = value; ...}` initial-override block. Note that override
   *values* may themselves contain parentheses inside quoted strings
   (e.g. `tag = "icon-warning (NORTH)"`), so the body must be scanned with a
   quote- and paren-aware tokenizer, not a naive regex.

2. A *grid body* of one or more blocks::

       (1,1,1) = {"
       aa
       bb
       "}

   The block coordinate `(x, y, z)` is the minimum (south-west) corner. Text
   rows are listed north-first (the first row is the highest y). Each row is a
   concatenation of fixed-length keys (length == the dictionary key length):
   TGM files have one key per row (a column per block); standard files pack a
   whole row of keys per line.

The public entry point is :func:`parse_dmm`.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

ATOM_ROOTS = ("turf", "obj", "mob", "area")


def atom_kind(path: str) -> str:
    """Return turf|obj|mob|area for a type path, or 'unknown'."""
    parts = [p for p in path.split("/") if p]
    if parts and parts[0] in ATOM_ROOTS:
        return parts[0]
    return "unknown"


@dataclass
class Atom:
    path: str
    overrides: dict[str, str] = field(default_factory=dict)

    @property
    def kind(self) -> str:
        return atom_kind(self.path)


@dataclass
class ParsedMap:
    key_len: int
    dictionary: dict[str, list[Atom]]
    # grid: (x, y, z) -> key
    grid: dict[tuple[int, int, int], str]
    width: int
    height: int
    z_levels: list[int]

    def used_keys(self) -> set[str]:
        return set(self.grid.values())

    def unique_atoms(self, z: int | None = None) -> dict[str, Atom]:
        """Distinct atoms actually placed on the grid.

        Keyed by type path; the stored :class:`Atom` is a representative
        instance (overrides from the first occurrence). If *z* is given, only
        atoms on that z-level are considered.
        """
        keys = set()
        for (x, y, zz), key in self.grid.items():
            if z is None or zz == z:
                keys.add(key)
        out: dict[str, Atom] = {}
        for key in keys:
            for atom in self.dictionary.get(key, []):
                out.setdefault(atom.path, atom)
        return out


def _split_top_level(body: str) -> list[str]:
    """Split a dictionary entry body on commas at paren/brace depth 0.

    Commas inside `{...}` override blocks and inside double-quoted strings are
    ignored.
    """
    parts: list[str] = []
    depth = 0
    in_str = False
    cur: list[str] = []
    for ch in body:
        if in_str:
            cur.append(ch)
            if ch == '"':
                in_str = False
            continue
        if ch == '"':
            in_str = True
            cur.append(ch)
        elif ch in "{(":
            depth += 1
            cur.append(ch)
        elif ch in "})":
            depth -= 1
            cur.append(ch)
        elif ch == "," and depth == 0:
            parts.append("".join(cur))
            cur = []
        else:
            cur.append(ch)
    if cur:
        parts.append("".join(cur))
    return [p.strip() for p in parts if p.strip()]


def _parse_overrides(blk: str) -> dict[str, str]:
    """Parse a `var = value; var2 = value2` override block (best effort)."""
    out: dict[str, str] = {}
    # split on ';' at top level (values may contain quoted ';' rarely)
    fields: list[str] = []
    depth = 0
    in_str = False
    cur: list[str] = []
    for ch in blk:
        if in_str:
            cur.append(ch)
            if ch == '"':
                in_str = False
            continue
        if ch == '"':
            in_str = True
            cur.append(ch)
        elif ch in "{(":
            depth += 1
            cur.append(ch)
        elif ch in "})":
            depth -= 1
            cur.append(ch)
        elif ch == ";" and depth == 0:
            fields.append("".join(cur))
            cur = []
        else:
            cur.append(ch)
    if cur:
        fields.append("".join(cur))
    for f in fields:
        if "=" not in f:
            continue
        name, _, value = f.partition("=")
        name = name.strip()
        value = value.strip().strip('"')
        if name:
            out[name] = value
    return out


def _parse_atom(token: str) -> Atom:
    token = token.strip()
    if "{" in token:
        path = token[: token.index("{")].strip()
        blk = token[token.index("{") + 1 : token.rindex("}")]
        return Atom(path=path, overrides=_parse_overrides(blk))
    return Atom(path=token)


def _grid_start(text: str) -> int:
    """Index of the first grid block `(x,y,z) = {"`."""
    m = re.search(r'^\(\d+,\d+,\d+\)\s*=\s*\{"', text, re.MULTILINE)
    if not m:
        raise ValueError("no grid block found (not a valid .dmm map?)")
    return m.start()


def _parse_dictionary(dict_text: str) -> dict[str, list[Atom]]:
    d: dict[str, list[Atom]] = {}
    i = 0
    n = len(dict_text)
    entry_re = re.compile(r'"([^"\r\n]+)"\s*=\s*\(')
    while True:
        m = entry_re.search(dict_text, i)
        if not m:
            break
        key = m.group(1)
        j = m.end()  # just after '('
        depth = 1
        in_str = False
        buf: list[str] = []
        while j < n and depth > 0:
            ch = dict_text[j]
            if in_str:
                buf.append(ch)
                if ch == '"':
                    in_str = False
            elif ch == '"':
                in_str = True
                buf.append(ch)
            elif ch == "(":
                depth += 1
                buf.append(ch)
            elif ch == ")":
                depth -= 1
                if depth == 0:
                    j += 1
                    break
                buf.append(ch)
            else:
                buf.append(ch)
            j += 1
        body = "".join(buf)
        d[key] = [_parse_atom(t) for t in _split_top_level(body)]
        i = j
    return d


def _parse_grid(grid_text: str, key_len: int) -> dict[tuple[int, int, int], str]:
    grid: dict[tuple[int, int, int], str] = {}
    block_re = re.compile(r'\((\d+),(\d+),(\d+)\)\s*=\s*\{"(.*?)"\}', re.DOTALL)
    for m in block_re.finditer(grid_text):
        x0, y0, z0 = int(m.group(1)), int(m.group(2)), int(m.group(3))
        body = m.group(4)
        rows = [r for r in body.split("\n") if r.strip("\r") != ""]
        rows = [r.rstrip("\r") for r in rows]
        n = len(rows)
        for ri, row in enumerate(rows):
            # north-first: first row is the highest y
            y = y0 + (n - 1 - ri)
            if len(row) % key_len != 0:
                raise ValueError(
                    f"grid row width {len(row)} not a multiple of key length "
                    f"{key_len} in block ({x0},{y0},{z0})"
                )
            for ci in range(0, len(row), key_len):
                key = row[ci : ci + key_len]
                x = x0 + ci // key_len
                grid[(x, y, z0)] = key
    return grid


def parse_dmm(text: str) -> ParsedMap:
    """Parse `.dmm` *text* into a :class:`ParsedMap`."""
    gs = _grid_start(text)
    dict_text = text[:gs]
    grid_text = text[gs:]

    dictionary = _parse_dictionary(dict_text)
    if not dictionary:
        raise ValueError("empty key dictionary (not a valid .dmm map?)")

    key_lens = {len(k) for k in dictionary}
    if len(key_lens) != 1:
        raise ValueError(f"inconsistent key lengths in dictionary: {sorted(key_lens)}")
    key_len = key_lens.pop()

    grid = _parse_grid(grid_text, key_len)
    if not grid:
        raise ValueError("grid section parsed to zero cells")

    xs = [c[0] for c in grid]
    ys = [c[1] for c in grid]
    zs = sorted({c[2] for c in grid})
    return ParsedMap(
        key_len=key_len,
        dictionary=dictionary,
        grid=grid,
        width=max(xs) - min(xs) + 1,
        height=max(ys) - min(ys) + 1,
        z_levels=zs,
    )


def parse_dmm_file(path) -> ParsedMap:
    import pathlib

    return parse_dmm(pathlib.Path(path).read_text(encoding="utf-8", errors="replace"))
