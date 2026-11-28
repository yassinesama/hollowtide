"""The four refiners are one belt wide (card FTT-396 refiner-lane-rows, his change of 27 Nov late): 1 tile across the belt, 2 along it, one
lane, in at one short end and out at the other; the mason and forge climb the same Plank, Stone, Iron ladder as the sawmill.

Run: python3 -I content/tests/test_refiner_footprint.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REFINERS = ["sawmill", "mason", "forge", "combiner"]
ROWS = json.load(open(os.path.join(CONTENT, "buildings.json")))


class RefinerFootprint(unittest.TestCase):
    def test_every_refiner_is_one_across_and_two_along_with_one_lane(self):
        for name in REFINERS:
            row = ROWS[name]
            self.assertEqual((row["tiles"], row.get("depth")), (1, 2), name)
            self.assertEqual((row.get("in"), row.get("out")), ("north", "south"), name)
            self.assertNotIn("port", row, name)
            self.assertNotIn("lanes", row, name)
            self.assertNotIn("laneTwoStep", row, name)

    def test_the_mason_and_forge_have_the_sawmill_ladder(self):
        ladder = ROWS["sawmill"]["tiers"]
        self.assertEqual([t["name"] for t in ladder], ["Plank", "Stone", "Iron"])
        for name in ("mason", "forge"):
            self.assertEqual(ROWS[name]["tiers"], ladder, name)

    def test_iron_is_the_fastest_step(self):
        for name in REFINERS:
            scales = [t["rateScale"] for t in ROWS[name]["tiers"]]
            self.assertEqual(scales, sorted(scales), name)
            self.assertGreater(scales[-1], scales[0], name)


if __name__ == "__main__":
    unittest.main()
