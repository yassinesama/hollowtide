#!/usr/bin/env python3
"""Cut Yassine's picks from the refusals page (14 Nov 2026: "B4, R4, All the F are ok, D0,1,2") into game clips.

Usage: build_refusal_picks.py <combat packs folder> <interface packs folder> <spoken lines folder> <empty output folder>
The first three folders are build_refusals.py's. Cards are numbered from 0 on the page, so B4 is the glance, R4 the low thud,
F0 to F3 all four too-far lines, D0 to D2 the first three down lines. Levels, against clips in the game: the resisted hit sits with
the plain arrow hit at -22; the refusal, heard on many clicks, at -26, between the dry tower click (-24) and the UI click (-30.8);
the hero's lines at -14, as his alerts.
"""
import sys

out = __import__("pathlib").Path(sys.argv.pop())   # the output folder is the last argument; the page builder reads the first three

import build_choices as bc
import build_refusals as rf
from build_steps import write_clip

PICKS = {   # page group: (cards, game clip base name, target dB)
    "B": ((4,), "enemy_hit_resisted", -22.0),
    "R": ((4,), "refused", -26.0),
    "F": ((0, 1, 2, 3), "hero_far", -14.0),
    "D": ((0, 1, 2), "hero_down", -14.0),
}


def main():
    page = rf.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (cards, name, db) in PICKS.items():
        takes = [x for c in cards for x in bc.takes(groups[key][c], page)]
        for i, x in enumerate(takes, 1):
            path = out / f"{name}_{i}.ogg"
            back = write_clip(x, path, db)
            print(f"{key} {path.name:24} {len(back) / bc.RATE:4.2f} s at {db} dB", flush=True)


if __name__ == "__main__":
    main()
