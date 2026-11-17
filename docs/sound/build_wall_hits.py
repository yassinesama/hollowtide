#!/usr/bin/env python3
"""Make the wall hit clips (17 Nov 2026, Yassine: "I CAN'T HEAR the runner hitting the wall. It should be obvious.").

Usage: build_wall_hits.py <packs folder from fetch_oga.py> [<output folder, default Art/Audio>]
Takes from CC0 packs already in CREDITS.md (75-cc0-breaking-falling-hit-sfx, impact, 100-cc0-sfx, 50-rpg-sound-effects):
a thud per wall kind (palisade wood, plank, stone, gate), a crack for a piece near breaking, an arrow landing on a wall,
a crowd of blows blended into one hammering, and ui's two alerts (alert_edge, alert_breach). Loudness is set above the
enemy hit sounds (-22 dB) so a wall being hit stands out: -16 dB for single blows, -13 dB for the crowd and the gate.
These are defaults picked from the pack names and the measures below, not by ear; Yassine can swap any on a picks page.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import report, write_clip
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
OUT = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
BFH = P / "75-cc0-breaking-falling-hit-sfx/sfx_breaking_and_falling"
SFX = P / "100-cc0-sfx/100-CC0-SFX_0"
KEN = P / "50-rpg-sound-effects/RPGsounds_Kenney/OGG"
QUB = P / "impact/qubodupImpact"


def speed(x, rate):
    """Play faster (rate above 1: higher and shorter) or slower (below 1: deeper and longer)."""
    n = int(len(x) / rate)
    return np.interp(np.arange(n) * rate, np.arange(len(x)), x).astype(np.float32)


def start(x):
    """Cut the silence before the sound."""
    env = np.abs(x)
    return x[max(0, int(np.argmax(env > env.max() * 0.03)) - 44):]


def mix(layers, seconds):
    """layers: (sound, start in seconds, gain), each made peak 1 before its gain."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for x, at, gain in layers:
        x = start(x)
        x = x / (np.abs(x).max() + 1e-9)
        i = int(at * RATE)
        n = min(len(x), len(out) - i)
        if n > 0:
            out[i:i + n] += gain * x[:n]
    return out


def clip(name, x, db, seconds, fade=0.12):
    report(name, write_clip(bc.trim(start(x), seconds, fade), OUT / name, db))


def main():
    wood = [load(BFH / ("bfh1_wood_hit_%02d.ogg" % i)) for i in (1, 2, 3)] + [load(QUB / "qubodupImpactWood.ogg")]
    for i, x in enumerate(wood, 1):
        clip("wall_hit_wood_%d.ogg" % i, x, -16, 0.5)
    for i in (1, 2, 3):
        clip("wall_hit_plank_%d.ogg" % i, speed(load(SFX / ("wooden_%02d.ogg" % i)), 0.9), -16, 0.45)
    stone = [load(BFH / "bfh1_rock_hit_01.ogg"), load(QUB / "qubodupImpactStone.ogg"), speed(load(BFH / "bfh1_rock_hit_01.ogg"), 0.85)]
    for i, x in enumerate(stone, 1):
        clip("wall_hit_stone_%d.ogg" % i, x, -16, 0.55)
    for i in (1, 2, 3):
        clip("wall_hit_gate_%d.ogg" % i, speed(load(KEN / ("doorClose_%d.ogg" % i)), 0.78), -13, 0.7)
    for i in (1, 2, 3):
        clip("wall_crack_wood_%d.ogg" % i, load(BFH / ("bfh1_wood_breaking_%02d.ogg" % i)), -15, 0.9, 0.25)
    for i in (1, 2):
        clip("wall_crack_stone_%d.ogg" % i, load(BFH / ("bfh1_rock_breaking_%02d.ogg" % i)), -15, 0.9, 0.25)
    for i in (1, 2, 3):
        clip("arrow_on_wall_%d.ogg" % i, speed(load(SFX / ("wooden_%02d.ogg" % i)), 1.45), -18, 0.22, 0.06)
    # Many blows at once: eight to ten thuds inside 0.8 s with spread pitch and gain, one clip a crowd plays instead of
    # eight single voices (world groups them).
    rng = np.random.default_rng(17)
    for n in (1, 2):
        layers = []
        for j in range(8 + n):
            src = wood[rng.integers(len(wood))]
            layers.append((speed(src, rng.uniform(0.85, 1.15)), rng.uniform(0, 0.8), rng.uniform(0.5, 1.0)))
        clip("wall_hit_crowd_%d.ogg" % n, mix(layers, 1.4), -13, 1.4, 0.35)
    # ui's alerts: alert_edge, a short bell when something of ours is hit out of view; alert_breach, a gong under a wood
    # crack when a wall is about to fall.
    for i in (1, 2):
        clip("alert_edge_%d.ogg" % i, load(SFX / ("bell_%02d.ogg" % i)), -17, 0.8, 0.3)
    clip("alert_breach.ogg", mix([(load(SFX / "gong_01.ogg"), 0, 1.0), (load(BFH / "bfh1_wood_breaking_04.ogg"), 0.05, 0.8)], 1.6), -14, 1.6, 0.4)


if __name__ == "__main__":
    main()
