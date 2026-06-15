#!/usr/bin/env python
"""Regression tests for the vg13->vg14 icon transfer tool (Tools/_vg/icon_port).

Covers the two sub-cases that issue #228 resolved:

  (a) dirs>1 AND frames>1 cell interleaving. The DMI sheet stores a state's cells
      FRAME-MAJOR (linear k = frame*dirs + dir), but RobustToolbox's RSI order is
      DIRECTION-MAJOR (j = dir*frames + frame), so the two differ by a transpose
      whenever dirs>1 AND frames>1. dmi_cells_to_rsi_order applies that transpose.
      Verified byte-equal to the canonical `convert_dmi` renderer (vg13_sha
      8f05182163946c4133aa829e5e4ea96c1abc3d37) on three states:
      icons/effects/effects.dmi[mustard] (4x4), .../blood.dmi[hitsplatter1]
      (4x11, all cells distinct), and .../effects.dmi[extinguish] (8x4). Here we
      lock the transpose contract hermetically with synthetic sheets.

  (b) animated DMI `delay` (deciseconds) -> RSI `delays` (seconds): the unit
      conversion is /10. Confirmed first-hand: converting effects.dmi[mustard]
      (DMI delay [2,2,2,2]) via `convert_dmi` produces a meta.json with delays
      [[2.0,2.0,2.0,2.0],...] — the raw tick count copied verbatim as seconds
      (a 10x-too-slow animation). BYOND's documented tick = 1/10 s gives /10.

Run: python -m pytest Tools/_vg/icon_port/test_transfer.py
 or: python -m unittest discover -s Tools/_vg/icon_port -p test_transfer.py
"""
import json
import os
import sys
import tempfile
import unittest

from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import transfer as t  # noqa: E402

W = H = 32


def _solid(color):
    return Image.new("RGBA", (W, H), color)


