#!/usr/bin/env python3
"""Find sounds whose pitch slides (a slide whistle falling, a boing rising) without listening.

Usage: glide_scan.py <sound file> [<sound file> ...]
For each file: length, the main pitch near the start and near the end of its loud part (Hz), how many semitones it
moved (minus is falling), and how tonal it is (0 is noise, 1 is a pure whistle). Sorted with the biggest fall first.
"""
import pathlib
import sys

import numpy as np

from measure_steps import RATE, load


def track(x):
    n, hop = 2048, 512
    win = np.hanning(n)
    out = []
    for i in range(0, len(x) - n, hop):
        f = x[i:i + n] * win
        s = np.abs(np.fft.rfft(f))
        hz = np.fft.rfftfreq(n, 1 / RATE)
        band = (hz > 120) & (hz < 4000)
        k = np.argmax(s * band)
        loud = np.sqrt(np.mean(f * f))
        tonal = s[k] / (s[band].mean() + 1e-12)
        out.append((hz[k], loud, tonal))
    return np.array(out) if out else np.zeros((0, 3))


def main():
    rows = []
    for p in sys.argv[1:]:
        try:
            x = load(pathlib.Path(p))
        except Exception as e:
            print("cannot read", p, e)
            continue
        t = track(x)
        if len(t) < 4:
            continue
        loud = t[:, 1] > t[:, 1].max() * 0.15
        idx = np.where(loud)[0]
        a, b = idx[0], idx[-1]
        q = max(1, (b - a) // 5)
        start = np.median(t[a:a + q, 0])
        end = np.median(t[b - q + 1:b + 1, 0])
        semis = 12 * np.log2(end / start)
        tonal = float(np.median(t[idx, 2]) / 40)
        rows.append((semis, p, len(x) / RATE, start, end, min(tonal, 1.0)))
    for semis, p, sec, start, end, tonal in sorted(rows):
        print("%6.1f semitones  %5.2f s  %5.0f -> %5.0f Hz  tonal %.2f  %s" % (semis, sec, start, end, tonal, pathlib.Path(p).name))


if __name__ == "__main__":
    main()
