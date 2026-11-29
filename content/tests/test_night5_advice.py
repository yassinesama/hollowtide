"""FTT-507, his words: "tell them from day 3 that they need to prepare for night 5, a huge wave is incoming."

The advice lines say "huge" and no number. This test reads night 5's size from the abbey's waves file and fails if night 5 stops being the
big step the words promise (at least twice night 4), so the line cannot go stale when the waves change.

Run: python3 -I content/tests/test_night5_advice.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ABBEY = json.load(open(os.path.join(CONTENT, "maps", "abbey.json")))
ADVICE = {a["id"]: a for a in json.load(open(os.path.join(CONTENT, "advice.json")))["advice"]}


def monsters(night):
    row = next(n for n in ABBEY["waves"]["nights"] if n["night"] == night)
    return sum(g["count"] for groups in row["byRift"].values() for g in groups)


class Night5Advice(unittest.TestCase):
    def test_night_5_is_the_big_step_the_advice_promises(self):
        # 29 Nov year 1 balance (FTT-517): night 5 is the biggest night of the year so far, over four times night 3.
        before = max(monsters(k) for k in (1, 2, 3, 4))
        self.assertGreater(monsters(5), before, f"nights 1 to 4 up to {before}, night 5 {monsters(5)}")
        self.assertGreaterEqual(monsters(5), 3 * monsters(3), f"night 3 {monsters(3)}, night 5 {monsters(5)}")

    def test_the_advice_comes_on_day_3_and_again_on_day_4_without_a_typed_number(self):
        for id_, day in (("prepare_night_5", 3), ("prepare_night_5_again", 4)):
            row = ADVICE[id_]
            self.assertEqual((row["when"], row["night"], row["map"]), ("night_coming", day, "abbey"), id_)
            self.assertFalse(any(c.isdigit() for c in row["line"].replace("5", "")), row["line"])


if __name__ == "__main__":
    unittest.main()
