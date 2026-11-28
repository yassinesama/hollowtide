"""Every gatherer row says nodeReachTiles 1 (card FTT-396, rules 151, core2 FTT-408).

Run: python3 -I content/tests/test_node_reach.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


class NodeReach(unittest.TestCase):
    def test_every_extractor_row_has_node_reach_tiles_1(self):
        rows = json.load(open(os.path.join(CONTENT, "buildings.json")))
        extractors = [k for k, v in rows.items() if isinstance(v, dict) and v.get("kind") == "extractor"]
        self.assertTrue(extractors)
        for name in extractors:
            self.assertEqual(rows[name].get("nodeReachTiles"), 1, name)


if __name__ == "__main__":
    unittest.main()
