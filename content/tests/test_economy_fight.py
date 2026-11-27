"""The calculator counts the hero, splash and walls (card FTT-342; the lead, 27 Nov: "he held every night on two gates, so it is still too
gloomy"). His two gates game of 26 Nov, cut at the dawn of day 4 (content/tests/fixtures/grade): he walled the east road before night 1 and
the west before night 2 (wooden walls, 600 life a piece), had 3 to 11 towers with volley towers among them, fought with the hero and
carried wood into his towers by hand on night 1. He
held nights 1 to 3; without these three the calculator had nights 1 and 2 over the limit (kill 1.41 and 1.87).

Run: python3 -I content/tests/test_economy_fight.py
"""
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)
RUN = os.path.join(CONTENT, "tests", "fixtures", "grade", "two-gates-3-nights.jsonl")

import economy as E  # noqa: E402
import economy_time as T  # noqa: E402


class Fight(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        a = T.parser().parse_args(["--map", "two-gates", "--content", CONTENT, "--nights", "1-3", "--run", RUN])
        _f, cls.rows, cls.ctx, nights, items, run = T.prepare(a)
        cls.nights = {n: T.Night(cls.ctx, n, run[0][n], items) for n in nights}

    def test_the_hero_fights_every_night(self):
        for n, nt in self.nights.items():
            self.assertIn("hero", [s["tower"] for s, _c in nt.soldiers], f"night {n}")

    def test_a_volley_lands_on_several_of_a_crowd(self):
        volley = next(tw for tw in E.towers(self.rows, {}, {}) if tw["splash"] > 0 and tw["item"] == self.ctx["wood"])
        crowd = next(a for a in self.nights[2].arr if self.rows["enemies"][a[1]].get("size", 0.8) <= 0.8)
        self.assertGreater(T.targets(self.rows, volley, crowd, 14), 5)
        self.assertEqual(T.targets(self.rows, volley, crowd, 1), 1)

    def test_his_walls_stand_on_the_roads_he_walled(self):
        self.assertEqual(sorted(self.nights[1].walls), ["rift_east"])
        self.assertEqual(sorted(self.nights[2].walls), ["rift_east", "rift_west"])

    def test_the_hero_carries_wood_into_his_towers_on_night_1(self):
        # six HeroUnload orders into towers during night 1, one refused (the tower was still rising): five loads of up to his stack
        nt = self.nights[1]
        self.assertEqual(nt.base.get("hand_loads"), 5)
        stack = self.rows["hero"].get("stackMax", 10)
        night = self.ctx["his_night"].get(1) or self.ctx["cal"].night_seconds(1)
        self.assertAlmostEqual(nt.supply.get(self.ctx["wood"], 0), 5 * stack / night + nt.base["belt_camps"] * nt.per_camp)
        self.assertLess(nt.deliver_share(), 0.5)

    def test_the_nights_he_held_are_under_the_limit(self):
        for n, nt in self.nights.items():
            self.assertLessEqual(nt.kill[0], 1.0, f"night {n}")


if __name__ == "__main__":
    unittest.main()
