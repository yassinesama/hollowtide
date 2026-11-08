#!/usr/bin/env python3
"""Cut the second wave picks into game clips, one clip per take of each picked card on docs/sound/second-wave.html.

Usage: build_second_wave_picks.py <folder with the boss packs> <folder with the fire packs> <folder with the night packs> <output folder>
Picked by Yassine on 8 Nov 2026: B2 low spring (the ballista), H1 whoosh and chain (the harpoon), R1 wood burst (the barrel
landing), K0 screech (the carrion kite's dive). The other rows wait for the page with the game moments.
Each clip carries its game loudness and plays at volume 1: tower shots and the barrel burst -20 dB like every tower shot,
the kite screech -24, a little under, since every kite dive plays it.
"""
import pathlib
import sys

out = pathlib.Path(sys.argv.pop())   # the builder reads the three pack folders from sys.argv, so the output goes first
import build_second_wave as sw   # noqa: E402
import build_choices as bc   # noqa: E402
from build_steps import report, write_clip   # noqa: E402

CLIPS = {   # group: (card, clip names one per take, clip loudness in dB)
    "B": (2, ["ballista_shot_1.ogg", "ballista_shot_2.ogg"], -20),
    "H": (1, ["harpoon_shot_1.ogg", "harpoon_shot_2.ogg"], -20),
    "R": (1, ["barrel_burst_1.ogg", "barrel_burst_2.ogg", "barrel_burst_3.ogg"], -20),
    "K": (0, ["kite_screech_1.ogg", "kite_screech_2.ogg"], -24),
}


def main():
    out.mkdir(parents=True, exist_ok=True)
    page = sw.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (card, names, target) in CLIPS.items():
        takes = bc.takes(groups[key][card], page)
        assert len(takes) == len(names), f"{key}{card} has {len(takes)} takes, {len(names)} names"
        for name, x in zip(names, takes):
            report(name, write_clip(x, out / name, target))


if __name__ == "__main__":
    main()
