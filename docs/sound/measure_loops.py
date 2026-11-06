#!/usr/bin/env python3
"""Measure loop candidates: length, brightness, steadiness, and the jump where the end meets the start.

Usage: measure_loops.py <file or folder> [<file or folder> ...]
Brightness: where the sound sits, low numbers are a dull hum. Wobble: how much the loudness moves, in dB.
Seam: how far the last sample is from the first, compared to the loudest sample. A big seam clicks at each repeat.
"""
import pathlib
import sys

import numpy as np

from measure_steps import RATE, envelope, load


def main():
    paths = []
    for arg in sys.argv[1:]:
        p = pathlib.Path(arg)
        paths += sorted(q for q in p.iterdir() if q.suffix in (".ogg", ".wav", ".flac", ".mp3") and not q.name.startswith("._")) if p.is_dir() else [p]
    print(f"{'file':34} {'len':>6} {'bright':>7} {'wobble':>7} {'seam':>6}")
    for p in paths:
        x = load(p)
        spec = np.abs(np.fft.rfft(x))
        freq = np.fft.rfftfreq(len(x), 1 / RATE)
        env = 20 * np.log10(envelope(x, 4410) + 1e-6)
        seam = abs(float(x[0]) - float(x[-1])) / (np.abs(x).max() + 1e-9)
        print(f"{p.name:34.34} {len(x) / RATE:6.2f} {(spec * freq).sum() / spec.sum():7.0f} {env.std():7.1f} {seam:6.2f}")


if __name__ == "__main__":
    main()
