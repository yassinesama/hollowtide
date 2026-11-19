#!/usr/bin/env python3
"""Print the loudness of sound clips, to compare a shot with its landing.

Usage: clip_levels.py <clip name> [<clip name> ...]   (names inside unity/Assets/Hollowtide/Art/Audio)
For each clip: peak in dB, loudest 50 ms in dB (what the ear notices on a short sound), and length in seconds.
"""
import pathlib
import sys

import numpy as np

from measure_steps import RATE, load

AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"


def db(v):
    return 20 * np.log10(max(v, 1e-9))


for name in sys.argv[1:]:
    x = load(AUDIO / name)
    n = int(0.05 * RATE)
    rms = np.sqrt(np.convolve(x * x, np.ones(n) / n, mode="valid")) if len(x) > n else np.array([np.sqrt(np.mean(x * x))])
    print("%-28s peak %6.1f dB  loudest 50ms %6.1f dB  %.2f s" % (name, db(np.abs(x).max()), db(rms.max()), len(x) / RATE))
