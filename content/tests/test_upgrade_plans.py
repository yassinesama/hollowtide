"""Waves sized from what upgrades make possible (card FTT-361 waves-fit-upgrades; his words 27 Nov: "It's a choice to either upgrade the
turret (so the dmg per resources) or the resources speed, or both").

Every upgrade plan of equal spending (towers only, workshops only, mixed) holds each night of the abbey with the margin, and the base with
neither upgrade falls short from the first night both paths are open. A night only one path holds fails, naming the path. Steps are read
from the rows: a changed step changes the answer.

Run: python3 -I content/tests/test_upgrade_plans.py
"""
import copy
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)

import economy as E  # noqa: E402
import economy_time as T  # noqa: E402
import night_rows as NR  # noqa: E402
import upgrade_plans as U  # noqa: E402

NIGHTS = "1-12"
# Nights an upgrade plan loses with any size of rows: their bosses decide them, and their life is his (27 Nov, open for him on the card).
OPEN_FOR_HIM = [9]


def context(rows=None):
    a = T.parser().parse_args(["--map", "abbey", "--content", CONTENT, "--nights", NIGHTS])
    _f, rows, ctx, nights, items, _run = T.prepare(a, rows)
    return rows, ctx, nights, items


class StepsFromRows(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = E.load_rows(CONTENT, "abbey")

    def test_a_stone_step_waits_for_the_fire_level_its_row_names(self):
        arrow = self.rows["buildings"]["arrow_tower"]
        reinforce = U.fire_row(self.rows)["reinforceLevel"]
        stone = next(i for i, t in enumerate(arrow["tiers"], 1) if t.get("material") == "stone")
        self.assertLess(U.open_step(self.rows, arrow, reinforce - 1), stone)
        self.assertGreaterEqual(U.open_step(self.rows, arrow, reinforce), stone)

    def test_a_workshop_step_speeds_its_recipe_by_its_rate_scale(self):
        base = T.parse_base("refined:combiner:count=1,refined:combiner:wood=20,refined:combiner:stone=20")
        plain = T.refined_rates(self.rows, base, 1.0, "wood")["combiner"]
        rows = copy.deepcopy(self.rows)
        rows["buildings"]["combiner"]["tiers"][0]["rateScale"] = 2.0
        stepped = {k.replace("combiner:", "combiner@1:"): v for k, v in base.items()}
        fast = T.refined_rates(rows, stepped, 1.0, "wood")["combiner@1"]
        for it, v in plain.items():
            self.assertAlmostEqual(fast[it], 2 * v)

    def test_every_upgrade_plan_spends_the_same(self):
        rows, ctx, _n, _i = context()
        base = U.reach_bases(U.REACH, [8])[8]
        level = ctx["fire"][7]
        spent = {p: U.plan_base(rows, base, level, p)[1] for p in U.UPGRADED}
        self.assertGreater(spent["towers"], 0)
        for p in ("workshops", "mixed"):
            self.assertAlmostEqual(spent[p], spent["towers"], places=6, msg=p)
        self.assertEqual(U.plan_base(rows, base, level, "neither"), (base, 0.0))


class TheChoiceStaysReal(unittest.TestCase):
    def test_a_night_only_one_path_holds_fails_naming_it(self):
        night = {5: {"opens": True, "window": (0.8, 0.7), "plans": {"neither": 0.8, "towers": 1.4, "workshops": 0.7, "mixed": 1.1}}}
        bad = U.choice_is_real(night)
        self.assertTrue(any("night 5" in b and "only the towers plan" in b for b in bad), bad)

    def test_every_abbey_night_holds_by_either_path_and_falls_short_with_neither(self):
        rows, ctx, nights, items = context()
        fit = U.fit(ctx, rows, nights, U.reach_bases(U.REACH, nights), items, U.MARGIN)
        self.assertEqual(U.choice_is_real(fit), [])
        self.assertEqual(U.boss_nights(fit), OPEN_FOR_HIM)


class BossesKeepTheirLife(unittest.TestCase):
    """His 27 Nov (FTT-377): the rift ox came with 22680 life on night 6, its row's 10500 times the night's size factor 2.16; "not what we
    accepted". A night's size factor grows its rows, never a boss's life."""

    def test_the_size_factor_leaves_a_boss_row_alone(self):
        night = next(n for n in NR.SCALE if NR.SCALE[n] != 1)
        rows = [{"enemy": "rift_ox", "count": 1, "hpScale": 1.0}, {"enemy": "runner", "count": 10}]
        NR.scale_rows(night, rows)
        self.assertEqual(rows[0], {"enemy": "rift_ox", "count": 1, "hpScale": 1.0})
        self.assertEqual(rows[1]["count"], max(1, round(10 * NR.SCALE[night])))

    def test_every_abbey_boss_has_the_life_its_night_row_gives_it(self):
        live = E.load_rows(CONTENT, "abbey")
        built = {w["night"]: w for w in live["map"]["waves"]["nights"]}
        for night, (rows, _swap, _day) in NR.NIGHTS.items():
            whole = NR.add_new_kinds(night, NR.split_heavy(night, copy.deepcopy(rows)))   # the night's rows before any size factor
            # a boss is a row with an hpScale or of a kind whose row says boss; the maker sends one a count, at that life
            want = sorted((r["enemy"], r.get("hpScale", 1.0)) for r in whole for _ in range(r["count"])
                          if "hpScale" in r or live["enemies"][r["enemy"]].get("boss"))
            got = sorted((b["enemy"], b.get("hpScale", 1.0)) for b in built[night].get("bosses", []))
            self.assertEqual(got, want, f"night {night}")

    def test_the_abbey_night_9_necromancer_has_12000_life(self):
        """His answer of 28 Nov (FTT-400): 15000 to 12000. Towers alone still lose night 9 (the calculator's cliff is near 10000), so it
        stays a boss night the hero helps with (OPEN_FOR_HIM)."""
        live = E.load_rows(CONTENT, "abbey")
        night = next(w for w in live["map"]["waves"]["nights"] if w["night"] == 9)
        lives = [live["enemies"]["necromancer"]["hp"] * b.get("hpScale", 1.0) for b in night.get("bosses", []) if b["enemy"] == "necromancer"]
        self.assertEqual(lives, [12000])

    def test_the_calculator_keeps_boss_life_when_it_sizes_a_night(self):
        rows, ctx, _n, _i = context()
        n = next(w["night"] for w in rows["map"]["waves"]["nights"] if w.get("bosses"))
        bosses = {b["enemy"] for b in E.night_row(rows, n)["bosses"]}
        life = {k: l for _t, k, l, *_r in T.arrivals(rows, n, ctx["road"], 1.0, 1.0) if k in bosses}
        for _t, k, l, *_r in T.arrivals(rows, n, ctx["road"], 1.0, 2.5):
            if k in bosses:
                self.assertEqual(l, life[k], k)


if __name__ == "__main__":
    unittest.main()
