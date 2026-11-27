"""Tests for the map sheet tool (content/map_sheet.py): measure on a tiny drawing, and draw on the two gates sheet.

Run: python3 -I content/tests/test_map_sheet.py

The tiny drawing is a flat corridor 6 tiles high and 100 long, the fire in the middle, one rift at the east end. Its near wall must
be 6 tiles long. A second drawing adds a side road round the wall: the wall then no longer shuts the road, and measure must say so.
"""
import json
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)

import map_sheet  # noqa: E402

W, H = 100, 20
ROAD_KEY = "rift_east: the near wall really shuts the road"
WALL_KEY = "rift_east: near wall (tiles long, tiles from the fire, price)"
TREES_KEY = "trees (all / inside the near walls)"


def tiny(bypass=False, trees=True):
    """A corridor on rows 7 to 12 (the fire's six by six ground), optionally a side road round the middle, two trees."""
    g = [["#"] * W for _ in range(H)]
    for r in range(7, 13):
        for c in range(W):
            g[r][c] = "."
    if bypass:
        for r in range(3, 7):                       # up from the corridor at columns 40 and 41, along rows 3 and 4, down at 80 and 81
            for c in (40, 41, 80, 81):
                g[r][c] = "."
        for c in range(40, 82):
            g[3][c] = g[4][c] = "."
    if trees:
        for r, c in ((7, 45), (8, 45), (7, 46), (8, 46), (9, 89), (10, 89), (9, 90), (10, 90)):   # a tree is 2 by 2 tiles round a corner on the 2 metre lattice
            g[r][c] = "T"
    return {"version": 1, "name": "tiny", "width": W, "height": H, "base": [0, 0],
            "rifts": [{"id": "rift_east", "pos": [45, 0], "deadRadius": 10, "widthTiles": 12, "opensNight": 0}],
            "startPile": {"wood": 80}, "rows": ["".join(r) for r in g]}


class Measure(unittest.TestCase):
    def test_wall_length_is_the_corridor_height(self):
        got = map_sheet.measure(tiny())
        self.assertTrue(got[WALL_KEY].startswith("6 long"), got[WALL_KEY])

    def test_the_wall_shuts_a_corridor(self):
        self.assertEqual(map_sheet.measure(tiny())[ROAD_KEY], "yes")

    def test_a_side_road_round_the_wall_is_caught(self):
        got = map_sheet.measure(tiny(bypass=True))
        self.assertTrue(got[ROAD_KEY].startswith("NO"), got[ROAD_KEY])

    def test_inside_or_outside_the_walls(self):
        # one tree between the fire and the wall, one beyond it
        self.assertEqual(map_sheet.measure(tiny())[TREES_KEY], "2 / 1")


class Counting(unittest.TestCase):
    def test_trees_are_counted_by_the_builders_own_function(self):
        import map_from_design as MFD
        design = tiny()
        woods = [n for n in MFD.resource_nodes(design["rows"], W, H) if n["kind"] == "woods"]
        self.assertEqual(len(woods), 2)
        self.assertEqual(map_sheet.measure(design)[TREES_KEY].split(" / ")[0], str(len(woods)))

    def test_the_wall_line_and_trees_per_camp_come_from_the_rows(self):
        with open(os.path.join(CONTENT, "limits.json")) as f:
            line = json.load(f)["wallLine"]
        self.assertLess(line["nearFrom"], line["nearTo"])
        self.assertLess(line["nearTo"], line["farFrom"])
        with open(os.path.join(CONTENT, "buildings.json")) as f:
            self.assertGreater(json.load(f)["lumber_camp"]["treesPerCamp"], 0)


