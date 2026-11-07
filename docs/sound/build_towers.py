#!/usr/bin/env python3
"""Build docs/sound/towers.html: how loud the towers sit against each other.

Usage: build_towers.py
Tower cards are not levelled: each one is 8 s of the same fight, mixed at the levels the game would play, so the
cards differ in balance. The belt cards left this page once the belt was picked: the clip they called Today is gone.
"""
import json
import pathlib
import random

import numpy as np

from build_choices import CC0, build
from build_footsteps import loudest_tenth
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
AUDIO = ROOT / "unity/Assets/Hollowtide/Art/Audio"
FIGHT_SECONDS = 8.0
EVEN_DB = -20.0     # every tower shot on the "all even" card
BIG_DB = -10.0      # the two slow towers on the third card
SMALL_DB = -25.0    # the others on the third card: 15 dB under the big ones, three times the first 5 dB step
THROW_PITCH = 0.6   # the catapult row plays the whoosh low
HIT_DELAY = 0.9     # seconds between the throw and the stone landing
LONGBOW = [f"shot_longbow_{i}.ogg" for i in range(1, 6)]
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
        target = BIG_DB if t["big"] else SMALL_DB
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
           '<span><i style="background:#8b939d"></i>T0 today</span><span><i style="background:#2fa35a"></i>T1 all even</span><span><i style="background:#c98a3c"></i>T2 big towers on top</span></div>')
    return style + key + "".join(lines) + '<div style="height:12px"></div>'


def numbers(mix, towers, want):
    """The card's line: the whole fight on average, then the towers that move most, all as the game would play them."""
    average = 10 * np.log10(np.mean(mix ** 2))
    named = {t["name"]: want(t, float(np.mean(t["today"]))) for t in towers}
    return f'Whole fight {average:.0f} dB. Holy {named["Holy"]:.0f}, arrow {named["Arrow, 2 towers"]:.0f}, landing {named["Catapult landing"]:.0f}'


def page():
    towers = rows()
    keep = lambda t, db: db
    flat = lambda t, db: EVEN_DB
    apart = lambda t, db: BIG_DB if t["big"] else SMALL_DB
    today, even, big = fight(towers, keep), fight(towers, flat), fight(towers, apart)
    scale = 0.9 / max(np.abs(m).max() for m in (today, even, big))   # one scale for all three, so they stay comparable
    mixed = "Six towers firing at their real speed for 8 s, mixed at the levels the game would play."
    run = dict(title="Tower loudness", seconds=FIGHT_SECONDS, fade=0.2, play="Play 8 s", then=[
        ("Why the numbers moved", "You said the three cards sounded the same. They were three different files, but the gap was too small for a phone speaker. Card T2 now keeps its towers 15 dB apart instead of 5, three times the step."),
        ("T0 cannot move", "Card T0 is what the game plays today, so its numbers stay true. If T0 and T1 still sound alike to you, then today's balance is already close to even and T1 is not worth changing anything for."),
        ("Bigger than it needs to be", "T2 is a big step on purpose, so you can hear which way you like it. The final numbers would sit between T1 and T2. The catapult landing needs its peak softened to reach -10 dB, and that is my job after your pick."),
        ("Tesla shot already fixed", "The tesla shot was about 13 dB under the arrow, near silent. As a plain fix it now plays as loud as the arrow, and card T0 includes that."),
        ("Tesla idle crackle", "The table lists a crackle for a fed tesla tower, but the game never plays it yet, and the clip is almost silent. It needs fixing the day the game starts playing it."),
    ], sub="Pick one T. Each card is the same 8 s fight, only the balance changes. Nothing here is in the game yet. Hover or tap a name for what it is.",
        above={"T": bars(towers)},
        groups=[("T", "Towers: how loud each one sits", [
            dict(name="Today", line=numbers(today, towers, keep), made=[today * scale], raw=True, source=mixed, licence=CC0, note=" Levels as they are now."),
            dict(name="All even", line=numbers(even, towers, flat), made=[even * scale], raw=True, source=mixed, licence=CC0, note=" No tower stands out, so you tell them apart by sound only."),
            dict(name="Big towers on top", line=numbers(big, towers, apart), made=[big * scale], raw=True, source=mixed, licence=CC0, note=" Holy and the catapult landing are 15 dB over the rest, and fire every 2 s."),
        ])])
    return run


def main():
    build(page(), "towers.html")


if __name__ == "__main__":
    main()
