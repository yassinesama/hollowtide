#!/usr/bin/env python3
"""Cut Yassine's picks from the choice pages into game clips, at the same loudness as the footsteps.

Usage: build_picks.py <folder with the unpacked packs> <output folder>
The axe, pick and dawn clips are the cuts from the pages. Two sources are cut differently, to get several takes:
the longbow recording holds several separate shots, so each shot becomes a take, and the bones recording is one
long rattle, so it gives three overlapping pieces.
"""
import pathlib
import sys

import numpy as np

from build_choices import TARGET_DB, pages, slices, takes
from build_steps import TOO_ALIKE, likeness, report, write_clip
from measure_steps import RATE, load

TARGETS = {"dawn_fanfare": -13.1}   # a moment, not a work sound: as loud as the dusk horn at volume 1.0
SHOTS = 5
SHOT_SECONDS = 0.3
SHOT_FADE = 0.1
BONES_STARTS = (0.0, 0.25, 0.5)
BONES_SECONDS = 0.6
BONES_FADE = 0.12
EDGE = 220   # samples, about 5 ms, so a cut inside the rattle does not click


def bones(path):
    x = load(path)
    made = []
    for start in BONES_STARTS:
        piece = x[int(start * RATE):][: int(BONES_SECONDS * RATE)].copy()
        piece[:EDGE] *= np.linspace(0, 1, EDGE)
        tail = int(BONES_FADE * RATE)
        piece[-tail:] *= np.linspace(1, 0, tail)
        made.append(piece)
    return made


def cuts(packs):
    every = pages(packs)
    card = lambda name, group, i: (every[name], every[name]["groups"][group][2][i])
    axe, plank = card("axe.html", 0, 2)
    pick, rock = card("pick.html", 0, 2)
    cue, fanfare = card("dawn-dusk.html", 1, 2)
    arrow, longbow = card("arrow.html", 0, 1)
    death, rattle = card("enemy-death.html", 0, 1)
    return {
        "chop_wood": takes(plank, axe),
        "pick_stone": takes(rock, pick),
        "shot_longbow": slices(longbow["files"][0], SHOTS, SHOT_SECONDS, SHOT_FADE),
        "die_bones": bones(rattle["files"][0]),
        "dawn_fanfare": takes(fanfare, cue),
    }


def main():
    packs, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    for name, pieces in cuts(packs).items():
        made = []
        for i, piece in enumerate(pieces, 1):
            path = out / (f"{name}_{i}.ogg" if len(pieces) > 1 else f"{name}.ogg")
            back = write_clip(piece, path, TARGETS.get(name, TARGET_DB))
            report(path.name, back)
            made.append(back)
        pairs = [likeness(made[i], made[j]) for i in range(len(made)) for j in range(i + 1, len(made))]
        if pairs:
            print(f"{name}: closest two clips match {max(pairs):.2f}, more than {TOO_ALIKE} would be too alike", flush=True)


if __name__ == "__main__":
    main()
