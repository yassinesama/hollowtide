#!/usr/bin/env python3
"""The Bone Clogger's skulls (19 Nov 2026, sim rules 86): it throws a skull onto one of our belts as junk (JunkThrown,
83, lands at once, placed on the belt piece), and a skull that rides to a belt's open end falls off (JunkDropped, 84).

Usage: build_clogger.py     writes junk_thrown_1 to 3.ogg, junk_dropped_1 to 2.ogg and clogger_chatter.ogg into the game's audio folder
The chatter (no sim event, sim 19 Nov: a loop near it while it lives) is bursts of fast teeth clicks with quiet gaps, a
6 s loop whose end runs straight into its start.
Stand-ins until Yassine picks, made from numbers and the game's own bones (die_bones_1, AntumDeluge, Bones 2, CC0):
the throw is a short whoosh and a hollow skull knock on wood with a little rattle; the drop is a knock on the ground and
a bounce. Nobody has listened.
"""
import pathlib

import numpy as np

from build_steps import even, report, write_clip
from measure_steps import RATE, load

AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
LEVEL = {"thrown": -19, "dropped": -21, "chatter": -24}   # the throw level with a tower shot, the drop a touch softer, the chatter under both: it runs all the time near one


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def place(out, x, at, g=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    if n > 0:
        out[s:s + n] += g * x[:n]


def whoosh(rng, seconds=0.18):
    t = t_of(seconds)
    n = np.convolve(rng.standard_normal(len(t)), np.ones(14) / 14, mode="same")
    return (n * np.sin(np.pi * t / seconds) ** 2).astype(np.float32)


def knock(rng, f, seconds=0.12, hollow=1.0):
    """A skull on wood: a short hollow tone with a click on top."""
    t = t_of(seconds)
    x = (np.sin(2 * np.pi * f * t) + 0.6 * hollow * np.sin(2 * np.pi * f * 1.58 * t)) * np.exp(-t / 0.025)
    click = rng.standard_normal(len(t)) * np.exp(-t / 0.002)
    return (x + 0.5 * click).astype(np.float32)


def thrown(rng, bones, k):
    out = np.zeros(int(0.55 * RATE), np.float32)
    place(out, whoosh(rng), 0, 0.5)
    hit = 0.14 + rng.uniform(-0.01, 0.01)
    place(out, knock(rng, rng.uniform(420, 520)), hit)
    place(out, knock(rng, rng.uniform(520, 640), hollow=0.5), hit + 0.07, 0.35)   # a small second tap as it settles
    s = int(rng.uniform(0.1, 0.3) * RATE)
    place(out, bones[s:s + int(0.25 * RATE)] * np.linspace(1, 0, int(0.25 * RATE)), hit + 0.02, 0.4)
    return out


def dropped(rng, bones):
    out = np.zeros(int(0.6 * RATE), np.float32)
    place(out, knock(rng, rng.uniform(260, 320), 0.16, 1.2), 0.0)               # lower: earth, not wood
    place(out, knock(rng, rng.uniform(300, 360), 0.12), 0.18, 0.4)              # a bounce
    place(out, knock(rng, rng.uniform(320, 380), 0.1), 0.29, 0.18)
    s = int(0.2 * RATE)
    place(out, bones[s:s + int(0.2 * RATE)] * np.linspace(1, 0, int(0.2 * RATE)), 0.02, 0.3)
    return out


def chatter(rng, seconds=6.0):
    """Teeth chattering: bursts of 5 to 11 fast dry clicks, some gaps, nothing within 0.3 s of the end so the loop
    joins clean."""
    out = np.zeros(int(seconds * RATE), np.float32)
    at = 0.2
    while at < seconds - 1.0:
        f = rng.uniform(1800, 2600)
        for i in range(int(rng.integers(5, 12))):
            t = t_of(0.02)
            c = (np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 1.7 * t)) * np.exp(-t / 0.003)
            place(out, c.astype(np.float32), at, rng.uniform(0.5, 1.0))
            at += rng.uniform(0.045, 0.07)
        at += rng.uniform(0.5, 1.2)
    return out


def main():
    rng = np.random.default_rng(1983)
    bones = load(AUDIO / "die_bones_1.ogg")
    for k in (1, 2, 3):
        name = "junk_thrown_%d.ogg" % k
        report(name, write_clip(even(thrown(rng, bones, k), LEVEL["thrown"]), AUDIO / name, LEVEL["thrown"]))
    for k in (1, 2):
        name = "junk_dropped_%d.ogg" % k
        report(name, write_clip(even(dropped(rng, bones), LEVEL["dropped"]), AUDIO / name, LEVEL["dropped"]))
    report("clogger_chatter.ogg", write_clip(even(chatter(rng), LEVEL["chatter"]), AUDIO / "clogger_chatter.ogg", LEVEL["chatter"]))


if __name__ == "__main__":
    main()
