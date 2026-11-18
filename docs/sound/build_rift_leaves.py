#!/usr/bin/env python3
"""Make the west rift waking sound and the autumn leaf rustles (18 Nov 2026, game design's ask).

Usage: build_rift_leaves.py [<output folder, default Art/Audio>]
Made from numbers, no recording, so nothing to credit. Not picked by ear: shaped and levelled by measurement.
- rift_open: 6 s. A deep rumble (brown noise under 90 Hz and a 36 Hz tone that wobbles) swells in over 3 s; a tearing
  layer (noise from 500 Hz to 3.5 kHz, broken into many small rips) rises with it and peaks near 3.6 s, then both die
  away. The old rift_woke drone sits under it, quiet. -12 dB, as loud as a boss roar: it is heard everywhere once.
- leaves_rustle_1 to 4: 1.6 to 2.4 s each. A gust in dry leaves: many tiny clicks of high noise (2 to 9 kHz) under a
  soft swell. -32 dB, under the night wind bed (-34 dB is the bed's own level, these sit just above it now and then).
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import report, write_clip
from measure_steps import RATE, load

AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
OUT = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else AUDIO


def band(x, lo, hi):
    """Keep only the frequencies between lo and hi (Hz), with soft edges."""
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s = np.fft.rfft(x)
    g = np.clip((f - lo * 0.7) / (lo * 0.3 + 1e-9), 0, 1) if lo > 0 else np.ones_like(f)
    g *= np.clip((hi * 1.3 - f) / (hi * 0.3), 0, 1)
    return np.fft.irfft(s * g, len(x)).astype(np.float32)


def smooth(x, n):
    k = np.ones(n, np.float32) / n
    return np.convolve(x, k, mode="same").astype(np.float32)


def env(t, points):
    """A shape over time from (seconds, level) points."""
    xs, ys = zip(*points)
    return np.interp(t, xs, ys).astype(np.float32)


def rift_open(rng, seconds=6.0):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    brown = np.cumsum(rng.standard_normal(n)).astype(np.float32)
    brown -= smooth(brown, 4410)
    rumble = band(brown, 0, 90)
    rumble /= np.abs(rumble).max() + 1e-9
    tone = np.sin(2 * np.pi * 36 * t + 0.8 * np.sin(2 * np.pi * 0.7 * t)).astype(np.float32) * (0.75 + 0.25 * np.sin(2 * np.pi * 3.1 * t))
    low = (rumble * 0.8 + tone * 0.5) * env(t, [(0, 0), (0.4, 0.25), (3.0, 1.0), (4.3, 0.95), (6.0, 0)])
    rips = np.zeros(n, np.float32)   # the tear: short rips, closer together as it swells
    at = 0.6
    while at < 4.6:
        k, m = int(at * RATE), int(rng.uniform(0.01, 0.05) * RATE)
        if k + m < n:
            rips[k:k + m] += rng.uniform(0.4, 1.0) * np.hanning(m).astype(np.float32)
        at += rng.uniform(0.015, 0.09) * (1.6 - min(at, 3.6) / 3.6)
    tear = band(rng.standard_normal(n).astype(np.float32), 500, 3500) * smooth(rips, 220)
    tear /= np.abs(tear).max() + 1e-9
    tear *= env(t, [(0, 0), (0.8, 0.1), (3.6, 1.0), (4.4, 0.35), (5.6, 0)])
    drone = load(AUDIO / "rift_woke.ogg")[:n]
    drone = np.pad(drone, (0, n - len(drone))) / (np.abs(drone).max() + 1e-9)
    return low * 1.0 + tear * 0.8 + drone * 0.2 * env(t, [(0, 0), (1, 1), (5, 1), (6, 0)])


def rustle(rng, seconds):
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    clicks = np.zeros(n, np.float32)
    for _ in range(int(seconds * rng.uniform(120, 200))):   # many tiny leaf clicks, a few hundred a second at the top
        k, m = int(rng.uniform(0, n - 400)), int(rng.uniform(40, 300))
        clicks[k:k + m] += rng.uniform(0.2, 1.0) * np.hanning(m).astype(np.float32)
    hiss = band(rng.standard_normal(n).astype(np.float32), 2000, 9000)
    x = hiss * (smooth(clicks, 60) * 0.8 + 0.12)
    peak = rng.uniform(0.35, 0.6) * seconds
    return x * env(t, [(0, 0), (peak, 1.0), (seconds, 0)])


def main():
    rng = np.random.default_rng(144)
    report("rift_open.ogg", write_clip(bc.trim(rift_open(rng), 6.0, 0.4), OUT / "rift_open.ogg", -12))
    for i, s in enumerate((1.6, 2.0, 2.4, 1.8), 1):
        name = "leaves_rustle_%d.ogg" % i
        report(name, write_clip(bc.trim(rustle(rng, s), s, 0.2), OUT / name, -32))


if __name__ == "__main__":
    main()