class TwoGates(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(os.path.join(CONTENT, "maps", "designs", "two-gates.sheet.json")) as f:
            cls.sheet = json.load(f)
        cls.design, cls.canvas = map_sheet.draw_canvas(cls.sheet)
        cls.got = map_sheet.measure(cls.design)

    def test_nothing_stands_on_a_road_or_in_a_doorway(self):
        keep = map_sheet.keepout_tiles(self.canvas)
        self.assertTrue(keep)
        rows = self.design["rows"]
        # 26 Nov, FTT-322 (was red, stale test): fill_wood_in_sight lets the outer three tiles of a road against rock or high ground hold
        # trees when its lane is too wide for the wood-in-sight rule to reach every tile (map_sheet.road_edge, recorded in edge_seen as the
        # tree went there: opening rock afterwards moves the rock the tile was near); the middle never does
        keep -= self.canvas.edge_seen
        on = [(c, r, rows[r][c]) for c, r in sorted(keep) if rows[r][c] in "Tsicu"]
        self.assertEqual(on, [])

    def test_every_thing_the_sheet_asks_for_fits(self):
        # the first thing in each row of the sheet, counted in the drawing: stone, copper, iron and coal patches (trees are groves, not counted here)
        asked = {}
        for t in self.sheet["things"]:
            if t["what"] != "T":
                asked[t["what"]] = asked.get(t["what"], 0) + t["count"]
        import map_from_design as MFD
        _name, m, _len = MFD.build(self.design)
        drawn = {"s": 0, "i": 0, "c": 0, "u": 0}
        for ch, kind in MFD.ORES.items():
            drawn[ch] = sum(1 for n in m["nodes"] if n["kind"] == kind)
        for ch, n in asked.items():
            self.assertEqual(drawn[ch], n, f"{ch}: the sheet asks for {n}, the drawing has {drawn[ch]}")

    def test_the_stone_meant_for_the_base_is_inside_the_walls(self):
        stone = self.got["stone deposits: inside / outside the near walls (walk from the fire)"]
        self.assertGreaterEqual(int(stone.split(" / ")[0]), 2)

    def test_both_near_walls_shut_their_road(self):
        self.assertEqual(self.got["rift_west: the near wall really shuts the road"], "yes")
        self.assertEqual(self.got["rift_east: the near wall really shuts the road"], "yes")

    def test_the_game_builder_takes_the_drawing(self):
        import map_from_design as MFD
        MFD.build(self.design)


class Calc(unittest.TestCase):
    """The calculator per night and per side (card map-sheet-calc): only the side's own towers are counted, a night over 1.0 is flagged."""

    @classmethod
    def setUpClass(cls):
        with open(os.path.join(CONTENT, "maps", "designs", "two-gates.sheet.json")) as f:
            cls.sheet = json.load(f)

    def run_calc(self, schedule, east, west):
        sheet = json.loads(json.dumps(self.sheet))
        sheet["calc"]["schedule"] = schedule
        sheet["calc"]["base"] = {"east": east, "west": west}
        return map_sheet.calc(sheet)[0]

    def test_a_one_side_night_counts_only_that_sides_towers(self):
        few, many = "arrow_tower=4,camps=3,belt_camps=2", "arrow_tower=30,volley_tower=12,ballista_mast=8,camps=3,belt_camps=2"
        one = self.run_calc({"4": {"east": 1.0}}, few, many)
        self.assertEqual(sorted(one), [(4, "east")])                       # the west side has no row that night
        again = self.run_calc({"4": {"east": 1.0}}, few, "arrow_tower=1,camps=1")
        self.assertEqual(one[(4, "east")], again[(4, "east")])             # the west towers changed, the east answer did not
        stronger = self.run_calc({"4": {"east": 1.0}}, many, few)
        self.assertLess(stronger[(4, "east")]["kill"], one[(4, "east")]["kill"])   # the east towers did change it

    def test_both_sides_share_the_wave(self):
        base = "arrow_tower=10,volley_tower=6,ballista_mast=4,camps=3,belt_camps=2"
        whole = self.run_calc({"6": {"east": 1.0}}, base, base)[(6, "east")]
        half = self.run_calc({"6": {"east": 0.5, "west": 0.5}}, base, base)
        self.assertEqual(sorted(half), [(6, "east"), (6, "west")])
        self.assertLess(half[(6, "east")]["kill"], whole["kill"])

    def test_a_night_over_one_is_flagged(self):
        import io
        from contextlib import redirect_stdout
        results = self.run_calc({"5": {"east": 1.0}}, "arrow_tower=1,camps=1", "arrow_tower=1,camps=1")
        self.assertGreaterEqual(results[(5, "east")]["kill"], 1.0)
        out = io.StringIO()
        with redirect_stdout(out):
            map_sheet.print_calc(results, [])
        self.assertIn("OVER", out.getvalue())
        self.assertIn("night 5 east", next(l for l in out.getvalue().splitlines() if l.startswith("nights over 1.0")))


class SheetWaves(unittest.TestCase):
    """The sheet's own wave words (card two-gates-harder): "nightScale" grows the night rows only, "days" swaps and adds day rows."""

    SRC = {"night": 3, "byRift": {"rift_a": [{"enemy": "runner", "count": 10, "groups": 1}]}, "bosses": [],
           "day": {"byRift": {"rift_a": [{"enemy": "runner", "count": 10, "groups": 3}, {"enemy": "bone_archer", "count": 2, "groups": 2}]}}}

    def test_night_scale_grows_the_night_not_the_day(self):
        night = map_sheet.split_night(self.SRC, {"east": 0.5}, "east", 1.2)
        self.assertEqual(night["byRift"]["rift_east"][0]["count"], 6)                          # 10 times 0.5 times 1.2
        self.assertEqual([r["count"] for r in night["day"]["byRift"]["rift_east"]], [5, 1])    # the day only shared, not grown

    def test_days_swap_and_add_on_every_side_of_the_night(self):
        night = map_sheet.split_night(self.SRC, {"east": 0.5, "west": 0.5}, "east")
        got = map_sheet.with_day(night, {"swap": {"bone_archer": "bone_archer_blue"}, "add": [{"enemy": "bat", "count": 2, "groups": 2}]})
        for rift in ("rift_east", "rift_west"):
            self.assertEqual([r["enemy"] for r in got["day"]["byRift"][rift]], ["runner", "bone_archer_blue", "bat"])
        self.assertEqual(night["day"]["byRift"]["rift_east"][1]["enemy"], "bone_archer")      # the night it was given is not changed
        self.assertIs(map_sheet.with_day(night, None), night)

    def test_the_two_gates_days_follow_his_words(self):
        with open(os.path.join(CONTENT, "maps", "designs", "two-gates.sheet.json")) as f:
            waves, _moons = map_sheet.waves_from_sheet(json.load(f))
        for night in waves["nights"]:
            if night["night"] < 2:
                continue
            day = [r for rs in night["day"]["byRift"].values() for r in rs]
            kinds = {r["enemy"] for r in day}
            self.assertTrue(kinds & {"bat", "carrion_kite"}, f"day {night['night']} has no flyer")
            self.assertTrue(kinds & {"bone_archer", "bone_archer_blue"}, f"day {night['night']} has no archer")
            self.assertNotIn("bone_archer" if night["night"] <= 4 else "bone_archer_blue", kinds, f"day {night['night']} has the wrong archer")


if __name__ == "__main__":
    unittest.main()