def _build_sheet(cells, cols):
    """Lay a list of solid-color cells into a single PNG sheet, row-major,
    wrapping at `cols` — mirrors how a DMI spritesheet is stored."""
    rows = (len(cells) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * W, rows * H), (0, 0, 0, 0))
    for i, c in enumerate(cells):
        sheet.paste(c, ((i % cols) * W, (i // cols) * H))
    return sheet


class TestCellExtractionOrder(unittest.TestCase):
    """Sub-case (a): a dirs>1 AND frames>1 state's DMI cells come out FRAME-MAJOR
    and must be transposed into DIRECTION-MAJOR RSI order (dmi_cells_to_rsi_order)
    before compare/write. These hermetic tests lock that transpose; the byte-equal
    cross-check against the canonical convert_dmi renderer is in the module
    docstring (mustard 4x4, hitsplatter1 4x11, extinguish 8x4)."""

    def test_extract_reads_sheet_in_linear_row_major_order(self):
        # 16 distinctly-colored cells (e.g. 4 dirs x 4 frames), packed 8 wide so
        # the state wraps across two PNG rows — extraction must still be linear.
        colors = [(i * 15 + 1, (i * 7) % 256, (i * 3) % 256, 255) for i in range(16)]
        sheet = _build_sheet([_solid(c) for c in colors], cols=8)
        got = [t.extract(sheet, i, W, H) for i in range(16)]
        for i, (g, c) in enumerate(zip(got, colors)):
            self.assertEqual(g.getpixel((0, 0)), c, "cell %d out of order" % i)

    def test_cell_offset_skips_preceding_states_dirs_times_frames(self):
        # state A: 4 dirs x 1 frame (4 cells); state B: 4 dirs x 4 frames.
        states = [
            {"name": "a", "dirs": 4, "frames": 1},
            {"name": "b", "dirs": 4, "frames": 4},
        ]
        off, info = t.cell_offset(states, "b")
        self.assertEqual(off, 4)
        self.assertEqual(info["dirs"] * info["frames"], 16)

    def test_transpose_frame_major_to_direction_major(self):
        # The core sub-case (a) contract. Label each cell with its true (dir,frame)
        # and feed them in DMI FRAME-MAJOR order (k = frame*dirs + dir); the result
        # must be DIRECTION-MAJOR (j = dir*frames + frame). This is the exact
        # transpose convert_dmi produces (verified byte-equal on real states).
        dirs, frames = 4, 4
        frame_major = [_solid((d, f, 0, 255))
                       for f in range(frames) for d in range(dirs)]
        out = t.dmi_cells_to_rsi_order(frame_major, dirs, frames)
        got = [im.getpixel((0, 0)) for im in out]
        want = [(d, f, 0, 255) for d in range(dirs) for f in range(frames)]
        self.assertEqual(got, want)

    def test_transpose_non_square_8x3(self):
        # Non-square dirs!=frames catches an accidental dirs<->frames swap.
        dirs, frames = 8, 3
        frame_major = [_solid((d, f, 0, 255))
                       for f in range(frames) for d in range(dirs)]
        out = t.dmi_cells_to_rsi_order(frame_major, dirs, frames)
        got = [im.getpixel((0, 0)) for im in out]
        want = [(d, f, 0, 255) for d in range(dirs) for f in range(frames)]
        self.assertEqual(got, want)

    def test_transpose_is_identity_for_xor_cases(self):
        # dirs==1 OR frames==1: frame-major == direction-major, so the transpose
        # must be a no-op — this is why the already-shipped dirs-XOR-frames ports
        # (barricade 4-dir, cloning 4-frame) are unaffected by the new path.
        for dirs, frames in [(1, 9), (4, 1), (8, 1), (1, 14), (1, 1)]:
            cells = [_solid((i, 0, 0, 255)) for i in range(dirs * frames)]
            out = t.dmi_cells_to_rsi_order(cells, dirs, frames)
            got = [im.getpixel((0, 0)) for im in out]
            want = [c.getpixel((0, 0)) for c in cells]
            self.assertEqual(got, want, "transpose not identity for %dx%d" % (dirs, frames))

    def test_slice_frames_is_layout_agnostic(self):
        # The same 4-cell canonical sequence stored 128x32 vs 64x64 must yield
        # the identical linear frame list (RsiLoading wraps at the PNG's own
        # width). This is what lets a multi-dir+animated cell sequence be
        # compared frame-by-frame regardless of how the target RSI packs it.
        cells = [_solid((10, 0, 0, 255)), _solid((20, 0, 0, 255)),
                 _solid((30, 0, 0, 255)), _solid((40, 0, 0, 255))]
        wide = _build_sheet(cells, cols=4)    # 128x32
        square = _build_sheet(cells, cols=2)  # 64x64
        fw = [f.getpixel((0, 0)) for f in t.slice_frames(wide, W, H)]
        fs = [f.getpixel((0, 0)) for f in t.slice_frames(square, W, H)]
        self.assertEqual(fw, fs)
        self.assertEqual(fw, [(10, 0, 0, 255), (20, 0, 0, 255),
                              (30, 0, 0, 255), (40, 0, 0, 255)])

    def test_reshape_into_round_trips_through_target_grid(self):
        # A direction-major frame sequence written into a 4x4 target grid and
        # sliced back must come out unchanged — the write path is order-preserving,
        # so the only reordering in the pipeline is the explicit transpose above.
        colors = [(i * 15 + 1, 0, 0, 255) for i in range(16)]
        src = _build_sheet([_solid(c) for c in colors], cols=8)
        seq = [t.extract(src, i, W, H) for i in range(16)]
        grid = t.reshape_into(seq, 4, 4, W, H)
        back = [f.getpixel((0, 0)) for f in t.slice_frames(grid, W, H)]
        self.assertEqual(back, colors)


class TestDelayConversion(unittest.TestCase):
    """Sub-case (b): BYOND DMI per-frame delay is in deciseconds (1 tick = 0.1s);
    RSI delays are in seconds, so the conversion is /10."""

    def test_scalar_decisecond_to_second(self):
        self.assertAlmostEqual(t.dmi_delay_to_rsi(2), 0.2)
        self.assertAlmostEqual(t.dmi_delay_to_rsi(10), 1.0)
        self.assertAlmostEqual(t.dmi_delay_to_rsi(1), 0.1)

    def test_fractional_delay(self):
        # vg13 uses fractional ticks too (e.g. effects.dmi static delay=0.7).
        self.assertAlmostEqual(t.dmi_delay_to_rsi(0.7), 0.07)
        self.assertAlmostEqual(t.dmi_delay_to_rsi(0.35), 0.035)

    def test_per_frame_list(self):
        self.assertEqual(
            t.dmi_delays_to_rsi([2, 2, 2, 2]),
            [0.2, 0.2, 0.2, 0.2],
        )

    def test_comma_string_list(self):
        # The raw DMI Description stores delay as a comma string ("3,3,3,3").
        self.assertEqual(
            t.dmi_delays_to_rsi("3,3,3,3"),
            [0.3, 0.3, 0.3, 0.3],
        )

    def test_empty_delay_is_empty(self):
        self.assertEqual(t.dmi_delays_to_rsi(""), [])
        self.assertEqual(t.dmi_delays_to_rsi(None), [])


class TestDelayMetaWriter(unittest.TestCase):
    """Sub-case (b), write side: update_state_delays stamps the converted per-frame
    delays into the target RSI meta.json as RSI's list-of-lists (one per-frame list
    per direction), and is a no-op when there's nothing to change."""

    def _meta(self, tmp, rsi_rel, state_obj):
        d = os.path.join(tmp, rsi_rel.replace("/", os.sep))
        os.makedirs(d, exist_ok=True)
        meta = os.path.join(d, "meta.json")
        with open(meta, "w", encoding="utf-8") as f:
            json.dump({"version": 1, "size": {"x": 32, "y": 32},
                       "states": [state_obj]}, f)
        return meta

    @staticmethod
    def _read(meta):
        with open(meta, encoding="utf-8") as f:
            return json.load(f)

    def test_writes_list_of_lists_one_per_direction(self):
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                meta = self._meta(tmp, "x.rsi", {"name": "s", "directions": 4})
                # vg13 mustard: DMI delay [2,2,2,2] -> [0.2]*4 per direction.
                secs = t.dmi_delays_to_rsi([2, 2, 2, 2])
                changed = t.update_state_delays("x.rsi", "s", 4, secs, dry=False)
                self.assertTrue(changed)
                got = self._read(meta)["states"][0]["delays"]
                self.assertEqual(got, [[0.2, 0.2, 0.2, 0.2]] * 4)
            finally:
                t.VG14T = orig

    def test_idempotent_when_already_correct(self):
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                self._meta(tmp, "x.rsi", {"name": "s", "directions": 1,
                                          "delays": [[0.3, 0.3]]})
                secs = t.dmi_delays_to_rsi([3, 3])
                changed = t.update_state_delays("x.rsi", "s", 1, secs, dry=False)
                self.assertFalse(changed)
            finally:
                t.VG14T = orig

    def test_noop_when_no_source_delay(self):
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                self._meta(tmp, "x.rsi", {"name": "s", "directions": 4})
                changed = t.update_state_delays("x.rsi", "s", 4, [], dry=False)
                self.assertFalse(changed)
            finally:
                t.VG14T = orig

    def test_dry_run_does_not_write(self):
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                meta = self._meta(tmp, "x.rsi", {"name": "s", "directions": 1})
                secs = t.dmi_delays_to_rsi([2, 2])
                changed = t.update_state_delays("x.rsi", "s", 1, secs, dry=True)
                self.assertTrue(changed)  # reports it WOULD change
                # ...but the file on disk is untouched.
                self.assertNotIn("delays", self._read(meta)["states"][0])
            finally:
                t.VG14T = orig


class TestGuardrails(unittest.TestCase):
    """Issue #380: the two regression-prevention guardrails promoted out of the
    wave-2 scratch review into transfer.py."""

    def test_is_noncommercial(self):
        for nc in ("CC-BY-NC-SA-3.0", "CC-BY-NC-3.0", "cc-by-nc-sa-4.0",
                   "CC BY NonCommercial"):
            self.assertTrue(t.is_noncommercial(nc), nc)
        for ok in ("CC-BY-SA-3.0", "CC0-1.0", "CC-BY-3.0", "MIT", ""):
            self.assertFalse(t.is_noncommercial(ok), ok)

    def test_opaque_count(self):
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        self.assertEqual(t.opaque_count(im), 0)
        im.putpixel((0, 0), (255, 0, 0, 255))
        im.putpixel((1, 1), (0, 255, 0, 128))  # semi-transparent still counts
        self.assertEqual(t.opaque_count(im), 2)

    def test_attribution_upgrades_permissive_but_not_nc(self):
        # CC0 target -> upgraded to CC-BY-SA-3.0; CC-BY-NC-SA target left untouched.
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                for rel, lic, want in [
                    ("perm.rsi", "CC0-1.0", "CC-BY-SA-3.0"),
                    ("by.rsi", "CC-BY-3.0", "CC-BY-SA-3.0"),
                    ("sa.rsi", "CC-BY-SA-4.0", "CC-BY-SA-4.0"),
                    ("nc.rsi", "CC-BY-NC-SA-3.0", "CC-BY-NC-SA-3.0"),
                ]:
                    d = os.path.join(tmp, rel)
                    os.makedirs(d, exist_ok=True)
                    with open(os.path.join(d, "meta.json"), "w", encoding="utf-8") as f:
                        f.write('{"license":"%s","copyright":"orig","states":[]}' % lic)
                    t.update_attribution(rel, "deadbeef", dry=False)
                    txt = open(os.path.join(d, "meta.json"), encoding="utf-8").read()
                    m = __import__("re").search(r'"license"\s*:\s*"([^"]*)"', txt)
                    self.assertEqual(m.group(1), want, rel)
            finally:
                t.VG14T = orig

    def test_rsi_license_reads_meta(self):
        with tempfile.TemporaryDirectory() as tmp:
            orig = t.VG14T
            t.VG14T = tmp
            try:
                d = os.path.join(tmp, "x.rsi")
                os.makedirs(d, exist_ok=True)
                with open(os.path.join(d, "meta.json"), "w", encoding="utf-8") as f:
                    f.write('{"license":"CC-BY-NC-SA-3.0","states":[]}')
                self.assertEqual(t.rsi_license("x.rsi"), "CC-BY-NC-SA-3.0")
                self.assertEqual(t.rsi_license("missing.rsi"), "")
            finally:
                t.VG14T = orig


if __name__ == "__main__":
    unittest.main()
