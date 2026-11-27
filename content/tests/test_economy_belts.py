"""The calculator follows his belts to his towers (card FTT-342; the lead, 27 Nov: "he held on two gates, so ammo dry from night 4 is the
calculator being blind"). His two gates game of 26 Nov, cut at the dawn of day 4 (content/tests/fixtures/grade): before nightfall 2 three
camps send wood down belts that split at junctions and run past his towers; before nightfall 3 a combiner takes wood from a camp and stone
from two mines, and its stone arrows go out through a storehouse to the towers. The calculator must see both, so the towers' ammunition
holds on nights 2 and 3 as it did in his game.

Run: python3 -I content/tests/test_economy_belts.py
"""
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)
RUN = os.path.join(CONTENT, "tests", "fixtures", "grade", "two-gates-3-nights.jsonl")

import economy as E  # noqa: E402
import economy_time as T  # noqa: E402


class HisBelts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = E.load_rows(CONTENT, "two-gates")
        cls.bases = T.base_from_run(RUN, cls.rows)[0]
        a = T.parser().parse_args(["--map", "two-gates", "--content", CONTENT, "--nights", "1-3", "--run", RUN])
        _f, _rows, ctx, nights, items, _run = T.prepare(a)
        cls.nights = {n: T.Night(ctx, n, cls.bases[n], items) for n in nights}

    def test_camps_through_junctions_reach_the_towers(self):
        self.assertEqual(self.bases[2]["belt_camps"], 3)

    def test_the_combiner_feeds_the_towers_through_a_storehouse(self):
        b = self.bases[3]
        self.assertEqual(b.get("refined:combiner:count"), 1)
        self.assertEqual((b.get("refined:combiner:wood"), b.get("refined:combiner:stone")), (1, 2))
        self.assertIn("stone_arrow", self.nights[3].supply)

    def test_the_ammunition_holds_where_he_held(self):
        for n in (2, 3):
            self.assertLess(self.nights[n].deliver_share(), 1.0, f"night {n}")


if __name__ == "__main__":
    unittest.main()
