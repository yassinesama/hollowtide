#!/usr/bin/env python3
"""Cut the picked sounds of the boss breaks page into game clips, at a set clip loudness.

Usage: build_boss_break_picks.py <folder with the boss packs> <folder with the fire packs> <output folder>
Picks of 8 Nov 2026 by Yassine: D1 (FireBreath), F3 (CaughtFire), C3 (a burnt wall or building falls),
O2 (ChargeStarted), W2 (ChargeHit), S1 (GroundCrushed). Each take of a card becomes one clip, name_1, name_2...
Also makes fire_burning_loop.ogg, the quiet loop near burning things, from the same fireplace recording as F3:
8 s of it, with its last second faded into its first so it repeats without a click.
Loudness: the boss moments sit above the standard -20 dB like the 7 Nov boss clips; CaughtFire sits lower
because a breath can light a whole row of walls at once.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_boss_breaks import page
from build_steps import report, write_clip
from measure_steps import RATE, load

# clip name, group number on the page, card number in the group, clip loudness in dB
PICKS = [
    ("boss_fire_breath", 0, 1, -14),
    ("fire_caught", 1, 3, -18),
    ("burnt_collapse", 2, 3, -16),
    ("boss_charge", 3, 2, -14),
    ("boss_charge_hit", 4, 2, -14),
    ("boss_crush", 5, 1, -13),
]
LOOP_FROM, LOOP_SECONDS, LOOP_JOIN = 2.0, 8.0, 1.0


def loop(x):
    """A piece that repeats cleanly: its tail fades out while the same length from before its start fades in."""
    join = int(LOOP_JOIN * RATE)
    first = int(LOOP_FROM * RATE)
    body = x[first:first + int(LOOP_SECONDS * RATE)].copy()
    before = x[first - join:first]
    ramp = np.linspace(0, 1, join)
    body[-join:] = body[-join:] * (1 - ramp) + before * ramp
    return body


def main():
    out = pathlib.Path(sys.argv[3])
    out.mkdir(parents=True, exist_ok=True)
    data = page()
    for name, group, number, target in PICKS:
        pieces = bc.takes(data["groups"][group][2][number], data)
        for i, piece in enumerate(pieces, 1):
            path = out / (f"{name}_{i}.ogg" if len(pieces) > 1 else f"{name}.ogg")
            report(path.name, write_clip(piece, path, target))
    fireplace = load(pathlib.Path(sys.argv[2]) / "fireplace/fireplace.wav")
    path = out / "fire_burning_loop.ogg"
    report(path.name, write_clip(loop(fireplace), path, -20))


if __name__ == "__main__":
    main()
