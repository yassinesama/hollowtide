#!/usr/bin/env python3
"""Build docs/sound/towers.html: the belt sound, and how loud the towers sit against each other.

Usage: build_towers.py <folder with the unpacked loop pack>
Belt cards are loops repeated for 8 s and levelled like every other page. Tower cards are not levelled: each one
is 8 s of the same fight, mixed at the levels the game would play, so the cards differ in balance.
"""
import json
import pathlib
import random
import sys

import numpy as np

from build_choices import CC0, build
from build_footsteps import loudest_tenth
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
AUDIO = ROOT / "unity/Assets/Hollowtide/Art/Audio"
LOOP_SECONDS = 8.0
FIGHT_SECONDS = 8.0
EVEN_DB = -20.0     # every tower shot on the "all even" card
BIG_DB = -15.0      # the two slow towers on the third card
THROW_PITCH = 0.6   # the catapult row plays the whoosh low
HIT_DELAY = 0.9     # seconds between the throw and the stone landing
LONGBOW = [f"shot_longbow_{i}.ogg" for i in range(1, 6)]
LOOPS = "rubberduck, 30 CC0 SFX loops, https://opengameart.org/content/30-cc0-sfx-loops"
# name, row in the sound table, shots per second, how many towers, seconds after the shot, pitch, is it a slow big tower
TOWERS = [
    ("Arrow, 2 towers", "ShotFired.arrow", 1.0, 2, 0.0, 1.0, False),
    ("Flame", "ShotFired.flame", 1.0, 1, 0.0, 1.0, False),
    ("Frost", "ShotFired.frost", 1.0, 1, 0.0, 1.0, False),
    ("Tesla", "ShotFired.arc", 1.0, 1, 0.0, 1.0, False),
    ("Holy", "ShotFired.holyPulse", 0.5, 1, 0.0, 1.0, True),
    ("Catapult throw", "ShotFired.rock", 0.5, 1, 0.0, THROW_PITCH, False),
    ("Catapult landing", "Hit.rock", 0.5, 1, HIT_DELAY, 1.0, True),
]


def loudness(x):
    return 20 * np.log10(loudest_tenth(x))


def loop(path):
    x = load(path)
    return np.tile(x, int(LOOP_SECONDS * RATE / len(x)) + 1)[: int(LOOP_SECONDS * RATE)]


def pitched(x, pitch):
    if pitch == 1.0:
        return x
    return np.interp(np.arange(0, len(x) - 1, pitch), np.arange(len(x)), x)


def rows():
    """For each tower: its clips, and how loud each clip plays in the game today."""
    table = json.loads((ROOT / "content/sounds.json").read_text())
    defaults = table["defaults"]["volume"]
    found = []
    for name, key, rate, count, delay, pitch, big in TOWERS:
        row = table["events"][key]
        names = [row["clip"]] if isinstance(row["clip"], str) else row["clip"]
        volume = row.get("volume", defaults)
        clips = [load(AUDIO / n) for n in names]
        today = [loudness(c) + 20 * np.log10(volume) for c in clips]
        found.append(dict(name=name, rate=rate, count=count, delay=delay, pitch=pitch, big=big, clips=clips, today=today))
    return found


def fight(towers, want):
    """The same 8 s for every card: want(tower, today dB) says how loud that shot plays."""
    dice = random.Random(7)
    mix = np.zeros(int((FIGHT_SECONDS + 2) * RATE))
    for t in towers:
        for _ in range(t["count"]):
            at = dice.random() * 1 / t["rate"]
            while at < FIGHT_SECONDS:
                i = dice.randrange(len(t["clips"]))
                gain = 10 ** ((want(t, t["today"][i]) - loudness(t["clips"][i])) / 20)
                x = pitched(t["clips"][i], t["pitch"]) * gain
                start = int((at + t["delay"]) * RATE)
                mix[start:start + len(x)] += x[: len(mix) - start]
                at += 1 / t["rate"]
    return mix[: int(FIGHT_SECONDS * RATE)]


