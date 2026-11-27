"""The shield giant's row (card shield-giant-big-dome, his 26 Nov words: "the giant shield is kind of useless ... double or triple the
shield area, so many monsters can be protected ... add fewer of them but way more tanky", then "triple their life, divide their
numbers by 3, walk 50 percent faster"). Old row: hp 600, speed 1.4, dome 3.2 tiles wide for 10 monsters, gathering from 7 tiles.

Run: python3 -I content/tests/test_shield_giant.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


class ShieldGiant(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(os.path.join(CONTENT, "enemies.json")) as f:
            cls.row = json.load(f)["shield_husk"]

    def test_three_times_the_life_half_again_the_speed(self):
        self.assertEqual(self.row["hp"], 1800)
        self.assertAlmostEqual(self.row["speed"], 2.1)

    def test_a_dome_two_and_a_half_times_wider_for_three_times_the_pack(self):
        self.assertGreaterEqual(self.row["domeRadiusTiles"], 2.5 * 3.2)
        self.assertGreaterEqual(self.row["domeCapacity"], 30)
        self.assertGreaterEqual(self.row["domeGatherTiles"], 14)

    def test_giants_keep_apart_so_their_domes_overlap_little(self):
        self.assertGreaterEqual(self.row["keepApartTiles"], 1.5 * self.row["domeRadiusTiles"])   # card shield-giant-spread

    def test_its_card_says_how_many_it_shelters(self):
        self.assertIn(f"up to {self.row['domeCapacity']} monsters", self.row["special"])


if __name__ == "__main__":
    unittest.main()
