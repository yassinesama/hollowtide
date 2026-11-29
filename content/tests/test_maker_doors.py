"""FTT-503, his answer "one door per good": a maker that takes N goods at once has at least N doors, so a full input never holds up the other.

Run: python3 -I content/tests/test_maker_doors.py
"""
import importlib.util
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROWS = json.load(open(os.path.join(CONTENT, "buildings.json")))
_spec = importlib.util.spec_from_file_location("maker_doors", os.path.join(CONTENT, "maker_doors.py"))
DOORS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(DOORS)

ONE_DOOR_TWO_GOODS = {"kind": "refiner", "in": "north", "out": "south", "recipes": [{"in": {"wood": 3, "stone": 1}, "out": {"stone_arrow": 3}}]}


class MakerDoors(unittest.TestCase):
    def test_the_check_refuses_one_door_for_two_goods(self):
        found = DOORS.problems({"fletcher": ONE_DOOR_TWO_GOODS})
        self.assertEqual(len(found), 1)
        self.assertIn("fletcher", found[0])

    def test_the_check_takes_two_doors_for_two_goods(self):
        row = dict(ONE_DOOR_TWO_GOODS, **{"in": ["north", "east"]})
        self.assertEqual(DOORS.problems({"fletcher": row}), [])

    def test_the_live_rows_pass(self):
        self.assertEqual(DOORS.problems(ROWS), [])

    def test_a_soldier_costing_more_than_the_barracks_holds_is_refused(self):
        row = {"hopperMax": 20, "garrison": [{"unit": "archer", "in": {"wood": 30}}]}
        self.assertEqual(len(DOORS.garrison_fits({"barracks": row})), 1)
        self.assertEqual(DOORS.garrison_fits({"barracks": dict(row, hopperMax=40)}), [])

    def test_every_live_soldier_fits_its_barracks(self):
        self.assertEqual(DOORS.garrison_fits(ROWS), [])

    def test_the_forge_and_the_arrow_maker_have_a_door_per_good_on_different_sides(self):
        for name in ("forge", "combiner"):
            sides = ROWS[name]["in"]
            self.assertGreaterEqual(len(sides), 2, name)
            self.assertEqual(len(set(sides)), len(sides), name)
            self.assertNotIn(ROWS[name]["out"], sides, name)


if __name__ == "__main__":
    unittest.main()
