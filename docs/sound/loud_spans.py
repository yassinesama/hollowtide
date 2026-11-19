#!/usr/bin/env python3
"""Find the loud stretches in a long recording, to pick one clean call (a howl, a roar) to cut out.

Usage: loud_spans.py <sound file> [dB under the loudest that still counts, default 18] [shortest gap that splits two spans, s, default 0.4]
Prints one line per span: start, end, length, its loudest 50 ms in dB, and its main pitch in Hz (a howl is a held pitch,
so a steady pitch over a long span is a clean howl; a jumping one is several animals or noise).
"""
import sys

import numpy as np

from measure_steps import RATE, load


def main():
    x = load(sys.argv[1])
    under = float(sys.argv[2]) if len(sys.argv) > 2 else 18
    gap = float(sys.argv[3]) if len(sys.argv) > 3 else 0.4
    hop = int(0.05 * RATE)
    frames = len(x) // hop
    rms = np.array([np.sqrt(np.mean(x[i * hop:(i + 1) * hop] ** 2)) + 1e-9 for i in range(frames)])
    db = 20 * np.log10(rms)
    on = db > db.max() - under
    spans, start, last = [], None, None
    for i, v in enumerate(on):
        if v:
            if start is None:
                start = i
            elif last is not None and (i - last) * 0.05 > gap:
                spans.append((start, last))
                start = i
            last = i
    if start is not None:
        spans.append((start, last))
    print("%s: %.1f s, loudest 50 ms %.1f dB" % (sys.argv[1].rsplit("/", 1)[-1], len(x) / RATE, db.max()))
    for a, b in spans:
        seg = x[a * hop:(b + 1) * hop]
        pitches = []
        for j in range(0, len(seg) - 4096, 2048):
            s = np.abs(np.fft.rfft(seg[j:j + 4096] * np.hanning(4096)))
            f = np.fft.rfftfreq(4096, 1 / RATE)
            band = (f > 150) & (f < 2000)
            pitches.append(f[band][np.argmax(s[band])])
        p = "%d Hz, spread %d" % (np.median(pitches), np.std(pitches)) if pitches else "short"
        print("  %6.2f to %6.2f s  %5.2f s  %6.1f dB  %s" % (a * 0.05, (b + 1) * 0.05, (b + 1 - a) * 0.05, db[a:b + 1].max(), p))


if __name__ == "__main__":
    main()
