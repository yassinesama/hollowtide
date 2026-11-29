"""A night row's own "strength" (29 Nov, his year 2 hard mode) is read by the calculator the way the rules read it
(sim/Game/Parts/Sim.Waves.cs NightStrength): nightlyStrength to the power n minus 1, times the night's own strength when it has one.

Run: python3 -I content/tests/test_night_strength.py
"""
import os
import sys
import unittest

CONTENT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, CONTENT)

import economy as E  # noqa: E402


def rows(nightly, nights):
    return {"map": {"waves": {"nightlyStrength": nightly, "nights": nights}}, "waves": {}}


class NightStrength(unittest.TestCase):
    def test_a_night_with_its_own_strength_multiplies_the_product(self):
        r = rows(1.1, [{"night": 3, "strength": 2.0}])
        self.assertAlmostEqual(E.strength_of(r, 3), 1.1 * 1.1 * 2.0, places=6)

    def test_a_night_without_it_keeps_the_product(self):
        r = rows(1.1, [{"night": 3, "strength": 2.0}, {"night": 4}])
        self.assertAlmostEqual(E.strength_of(r, 4), 1.1 ** 3, places=6)


if __name__ == "__main__":
    unittest.main()
