#!/usr/bin/env python3
"""Cut the night picks into game clips. The bed is at the standard -20 dB and its row makes it quiet; the five night
sounds share one row, so each carries its own loudness in the clip: -24 dB near (owl, creak, fire), -28 far (howl, crickets).

Usage: build_night_picks.py <folder with the night packs> <folder with the fire packs> <output folder>
Pick of 8 Nov 2026: bed B1, soft wind (winter keeps winter_wind_loop.ogg, already in the game), and the five
sounds of the night page: owl, distant howl (night_howl.ogg played at 0.7, cut here as night_howl_far.ogg),
creaks (the long tree creak), crickets, fire pops. Yassine: "sometimes one or another", one at a time. Same cuts as docs/sound/build_night.py.
The wind loop is 30 s of the recording, its last second faded into the second before its start so it repeats
without a click.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_choices import AUDIO
from build_steps import report, write_clip
from measure_steps import RATE, load

LOOP_FROM, LOOP_SECONDS, LOOP_JOIN = 5.0, 30.0, 1.0


def loop(x):
    join = int(LOOP_JOIN * RATE)
    first = int(LOOP_FROM * RATE)
    body = x[first:first + int(LOOP_SECONDS * RATE)].copy()
    ramp = np.linspace(0, 1, join)
    body[-join:] = body[-join:] * (1 - ramp) + x[first - join:first] * ramp
    return body


def piece(x, first, seconds, fade):
    y = x[int(first * RATE):int((first + seconds) * RATE)].copy()
    n = int(fade * RATE)
    y[:n] *= np.linspace(0, 1, n)
    y[-n:] *= np.linspace(1, 0, n)
    return y


def main():
    night, fire, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3])
    out.mkdir(parents=True, exist_ok=True)
    howl = load(AUDIO / "night_howl.ogg")
    slow = np.interp(np.arange(int(len(howl) / 0.7)) * 0.7, np.arange(len(howl)), howl).astype(np.float32)
    clips = {
        "night_wind_loop.ogg": (loop(load(night / "wind2/wind2.wav")), -20),
        "night_owl.ogg": (bc.trim(load(night / "birdnight/birdnight.ogg"), 1.2, 0.2), -24),
        "night_creak.ogg": (piece(load(night / "treecreak/treecreak.flac"), 0, 4.9, 0.3), -24),
        "night_fire_pops.ogg": (piece(load(fire / "crackling/crackling.wav"), 0.4, 1.6, 0.2), -24),
        "night_howl_far.ogg": (bc.trim(slow, 3.0, 0.5), -28),
        "night_crickets.ogg": (bc.trim(load(night / "cricket2/cricket2.ogg"), 2.0, 0.3), -28),
    }
    for name, (x, target) in clips.items():
        report(name, write_clip(x, out / name, target))


if __name__ == "__main__":
    main()
