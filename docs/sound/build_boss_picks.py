#!/usr/bin/env python3
"""Cut the picked boss sounds from the bosses page into game clips, at the standard clip loudness.

Usage: build_boss_picks.py <folder with the unpacked packs> <output folder>
Picks of 7 Nov 2026: S2 (Smashed), B4 (BeltsFrozen), H3 (the bone hound landing) by Yassine, and the four roars
R1 to R4 by the design session. On 8 Nov 2026 the smash and the frozen belts left the game with the old boss
rules (see build_boss_break_picks.py; the smash lives on, slower, as boss_crush), so only the landing and the roars
are cut here. Each take of a card becomes one clip, so a card of 4 takes gives name_1 to name_4.
These are moments, not work sounds, so they sit above the standard -20 dB clip level: the roars at -12 (today's
single boss roar plays at -6 but its peak goes past full scale), the smash at -13, the frozen belts at -14, the
landing at -16. Where that pushes a short peak past the ceiling, only that peak is pressed down.
"""
import pathlib
import sys

from build_bosses import page
from build_steps import report, write_clip

# clip name, group number on the page, card number in the group, clip loudness in dB
PICKS = [
    ("boss_hound_land", 2, 3, -16),
    ("roar_bone_hound", 3, 1, -12),
    ("roar_rift_ox", 3, 2, -12),
    ("roar_bone_dragon", 3, 3, -12),
    ("roar_skull_colossus", 3, 4, -12),
]


def main():
    out = pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    groups = page()["groups"]
    for name, group, number, target in PICKS:
        pieces = groups[group][2][number]["made"]
        for i, piece in enumerate(pieces, 1):
            path = out / (f"{name}_{i}.ogg" if len(pieces) > 1 else f"{name}.ogg")
            report(path.name, write_clip(piece, path, target))


if __name__ == "__main__":
    main()
