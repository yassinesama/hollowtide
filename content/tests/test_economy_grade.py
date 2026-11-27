"""The calculator's grade (card FTT-342 calculator-final, his words 27 Nov: "I play a full abbey game, it does a prediction and sees how
bad or good it did"). The fixture is the first three nights of his two-gates game of 26 Nov (his orders and the game's samples, cut at
the dawn of day 4); its .nights.jsonl is the replay's night by night file in the shape agreed with card FTT-343 (one NightResult a line).
Until FTT-343 writes it from the replay, its numbers are made by hand, with night 2 played twice and night 3 lost.

Run: python3 -I content/tests/test_economy_grade.py
"""
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)
FIX = os.path.join(CONTENT, "tests", "fixtures", "grade", "two-gates-3-nights")

import economy_grade as G  # noqa: E402
import economy_time as T  # noqa: E402
import economy as E  # noqa: E402


class Grade(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.g = G.grade_run(FIX + ".jsonl", FIX + ".nights.jsonl", content=CONTENT)

    def test_one_row_per_night_he_played_matched_by_number(self):
        self.assertEqual([r["night"] for r in self.g["nights"]], [1, 2, 3])
        self.assertEqual(self.g["map"], "two-gates")

    def test_the_prediction_is_on_his_own_base_that_night(self):
        rows = E.load_rows(CONTENT, "two-gates")
        bases = T.base_from_run(FIX + ".jsonl", rows)[0]
        for r in self.g["nights"]:
            self.assertEqual(r["base"], bases[r["night"]])

    def test_the_log_reader_reads_what_happened(self):
        n1, n2, n3 = self.g["nights"]
        self.assertEqual((n1["fire_lost"], n1["leaked"], n1["tries"]), (0.0, 0, 1))
        self.assertEqual((n2["fire_lost"], n2["leaked"], n2["tries"], n2["walls_lost"], n2["buildings_lost"]), (120 / 500, 4, 2, 3, 1))
        self.assertEqual(n2["ammo"], {"wood": 120})
        self.assertTrue(n3["lost"])
        self.assertEqual(n3["leaked"], 31)

    def test_a_plain_verdict_each_night(self):
        n1, n2, n3 = self.g["nights"]
        self.assertEqual(n1["happened"], "held")
        self.assertEqual(n2["happened"], "hurt")
        self.assertEqual(n3["happened"], "fell")
        for r in self.g["nights"]:
            self.assertIn(r["predicted"], ("held", "hurt", "fell"))
            self.assertTrue(r["verdict"].startswith(f"Night {r['night']}: "))
            self.assertIn("calculator", r["verdict"])


if __name__ == "__main__":
    unittest.main()
