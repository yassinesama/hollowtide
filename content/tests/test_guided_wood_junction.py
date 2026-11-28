"""Guided wood, the step "junction" (card FTT-396, the lead 27 Nov): it passed on its first look on all three seeds because a junction that splits
was already there. It must ask for something not yet done when shown: the ballista holding wood, as the stone game's ballista step does.

Run: python3 -I content/tests/test_guided_wood_junction.py
"""
import json
import os
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


class JunctionStep(unittest.TestCase):
    def test_the_junction_step_waits_for_the_ballista_to_hold_wood(self):
        steps = {s["id"]: s for g in json.load(open(os.path.join(CONTENT, "tutorial.json")))["games"] if g["id"] == "guided-wood" for s in g["steps"]}
        self.assertEqual(steps["junction"]["pass"], {"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 1})


if __name__ == "__main__":
    unittest.main()
