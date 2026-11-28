"""One mine feeds one of each user of its ore (card FTT-376): the plain mine digs at least what one of each user takes, and each step digs more.

Run: python3 -I content/tests/test_mine_supply.py
"""
import importlib.util
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
spec = importlib.util.spec_from_file_location("mine_supply", os.path.join(CONTENT, "mine_supply.py"))
ms = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ms)


class MineSupply(unittest.TestCase):
    def test_the_plain_mine_covers_one_of_each_user(self):
        for kind, item, users, rates in ms.table():
            need = sum(r for _, r in users)
            self.assertGreaterEqual(rates[0][1] + 1e-9, need, f"{item}: a plain mine digs {rates[0][1]:.2f} a second, one of each user takes {need:.2f}")

    def test_coal_has_its_three_users(self):
        rows = {item: users for _, item, users, _ in ms.table()}
        self.assertEqual(len(rows["coal"]), 3, rows["coal"])

    def test_each_step_digs_more_than_the_one_before(self):
        for kind, item, users, rates in ms.table():
            self.assertGreaterEqual(len(rates), 2, f"{item}: the mine needs at least one step")
            digs = [r for _, r in rates]
            self.assertEqual(digs, sorted(set(digs)), f"{item}: {digs}")


if __name__ == "__main__":
    unittest.main()
