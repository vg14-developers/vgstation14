#!/usr/bin/env python
"""Pure-logic tests for the icon review tool (no git/network).

    python -m pytest test_review.py        # or: python -m unittest test_review
"""
import io
import unittest

from PIL import Image

import build_review as br
import apply_cancellations as ac


def png_bytes(pixels, size=(2, 1)):
    im = Image.new("RGBA", size)
    im.putdata(pixels)
    buf = io.BytesIO()
    im.save(buf, format="PNG")
    return buf.getvalue()


class TestParseStatePath(unittest.TestCase):
    def test_rsi_and_state(self):
        rsi, state = br.parse_state_path(
            "Resources/Textures/Objects/Consumable/Drinks/drinks.rsi/cola.png")
        self.assertEqual(rsi, "Objects/Consumable/Drinks/drinks.rsi")
        self.assertEqual(state, "cola")

    def test_state_with_dots(self):
        rsi, state = br.parse_state_path(
            "Resources/Textures/_vg/Mobs/x.rsi/some.state.png")
        self.assertEqual(rsi, "_vg/Mobs/x.rsi")
        self.assertEqual(state, "some.state")


class TestVisibleDiff(unittest.TestCase):
    def test_identical(self):
        a = png_bytes([(10, 20, 30, 255), (0, 0, 0, 0)])
        ident, sz, _, _ = br.visible_diff(a, a)
        self.assertTrue(ident)
        self.assertFalse(sz)

    def test_transparent_rgb_ignored(self):
        # same visible pixel, different RGB *under* alpha==0 -> still identical
        a = png_bytes([(10, 20, 30, 255), (1, 2, 3, 0)])
        b = png_bytes([(10, 20, 30, 255), (9, 8, 7, 0)])
        ident, sz, _, _ = br.visible_diff(a, b)
        self.assertTrue(ident)

    def test_visible_change(self):
        a = png_bytes([(10, 20, 30, 255), (0, 0, 0, 0)])
        b = png_bytes([(11, 20, 30, 255), (0, 0, 0, 0)])
        ident, sz, _, _ = br.visible_diff(a, b)
        self.assertFalse(ident)

    def test_size_changed(self):
        a = png_bytes([(0, 0, 0, 0)], size=(1, 1))
        b = png_bytes([(0, 0, 0, 0), (0, 0, 0, 0)], size=(2, 1))
        ident, sz, _, _ = br.visible_diff(a, b)
        self.assertFalse(ident)
        self.assertTrue(sz)


class TestPlanReverts(unittest.TestCase):
    def setUp(self):
        # two RSIs: drinks.rsi (cola, beer), tools.rsi (wrench)
        self.entries = [
            {"path": "R/drinks.rsi/cola.png"},
            {"path": "R/drinks.rsi/beer.png"},
            {"path": "R/tools.rsi/wrench.png"},
        ]

    def test_partial_rsi_keeps_meta(self):
        pngs, metas = ac.plan_reverts(self.entries, ["R/drinks.rsi/cola.png"])
        self.assertEqual(pngs, ["R/drinks.rsi/cola.png"])
        self.assertEqual(metas, [])  # beer kept -> meta stays

    def test_full_rsi_reverts_meta(self):
        pngs, metas = ac.plan_reverts(
            self.entries, ["R/drinks.rsi/cola.png", "R/drinks.rsi/beer.png"])
        self.assertEqual(pngs, ["R/drinks.rsi/beer.png", "R/drinks.rsi/cola.png"])
        self.assertEqual(metas, ["R/drinks.rsi/meta.json"])

    def test_single_state_rsi_reverts_meta(self):
        pngs, metas = ac.plan_reverts(self.entries, ["R/tools.rsi/wrench.png"])
        self.assertEqual(metas, ["R/tools.rsi/meta.json"])

    def test_unknown_path_ignored_in_plan(self):
        pngs, metas = ac.plan_reverts(self.entries, ["R/ghost.rsi/none.png"])
        self.assertEqual(pngs, [])
        self.assertEqual(metas, [])


class TestPruneSync(unittest.TestCase):
    def test_prune(self):
        import tempfile, os
        body = ("# header\n"
                "path R/drinks.rsi/cola.png\n"
                "path R/drinks.rsi/beer.png\n"
                "path R/tools.rsi/wrench.png\n")
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "sync.txt")
            with open(p, "w", encoding="utf-8") as f:
                f.write(body)
            removed = ac.prune_sync(p, ["R/drinks.rsi/cola.png"])
            self.assertEqual(removed, 1)
            with open(p, encoding="utf-8") as f:
                kept = f.read()
            self.assertNotIn("cola.png", kept)
            self.assertIn("beer.png", kept)
            self.assertIn("wrench.png", kept)


if __name__ == "__main__":
    unittest.main()
