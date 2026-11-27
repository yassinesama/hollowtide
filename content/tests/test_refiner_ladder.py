"""The mason and forge climb the same Plank, Stone, Iron ladder as the sawmill, Iron the fastest (card FTT-396 refiner-lane-rows).

Run: python3 -I content/tests/test_refiner_ladder.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROWS = json.load(open(os.path.join(CONTENT, "buildings.json")))


class RefinerLadder(unittest.TestCase):
    def test_the_mason_and_forge_have_the_sawmill_ladder(self):
        ladder = ROWS["sawmill"]["tiers"]
        self.assertEqual([t["name"] for t in ladder], ["Plank", "Stone", "Iron"])
        for name in ("mason", "forge"):
            self.assertEqual(ROWS[name]["tiers"], ladder, name)

    def test_iron_is_the_fastest_step(self):
        for name in ("sawmill", "mason", "forge", "combiner"):
            scales = [t["rateScale"] for t in ROWS[name]["tiers"]]
            self.assertEqual(scales, sorted(scales), name)
            self.assertGreater(scales[-1], scales[0], name)


if __name__ == "__main__":
    unittest.main()
