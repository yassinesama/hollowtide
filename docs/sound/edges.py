#!/usr/bin/env python3
"""Print how a sound starts and ends: loudness in dB for each half second of the first and last few seconds.

Usage: edges.py <file> [seconds to show at each end, default 8]
A loop that ends on a long fade or silence leaves a gap each time it repeats; this shows how long that gap is.
"""
import sys

import numpy as np

from measure_steps import RATE, load


def main():
    x = load(sys.argv[1])
    span = float(sys.argv[2]) if len(sys.argv) > 2 else 8.0
    half = RATE // 2
    rms = lambda a: 20 * np.log10(np.sqrt(np.mean(a ** 2)) + 1e-9)
    whole = rms(x)
    print(f"length {len(x) / RATE:.1f} s, whole track {whole:.1f} dB")
    print("start: " + " ".join(f"{rms(x[i:i + half]):.0f}" for i in range(0, int(span * RATE), half)))
    end = len(x) - int(span * RATE)
    print("end:   " + " ".join(f"{rms(x[i:i + half]):.0f}" for i in range(end, len(x) - half + 1, half)))


if __name__ == "__main__":
    main()
