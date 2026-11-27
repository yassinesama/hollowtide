"""The calculator knows every building, item and unit from its own row (card calculator-covers-all; his words, 27 Nov: adding one new
building to our list must make it visible to the calculator; if no prediction can be worked out from its row, a test fails saying what
is missing. Always start from the materials: what can be pumped, capped by maxByLevel such as 6 lumber camps, what is stored, what is
spent, and how much damage that buys).

A row's role (tower, gatherer, refiner, store, ...) is read from the row's own words (economy.py ROLES), never from its name. A row
no role knows, or a role missing a word it needs, fails here with the row and the word. Then the gather limit and the store's stock
enter the night's numbers.

Run: python3 -I content/tests/test_economy_coverage.py
"""
import copy
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)

import economy as E  # noqa: E402
import economy_time as T  # noqa: E402


def night(base, n=1, map_name="abbey"):
    a = T.parser().parse_args(["--map", map_name, "--content", CONTENT, "--nights", f"{n}-{n}", "--base", base])
    _f, _rows, ctx, _nights, items, _run = T.prepare(a)
    return T.Night(ctx, n, T.parse_base(base), items), ctx


class EveryRowHasARole(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = E.load_rows(CONTENT, "abbey")

    def test_today_every_row_is_known(self):
        self.assertEqual(E.uncovered(self.rows), [])

    def test_every_building_gets_a_role_from_its_words(self):
        roles = E.coverage(self.rows)
        for tid, b in self.rows["buildings"].items():
            if isinstance(b, dict) and not b.get("retired") and tid != "walls":
                self.assertTrue(roles[("buildings", tid)][0], tid)
        for tid in self.rows["buildings"]["walls"]:
            self.assertEqual(roles[("walls", tid)][0], "wall")

    def test_a_new_kind_with_no_role_fails_with_its_name_and_the_word(self):
        rows = copy.deepcopy(self.rows)
        rows["buildings"]["windmill"] = {"kind": "windmill", "displayName": "Windmill", "level": 1}
        bad = E.uncovered(rows)
        self.assertEqual(len(bad), 1, bad)
        self.assertIn("windmill", bad[0])
        self.assertIn("kind", bad[0])

    def test_a_known_role_missing_a_word_names_it(self):
        rows = copy.deepcopy(self.rows)
        rows["buildings"]["bare_tower"] = {"kind": "tower", "displayName": "Bare tower", "range": 5}
        bad = E.uncovered(rows)
        self.assertTrue(any("bare_tower" in b and "feeds" in b for b in bad), bad)

    def test_an_item_nothing_pumps_or_makes_fails(self):
        rows = copy.deepcopy(self.rows)
        rows["items"]["gold"] = {"name": "Gold", "raw": False, "level": 1}
        rows["items"]["amber"] = {"name": "Amber", "raw": True, "level": 1}
        bad = E.uncovered(rows)
        self.assertTrue(any("gold" in b and "recipe" in b for b in bad), bad)
        self.assertTrue(any("amber" in b and "nodeKinds" in b for b in bad), bad)

    def test_a_unit_no_barracks_sends_fails(self):
        rows = copy.deepcopy(self.rows)
        rows["units"]["monk"] = {"displayName": "Monk", "hp": 50, "damage": 3}
        bad = E.uncovered(rows)
        self.assertTrue(any("monk" in b and "garrison" in b for b in bad), bad)


class LimitsAndStores(unittest.TestCase):
    def test_the_gather_limit_caps_the_camps(self):
        rows = E.load_rows(CONTENT, "abbey")
        _name, camp = E.camp_row(rows)
        nt, ctx = night("arrow_tower=4,camps=20,belt_camps=20")
        fire = ctx["fire"][0]
        cap = E.gather_cap(camp, fire)
        self.assertLess(cap, 20)
        self.assertEqual(nt.base["camps"], cap)
        self.assertEqual(nt.base["belt_camps"], cap)
        same, _ctx = night(f"arrow_tower=4,camps={cap},belt_camps={cap}")
        self.assertAlmostEqual(nt.made, same.made)

    def test_a_store_on_the_tower_belt_gives_its_stock_through_the_night(self):
        rows = E.load_rows(CONTENT, "abbey")
        name, store = next((k, b) for k, b in rows["buildings"].items() if E.role(b) == "store")
        plain, ctx = night("arrow_tower=4,camps=4,belt_camps=4")
        stored, _ctx = night(f"arrow_tower=4,camps=4,belt_camps=4,store:{name}=1")
        wood = ctx["wood"]
        seconds = ctx["cal"].night_seconds(1)
        want = min(store["storeMax"] / seconds, store["itemsPerSecond"])
        self.assertAlmostEqual(stored.supply[wood] - plain.supply[wood], want, places=6)
        self.assertLessEqual(stored.deliver_share(), plain.deliver_share())


if __name__ == "__main__":
    unittest.main()
