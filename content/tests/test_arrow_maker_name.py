"""The combiner is shown as Arrow maker (card FTT-370, his words 27 Nov: "rename fletcher to Arrow maker, let's keep simpler names").
The id stays combiner. The word Fletcher must appear in no text the player reads: every content/*.json (the tuning rows, the tutorial,
the tech lines) and the bar keys line of docs/CONTRACT.md.

Run: python3 -I content/tests/test_arrow_maker_name.py
"""
import glob
import json
import os
import re
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(CONTENT)
WORD = re.compile(r"\bfletchers?\b", re.I)


class ArrowMakerName(unittest.TestCase):
    def test_no_content_json_text_says_fletcher(self):
        found = []
        for path in sorted(glob.glob(os.path.join(CONTENT, "*.json"))):
            for number, line in enumerate(open(path).read().splitlines(), 1):
                if WORD.search(line):
                    found.append(f"{os.path.basename(path)}:{number}")
        self.assertEqual(found, [], "the player reads Arrow maker, not Fletcher, in " + ", ".join(found))

    def test_the_combiner_row_is_shown_as_arrow_maker_and_keeps_its_id(self):
        rows = json.load(open(os.path.join(CONTENT, "buildings.json")))
        rows = rows.get("buildings", rows) if isinstance(rows, dict) else rows
        row = rows["combiner"] if isinstance(rows, dict) else next(r for r in rows if r.get("id") == "combiner")
        self.assertEqual(row["displayName"], "Arrow maker")

    def test_the_contract_bar_keys_line_says_arrow_maker(self):
        for line in open(os.path.join(REPO, "docs", "CONTRACT.md")).read().splitlines():
            if line.startswith("Bar keys ("):
                self.assertNotRegex(line, WORD)
                self.assertIn("Arrow maker O", line)
                return
        self.fail("no Bar keys line in docs/CONTRACT.md")


if __name__ == "__main__":
    unittest.main()
