#!/usr/bin/env python3
"""Cut the build sounds picks into game clips, one clip per take of each picked card on docs/sound/build-sounds.html.

Usage: build_build_sound_picks.py <folder with the boss packs> <folder with the fire packs> <folder with the night packs> <output folder>
Picked by Yassine on 8 Nov 2026: U1 three hammer taps, V1 heavy block, B3 rattle and ting, H1 stone knock,
X2 crack and rubble, C1 thump and whoosh, F1 double flap, P2 latch (take 1 pause, take 2 unpause).
Each clip carries its game loudness, and its row in content/sounds.json plays it at volume 1:
upgrades -16 dB like placing a building, the belt refund -18 like removing one, a stone hit -14.6 like the wood hit,
a stone building broken -15, the catapult -20 like every tower shot, the banner flap -24 so many at once stay soft,
pause and unpause -28, near the button click.
"""
import pathlib
import sys

out = pathlib.Path(sys.argv.pop())   # the builder reads the three pack folders from sys.argv, so the output goes first
import build_build_sounds as bb   # noqa: E402
import build_choices as bc   # noqa: E402
from build_steps import report, write_clip   # noqa: E402

CLIPS = {   # group: (card, clip names one per take, clip loudness in dB)
    "U": (1, ["build_upgrade_plank_1.ogg", "build_upgrade_plank_2.ogg", "build_upgrade_plank_3.ogg"], -16),
    "V": (1, ["build_upgrade_stone_1.ogg", "build_upgrade_stone_2.ogg", "build_upgrade_stone_3.ogg"], -16),
    "B": (3, ["belts_refund_1.ogg", "belts_refund_2.ogg", "belts_refund_3.ogg"], -18),
    "H": (1, ["stone_hit_1.ogg", "stone_hit_2.ogg", "stone_hit_3.ogg"], -14.6),
    "X": (2, ["stone_collapse_1.ogg", "stone_collapse_2.ogg", "stone_collapse_3.ogg"], -15),
    "C": (1, ["catapult_throw_1.ogg", "catapult_throw_2.ogg"], -20),
    "F": (1, ["banner_flap_1.ogg", "banner_flap_2.ogg"], -24),
    "P": (2, ["pause.ogg", "unpause.ogg"], -28),
}


def main():
    out.mkdir(parents=True, exist_ok=True)
    page = bb.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (card, names, target) in CLIPS.items():
        takes = bc.takes(groups[key][card], page)
        assert len(takes) == len(names), f"{key}{card} has {len(takes)} takes, {len(names)} names"
        for name, x in zip(names, takes):
            report(name, write_clip(x, out / name, target))


if __name__ == "__main__":
    main()
