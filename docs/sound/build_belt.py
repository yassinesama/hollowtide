#!/usr/bin/env python3
"""Make belt_hum.ogg from the rolling loop, played slower, with its end blended into its start so the repeat is seamless.

Usage: build_belt.py <rolling.ogg from the loop pack> <output .ogg>
It prints the loudest and quietest moment around the repeat point, measured on the finished file: a click or a gap shows there.
"""
import pathlib
import sys

import numpy as np

from build_steps import report, write_clip
from measure_steps import RATE, envelope, load

SPEED = 0.7        # 1.0 is the pack's speed: slower also sounds deeper
BLEND = 0.1        # seconds of the end blended into the start
ENCODER_BLOCK = 64 # the Vorbis encoder fills the clip up to a whole number of these samples
TARGET_DB = -20.0  # the level every clip is kept at, the table's volume sets the level in the game


def slowed(x, speed):
    return np.interp(np.arange(0, len(x) - 1, speed), np.arange(len(x)), x)


def seamless(x, seconds):
    """Blend the tail into the head, then drop the tail: playing the result over and over has no jump."""
    n = int(seconds * RATE)
    n += (len(x) - n) % ENCODER_BLOCK    # a length the encoder takes as it is: otherwise it adds silence at the end, a click at each repeat
    t = np.linspace(0, np.pi / 2, n)
    out = x[:-n].copy()
    out[:n] = x[:n] * np.sin(t) + x[-n:] * np.cos(t)
    return out


def check(path):
    x = load(path)
    twice = np.tile(x, 2)
    env = 20 * np.log10(envelope(twice, 441) + 1e-6)
    at = len(x) // 441      # the envelope has one value per 10 ms
    around = env[at - 2 : at + 2]
    step = float(np.abs(np.diff(twice)).max() / (np.abs(twice).max() + 1e-9))
    join = float(abs(x[0] - x[-1]) / (np.abs(x).max() + 1e-9))
    print(f"{path.name}: {len(x) / RATE:.2f} s, around the repeat {around.min():.1f} to {around.max():.1f} dB, whole clip {env.min():.1f} to {env.max():.1f} dB, jump at the repeat {join:.3f}, biggest jump anywhere {step:.3f}")


def main():
    source, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    x = seamless(slowed(load(source), SPEED), BLEND)
    write_clip(x, out, TARGET_DB)
    report(out.name, load(out))
    check(out)


if __name__ == "__main__":
    main()
