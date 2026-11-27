"""The belt elevator row (card FTT-382): its numbers in content/buildings.json, its Book line in words.json, its two sounds,
and no second home for the numbers in the proposal file.

Run: python3 -I content/tests/test_elevator_row.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(CONTENT)
FIELDS = ["group", "displayName", "what", "level", "ring", "placement", "tiles", "cost", "buildSeconds", "hp", "countsAsBeltTiles", "maxRiseTiles"]


def load(rel):
    return json.load(open(os.path.join(REPO, rel)))


class ElevatorRow(unittest.TestCase):
    def test_the_row_has_every_field_the_rules_read(self):
        row = load("content/buildings.json").get("belt_elevator")
        self.assertIsNotNone(row, "no belt_elevator row in content/buildings.json")
        for field in FIELDS:
            self.assertIn(field, row, field)
        self.assertEqual(row["group"], "hidden")
        self.assertEqual(row["placement"], "cliff")
        self.assertEqual(row["cost"], {"wood": 20, "plank": 10})
        self.assertEqual((row["countsAsBeltTiles"], row["maxRiseTiles"], row["hp"]), (8, 4, 120))

    def test_the_book_line_is_in_words(self):
        line = load("content/words.json").get("belt_elevator")
        self.assertIsNotNone(line, "no belt_elevator line in content/words.json")
        self.assertEqual(line["displayName"], "Belt elevator")
        self.assertTrue(line["what"])

    def test_the_two_sounds_exist_with_a_clip(self):
        sounds = load("content/sounds.json")
        for section, key in (("events", "ElevatorPlaced"), ("loops", "elevator.hum")):
            self.assertIn(key, sounds[section], key)
            self.assertTrue(sounds[section][key].get("clip"), key)

    def test_the_proposal_holds_no_numbers_any_more(self):
        text = open(os.path.join(REPO, "docs/design/belt-elevator/proposal.json")).read()
        self.assertNotIn('"maxRiseTiles"', text)
        self.assertNotIn('"countsAsBeltTiles"', text)
        self.assertIn("content/buildings.json", text)


if __name__ == "__main__":
    unittest.main()
