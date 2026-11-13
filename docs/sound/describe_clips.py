#!/usr/bin/env python3
"""Describe short sound clips by numbers, for picking candidates without listening.

Usage: describe_clips.py <file or folder> [<file or folder> ...]
Per clip: length of the part louder than -30 dB, time from its start to the peak (attack), the share of energy above 2 kHz
(bright: hiss, blade, crack; dull: thud, body), and whether the loudness rises then falls smoothly (a whoosh) or jumps (a hit).
"""
import pathlib
import sys

import numpy as np

from measure_steps import RATE, envelope, load

AUDIO = {".wav", ".ogg", ".mp3", ".flac"}


def describe(path):
    x = load(path)
    env = envelope(x)
    db = 20 * np.log10(env / (env.max() + 1e-9) + 1e-9)
    loud = np.where(db > -30)[0]
    if len(loud) == 0:
        return None
    a, b = loud[0], loud[-1] + 1
    peak = int(np.argmax(env))
    seg = x[a * 441:b * 441]
    spec = np.abs(np.fft.rfft(seg)) ** 2
    freqs = np.fft.rfftfreq(len(seg), 1 / RATE)
    bright = spec[freqs > 2000].sum() / (spec.sum() + 1e-12)
    rise = (peak - a) * 10
    shape = "whoosh" if rise >= 60 else "hit"
    return (b - a) * 10, rise, bright, shape


def main():
    files = []
    for arg in sys.argv[1:]:
        p = pathlib.Path(arg)
        files += sorted(f for f in p.rglob("*") if f.suffix.lower() in AUDIO and "__MACOSX" not in f.parts) if p.is_dir() else [p]
    for f in files:
        d = describe(f)
        if d:
            print(f"{d[0]:5d} ms  attack {d[1]:4d} ms  bright {d[2] * 100:3.0f}%  {d[3]:6}  {f.parent.name}/{f.name}", flush=True)


if __name__ == "__main__":
    main()
