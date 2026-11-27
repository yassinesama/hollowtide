"""handoverSeconds on every machine that puts a thing on a belt (card FTT-396, the lead 27 Nov; values from world's dip and piece timings).

Run: python3 -I content/tests/test_handover_seconds.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WANT = {"lumber_camp": 1.2, "mine": 0.9, "fishery": 1.2, "sawmill": 0.4, "mason": 0.4, "forge": 0.5, "combiner": 0.4}


class Handover(unittest.TestCase):
    def test_every_belt_machine_row_has_its_handover_seconds(self):
        rows = json.load(open(os.path.join(CONTENT, "buildings.json")))
        for name, seconds in WANT.items():
            self.assertEqual(rows[name].get("handoverSeconds"), seconds, name)


if __name__ == "__main__":
    unittest.main()
