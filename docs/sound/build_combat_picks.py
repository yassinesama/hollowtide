#!/usr/bin/env python3
"""Cut Yassine's picks from the combat sounds page (14 Nov 2026: A1, H3, W3) into game clips, one file per take.

Usage: build_combat_picks.py <folder from fetch_oga.py, as for build_combat_sounds.py> <empty output folder>
Each pick is the same takes the page plays, levelled to the dB below and written as .ogg with a fresh .meta, so the folder can be
copied straight into unity/.../Art/Audio. Rows use volume 1.0, so the level is baked into the clip. Against clips in the game:
a tower's arrow shot is -20; an arrow landing sits a little under it at -22, since a volley lands many at once; the hero's
blade hit is his own blow, -18; the swing, heard on every swing hit or miss, -20.
"""
import sys

out = __import__("pathlib").Path(sys.argv.pop())   # the output folder is the last argument; the page builder reads the first

import build_choices as bc
import build_combat_sounds as cs
from build_steps import write_clip

CLIPS = {   # page group: (card, game clip base name, target dB)
    "A": (1, "enemy_hit_arrow", -22.0),   # A1 Thunk into bone
    "H": (3, "enemy_hit_blade", -18.0),   # H3 Heavy chop
    "W": (3, "melee_swing", -20.0),       # W3 Short swish
}


def main():
    page = cs.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (card, name, db) in CLIPS.items():
        takes = bc.takes(groups[key][card], page)
        for i, x in enumerate(takes, 1):
            path = out / f"{name}_{i}.ogg"
            back = write_clip(x, path, db)
            print(f"{key}{card} {path.name:22} {len(back) / bc.RATE:4.2f} s at {db} dB", flush=True)


if __name__ == "__main__":
    main()
