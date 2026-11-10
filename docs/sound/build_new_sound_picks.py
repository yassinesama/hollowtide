"""Cut Yassine's picks from the new sounds page (10 Nov 2026) into game clips, each takes its own file.

Usage: build_new_sound_picks.py <first folder of build_new_sounds.py> <second folder> <empty output folder>
Each pick is the same takes the page plays, levelled to the dB below and written as .ogg with a fresh .meta, so the
folder can be copied straight into unity/.../Art/Audio. The game level is the clip's loudness times the row volume,
and every row here uses volume 1.0, so the level is baked into the clip. Levels, against clips already in the game:
the dusk horn is -13.1 and a boss death (die_big at volume 1) -6.9; a fire arrow and a burning shield sit a little
over the tower shots (-20) at -18; the raise is one call per raise at -15; the necromancer's death -10, a boss but
under die_big; the rift call -14, by the dusk horn; the dry click -24, over the UI click (-30.8) so it nags but stays small.
"""
import sys

out = __import__("pathlib").Path(sys.argv.pop())   # the output folder is the last argument; the page builder reads the first two

import build_choices as bc
import build_new_sounds as ns
from build_steps import write_clip

CLIPS = {   # page group: (card, game clip base name, target dB)
    "F": (1, "fire_arrow", -18.0),
    "S": (0, "shield_burnt", -18.0),
    "R": (1, "corpse_raise", -15.0),
    "N": (2, "necromancer_death", -10.0),
    "W": (3, "rift_woke", -14.0),
    "E": (2, "tower_dry", -24.0),
}


def main():
    page = ns.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (card, name, db) in CLIPS.items():
        takes = bc.takes(groups[key][card], page)
        for i, x in enumerate(takes, 1):
            path = out / (f"{name}_{i}.ogg" if len(takes) > 1 else f"{name}.ogg")
            back = write_clip(x, path, db)
            print(f"{key}{card} {path.name:28} {len(back) / bc.RATE:4.2f} s at {db} dB", flush=True)


if __name__ == "__main__":
    main()
