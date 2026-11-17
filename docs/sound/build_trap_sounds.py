#!/usr/bin/env python3
"""Make the volley tower and stake trap clips (17 Nov 2026, content 5c9bd09 put both in the game).

Usage: build_trap_sounds.py <packs folder from fetch_oga.py> [<output folder, default Art/Audio>]
Built from clips already in the game (the longbow shots, the arrow in an enemy, the blade chop, the wall thuds and
cracks) and two CC0 pack sounds already in CREDITS.md (Kenney's creaks from 50-rpg-sound-effects). Not picked by ear.
- volley_shot: five or six bow releases inside a quarter second, one tower loosing its volley of 12 arrows.
- volley_land: arrows coming down over half a second, thunks in the ground and in bodies.
- trap_sprung: a stake going in, a wood knock under a short chop.
- trap_pushed: wood grinding along the ground, a shield husk shoving the stakes.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import load

P = pathlib.Path(sys.argv[1])
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
OUT = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else AUDIO
KEN = P / "50-rpg-sound-effects/RPGsounds_Kenney/OGG"


def clip(name, x, db, seconds, fade=0.12):
    report(name, write_clip(bc.trim(start(x), seconds, fade), OUT / name, db))


def main():
    rng = np.random.default_rng(58)
    bows = [load(AUDIO / ("shot_longbow_%d.ogg" % i)) for i in range(1, 6)]
    arrows = [load(AUDIO / ("enemy_hit_arrow_%d.ogg" % i)) for i in range(1, 5)]
    thuds = [load(AUDIO / ("wall_hit_wood_%d.ogg" % i)) for i in range(1, 5)]
    for n in (1, 2):
        clip("volley_shot_%d.ogg" % n, mix([(speed(bows[rng.integers(5)], rng.uniform(0.9, 1.12)), rng.uniform(0, 0.25), rng.uniform(0.6, 1.0)) for _ in range(5 + n)], 1.0), -16, 1.0, 0.3)
        land = [(speed(arrows[rng.integers(4)], rng.uniform(0.85, 1.2)), rng.uniform(0, 0.5), rng.uniform(0.5, 1.0)) for _ in range(9)]
        land += [(speed(thuds[rng.integers(4)], rng.uniform(1.3, 1.6)), rng.uniform(0, 0.5), rng.uniform(0.2, 0.4)) for _ in range(4)]
        clip("volley_land_%d.ogg" % n, mix(land, 1.0), -17, 1.0, 0.3)
    blades = [load(AUDIO / ("enemy_hit_blade_%d.ogg" % i)) for i in range(1, 4)]
    for n in (1, 2, 3):
        clip("trap_sprung_%d.ogg" % n, mix([(thuds[n], 0, 0.8), (speed(blades[n - 1], 1.15), 0.01, 1.0)], 0.6), -17, 0.6)
    for n in (1, 2):
        clip("trap_pushed_%d.ogg" % n, speed(load(KEN / ("creak%d.ogg" % n)), 0.8), -20, 1.2, 0.3)


if __name__ == "__main__":
    main()
