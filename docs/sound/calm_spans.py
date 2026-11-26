#!/usr/bin/env python3
"""Find the calmest stretches of a long ambience recording, to cut a loop that has no car, voice or bump in it.

Usage: calm_spans.py <sound file> [window seconds, default 30] [how many to print, default 6]
Per window (stepping half a window): its loudness, the share of energy under 250 Hz (rumble: traffic, wind on the mic),
the share between 250 Hz and 1.5 kHz (voices, engines), the share above 1.5 kHz (birds, leaves, water), and the bumps:
how far its loudest half second stands over its usual half second, in dB (a door, a shout, a dog). Lower bumps and lower
middle are calmer. Sorted calmest first by bumps plus the middle share.
"""
import sys

import numpy as np

from measure_steps import RATE, load


def shares(x):
    s = np.abs(np.fft.rfft(x)) ** 2
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    total = s.sum() + 1e-12
    return s[f < 250].sum() / total, s[(f >= 250) & (f < 1500)].sum() / total, s[f >= 1500].sum() / total


def main():
    x = load(sys.argv[1])
    win = float(sys.argv[2]) if len(sys.argv) > 2 else 30.0
    show = int(sys.argv[3]) if len(sys.argv) > 3 else 6
    n, half = int(win * RATE), int(0.5 * RATE)
    rows = []
    for a in range(0, len(x) - n, n // 2):
        y = x[a:a + n]
        rms = np.sqrt(np.mean(y[:len(y) // half * half].reshape(-1, half) ** 2, axis=1)) + 1e-9
        bumps = 20 * np.log10(rms.max() / np.median(rms))
        loud = 20 * np.log10(np.sqrt(np.mean(y ** 2)) + 1e-9)
        low, mid, high = shares(y)
        rows.append((bumps + 20 * mid, a / RATE, loud, low, mid, high, bumps))
    print(f"{sys.argv[1].rsplit('/', 1)[-1]}: {len(x) / RATE:.0f} s, windows of {win:.0f} s")
    for _, at, loud, low, mid, high, bumps in sorted(rows)[:show]:
        print(f"  from {at:6.1f} s   {loud:6.1f} dB   low {low:4.0%}  middle {mid:4.0%}  high {high:4.0%}   bumps {bumps:4.1f} dB")


if __name__ == "__main__":
    main()
