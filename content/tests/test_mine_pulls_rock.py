"""The mine pulls the next rock like the lumber camp pulls trees (card FTT-403 mine-pulls-rock; his words 27 Nov: "Same for the stone actually,
it also automatically" pulls the next rock in). The rules (146, FTT-371) do it for any gatherer row with pullTiles, so the mine row must say it,
at the lumber camp's reach, and every node kind it works must be one a gatherer can stand on.

Run: python3 -I content/tests/test_mine_pulls_rock.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROWS = json.load(open(os.path.join(CONTENT, "buildings.json")))
NODES = json.load(open(os.path.join(CONTENT, "nodes.json")))


class MinePullsRock(unittest.TestCase):
    def test_the_mine_row_pulls_at_the_lumber_camps_reach(self):
        mine, camp = ROWS["mine"], ROWS["lumber_camp"]
        self.assertTrue(mine.get("onNode"))
        self.assertGreater(mine.get("pullTiles", 0), 0, "the mine row has no pullTiles")
        self.assertEqual(mine["pullTiles"], camp["pullTiles"])

    def test_every_node_kind_of_the_mine_is_a_node_row(self):
        for kind in ROWS["mine"]["nodeKinds"]:
            self.assertIn(kind, NODES, kind)


if __name__ == "__main__":
    unittest.main()
