"""The mine speeds he approved 29 Nov (card FTT-516): 2 stone mines feed exactly 1 mason, a coal mine covers a forge plus fire arrows, an
iron mine a forge, a silver mine stun arrows; every step digs more; and every quarry on every map has purity 1, so the rule holds everywhere.

Run: python3 -I content/tests/test_mine_supply.py
"""
import glob
import importlib.util
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
spec = importlib.util.spec_from_file_location("mine_supply", os.path.join(CONTENT, "mine_supply.py"))
ms = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ms)


class MineSupply(unittest.TestCase):
    def test_two_stone_mines_feed_exactly_one_mason(self):
        self.assertAlmostEqual(2 * ms.plain_dig("stone"), ms.draw("stone", "block"), places=6)

    def test_a_coal_mine_covers_a_forge_and_fire_arrows(self):
        self.assertGreaterEqual(ms.plain_dig("coal") + 1e-9, ms.draw("coal", "iron") + ms.draw("coal", "fire_arrow"))

    def test_an_iron_mine_covers_a_forge(self):
        self.assertGreaterEqual(ms.plain_dig("iron_ore") + 1e-9, ms.draw("iron_ore", "iron"))

    def test_a_silver_mine_covers_stun_arrows(self):
        self.assertGreaterEqual(ms.plain_dig("silver") + 1e-9, ms.draw("silver", "stun_arrow"))

    def test_each_step_digs_more_than_the_one_before(self):
        for kind, item, users, rates in ms.table():
            self.assertGreaterEqual(len(rates), 2, f"{item}: the mine needs at least one step")
            digs = [r for _, r in rates]
            self.assertEqual(digs, sorted(set(digs)), f"{item}: {digs}")

    def test_every_quarry_on_every_map_has_purity_one(self):
        odd = []
        for path in sorted(glob.glob(os.path.join(CONTENT, "maps", "*.json"))):
            for n in json.load(open(path)).get("nodes", []):
                if n.get("kind") == "quarry" and n.get("purity", 1.0) != 1.0:
                    odd.append(f'{os.path.basename(path)} {n["id"]} {n["purity"]}')
        self.assertEqual(odd, [], f"{len(odd)} quarries with purity other than 1, first: {odd[:5]}")


if __name__ == "__main__":
    unittest.main()