def bars(towers):
    """One line per tower, one bar per card, so the difference shows without listening."""
    lowest, highest = -32.0, -8.0
    lines = []
    for t in towers:
        today = float(np.mean(t["today"]))
        target = BIG_DB if t["big"] else EVEN_DB
        cells = "".join(
            f'<span class="bar" style="width:{(v - lowest) / (highest - lowest) * 100:.0f}%;background:{c}"></span><span class="val">{v:.0f}</span>'
            for v, c in ((today, "#8b939d"), (EVEN_DB, "#2fa35a"), (target, "#c98a3c"))
        )
        lines.append(f'<div class="row"><span class="who">{t["name"]}</span><span class="bars">{cells}</span></div>')
    style = ('<style>.row{display:flex;gap:10px;align-items:center;padding:5px 0;border-bottom:1px solid #2d343d}.who{width:150px;flex:none;font-size:15px}'
             '.bars{flex:1;display:grid;grid-template-columns:1fr auto;gap:2px 6px;align-items:center}.bar{height:9px;border-radius:4px;display:block}.val{font-size:12px;color:#aab2bc}'
             '.key{display:flex;gap:14px;flex-wrap:wrap;font-size:14px;color:#cfd3d8;margin:0 0 6px}.key i{display:inline-block;width:12px;height:12px;border-radius:3px;margin-right:5px}</style>')
    key = ('<div class="key"><span class="tip" tabindex="0">Loudness in the game<span class="pop">A longer bar is louder, and the number is in dB, the unit of loudness. '
           'Closer to zero is louder: 6 dB more sounds like a clear step up. Example: -14 is louder than -20.</span></span>'
           '<span><i style="background:#8b939d"></i>T0 today</span><span><i style="background:#2fa35a"></i>T1 all even</span><span><i style="background:#c98a3c"></i>T2 big towers louder</span></div>')
    return style + key + "".join(lines) + '<div style="height:12px"></div>'


def page(packs):
    towers = rows()
    today = fight(towers, lambda t, db: db)
    even = fight(towers, lambda t, db: EVEN_DB)
    big = fight(towers, lambda t, db: BIG_DB if t["big"] else EVEN_DB)
    scale = 0.9 / max(np.abs(m).max() for m in (today, even, big))   # one scale for all three, so they stay comparable
    mixed = "Six towers firing at their real speed for 8 s, mixed at the levels the game would play."
    run = dict(title="Belts and towers", seconds=LOOP_SECONDS, fade=0.2, play="Play 8 s", then=[
        ("Tesla shot already fixed", "The tesla shot was about 13 dB under the arrow, near silent. As a plain fix it now plays as loud as the arrow, and card T0 includes that."),
        ("Tesla idle crackle", "The table lists a crackle for a fed tesla tower, but the game never plays it yet, and the clip is almost silent. It needs fixing the day the game starts playing it."),
        ("Belt volume comes after", "Belt cards are louder here than in the game, so you can judge the sound. Today the belt plays at about -36 dB, and it is set again after your pick: a belt runs all the time, so it must stay under everything else."),
    ], sub="Pick one B for the belt and one T for the towers. Nothing here is in the game yet, and nobody has listened: the words on each card come from the pack names. Hover or tap a name for the source.",
        above={"T": bars(towers)},
        groups=[("B", "Belt: what you hear while items move", [
            dict(name="Today", line="Electric buzz", made=[loop(AUDIO / "belt_hum.ogg")], source="Electric Buzz, OpenGameArt node 108273", licence=CC0),
            dict(name="Rolling", line="Something rolling, steady", made=[loop(packs / "rolling.ogg")], source=LOOPS, licence=CC0),
            dict(name="Low machine", line="Deep, moves a little", made=[loop(packs / "machine_08.ogg")], source=LOOPS, licence=CC0),
            dict(name="Pump", line="A steady working beat", made=[loop(packs / "pump_02.ogg")], source=LOOPS, licence=CC0),
            dict(name="Low hum", line="A soft low bed", made=[loop(packs / "ambient_03.ogg")], source=LOOPS, licence=CC0),
        ]), ("T", "Towers: how loud each one sits", [
            dict(name="Today", line="Holy and flame on top", made=[today * scale], raw=True, source=mixed, licence=CC0, note=" Levels as they are now."),
            dict(name="All even", line="Every shot at -20 dB", made=[even * scale], raw=True, source=mixed, licence=CC0, note=" No tower stands out, so you tell them apart by sound only."),
            dict(name="Big towers louder", line="Holy and catapult landing at -15 dB", made=[big * scale], raw=True, source=mixed, licence=CC0, note=" These two fire every 2 s, so they can be louder without tiring the ear."),
        ])])
    return run


def main():
    build(page(pathlib.Path(sys.argv[1])), "towers.html")


if __name__ == "__main__":
    main()
