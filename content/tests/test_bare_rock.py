"""Tests for bare grey rock floor (content/bare_rock.py, check.py check_bare_rock). His rule, 26 Nov (card no-grey-floor): no map keeps
one cell of rock that no peak stands on.

Run: python3 -I content/tests/test_bare_rock.py

The small maps are made here: a thin ridge in open ground (bare all along), and a mountain with a ragged edge. settle must leave
no bare cell when nothing forbids it, must change nothing when everything is forbidden, and must not touch frozen cells. The last test
holds every map file in content/maps to the map check.
"""
import glob
import json
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)

import bare_rock  # noqa: E402
import check  # noqa: E402

W, H = 60, 60


def ridge():
    """A ridge 2 cells thick and 30 long in open ground: too thin for any peak, so all of it is bare."""
    return {(x, y) for x in range(15, 45) for y in (29, 30)}


def mountain():
    """A 30 by 30 mountain whose right edge is ragged: its rim cells hang outside the places' footprints."""
    rock = {(x, y) for x in range(10, 40) for y in range(10, 40)}
    rock |= {(x, y) for x in range(40, 43) for y in range(14, 22)}
    return rock


def walks_of(rock):
    return {"rift": len(rock)}


class BareRock(unittest.TestCase):
    def test_a_thin_ridge_is_all_bare(self):
        rock = ridge()
        self.assertEqual(bare_rock.bare(rock, W, H), rock)

    def test_settle_leaves_no_bare_cell_on_a_thin_ridge(self):
        rock, opened, filled, left = bare_rock.settle(ridge(), W, H, lambda r: True)
        self.assertEqual(left, 0)
        self.assertEqual(bare_rock.bare(rock, W, H), set())

    def test_settle_leaves_no_bare_cell_on_a_ragged_mountain(self):
        rock, opened, filled, left = bare_rock.settle(mountain(), W, H, lambda r: True)
        self.assertEqual(left, 0)
        self.assertEqual(bare_rock.bare(rock, W, H), set())

    def test_settle_changes_nothing_when_every_change_is_unsafe(self):
        rock, opened, filled, left = bare_rock.settle(ridge(), W, H, lambda r: False)
        self.assertEqual(rock, ridge())
        self.assertEqual((opened, filled), (0, 0))
        self.assertEqual(left, len(ridge()))

    def test_settle_never_touches_a_frozen_cell(self):
        frozen = {(x, y) for x in range(18, 27) for y in range(25, 35)}   # the ridge's cells there and the open ground round them
        before = ridge() & frozen
        rock, _o, _f, left = bare_rock.settle(ridge(), W, H, lambda r: True, frozen=frozen)
        self.assertEqual(rock & frozen, before)
        self.assertGreater(left, 0)

    def test_settle_adds_no_rock_where_none_may_be(self):
        no_fill = {(x, y) for x in range(0, W) for y in range(0, H)}
        rock, _o, filled, _left = bare_rock.settle(mountain(), W, H, lambda r: True, no_fill=no_fill)
        self.assertEqual(filled, 0)
        self.assertTrue(rock <= mountain())

    def test_the_map_check_fails_on_one_bare_cell(self):
        m = {"width": W, "height": H, "tileMetres": 1, "mountains": [{"id": "r", "passable": False, "polygon": [[-5, 0], [-5, 2], [5, 2], [5, 0]]}]}
        errors = []
        check.check_bare_rock(m, "ridge-map", errors)
        self.assertEqual(len(errors), 1)
        self.assertIn("bare grey rock floor", errors[0])

    def test_every_listed_exception_still_holds_a_bare_cell(self):
        for name, boxes in bare_rock.KEPT_BARE.items():
            with open(os.path.join(CONTENT, "maps", name + ".json")) as f:
                m = json.load(f)
            rock, w, h = bare_rock.map_rock(m)
            bare = bare_rock.bare(rock, w, h)
            for x0, x1, y0, y1, why in boxes:
                held = [c for c in bare if x0 <= c[0] - w / 2 + 0.5 < x1 and y0 <= c[1] - h / 2 + 0.5 < y1]
                self.assertTrue(held, f"{name}: the listed exception ({x0}, {x1}, {y0}, {y1}) holds no bare cell any more: {why}")

    def test_every_map_has_no_bare_rock(self):
        errors = []
        for path in sorted(glob.glob(os.path.join(CONTENT, "maps", "*.json"))):
            with open(path) as f:
                m = json.load(f)
            if "width" in m:
                check.check_bare_rock(m, os.path.basename(path)[:-5], errors)
        self.assertEqual(errors, [])


if __name__ == "__main__":
    unittest.main()
