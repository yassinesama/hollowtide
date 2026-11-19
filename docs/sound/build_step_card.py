#!/usr/bin/env python3
"""The first day step card's two sounds (19 Nov 2026, ui 39f5ff71, design: soft). ui raises "step_new" when the next
step comes in and "step_done" when a step shows Done in green; SoundPlayer plays rows Ui.step_new and Ui.step_done.

Usage: build_step_card.py            writes step_new.ogg and step_done.ogg into the game's audio folder
Stand-ins made from numbers, nobody has listened: a soft paper swish with one light high chime for a new step, two
quick rising soft notes (a fifth apart) for a step done. Both quieter than the out-of-view bell (-17 dB) and close to
the ui click, so they never cover the game.
"""
import pathlib

import numpy as np

from build_steps import report, write_clip
from measure_steps import RATE

AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
LEVEL = {"new": -21, "done": -20}


def mix(parts, seconds):
    """Lay (sound, start second, gain) parts on one track of that length."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for x, at, g in parts:
        s = int(at * RATE)
        n = min(len(x), len(out) - s)
        out[s:s + n] += g * x[:n]
    return out


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def swish(rng, seconds=0.28):
    """A page turning: a puff of soft noise that rises then falls, dulled so it is paper, not hiss."""
    t = t_of(seconds)
    n = rng.standard_normal(len(t))
    n = np.convolve(n, np.ones(10) / 10, mode="same") - np.convolve(n, np.ones(80) / 80, mode="same")   # keep the middle: no rumble, no hiss
    shape = np.sin(np.pi * np.clip(t / seconds, 0, 1)) ** 1.5
    return (n * shape).astype(np.float32)


def bell(f, seconds=0.6, decay=0.18):
    """A light glassy note: the note, a quiet octave and a bright overtone, dying away."""
    t = t_of(seconds)
    x = np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * 2 * f * t) + 0.12 * np.sin(2 * np.pi * 3.01 * f * t)
    return (x * np.exp(-t / decay) * np.minimum(t / 0.004, 1)).astype(np.float32)


def soft_note(f, seconds=0.25, decay=0.07):
    """A short rounded note, like a wooden mallet on a soft bar."""
    t = t_of(seconds)
    x = np.sin(2 * np.pi * f * t) + 0.2 * np.sin(2 * np.pi * 4 * f * t) * np.exp(-t / 0.01)
    return (x * np.exp(-t / decay) * np.minimum(t / 0.003, 1)).astype(np.float32)


def main():
    rng = np.random.default_rng(1119)
    new = mix([(swish(rng), 0, 1.0), (bell(1568), 0.12, 0.35)], 0.7)                  # G6 chime on the page turn
    done = mix([(soft_note(659.3), 0, 1.0), (soft_note(987.8), 0.08, 1.0)], 0.4)       # E5 then B5: up a fifth, "yes"
    report("step_new.ogg", write_clip(new, AUDIO / "step_new.ogg", LEVEL["new"]))
    report("step_done.ogg", write_clip(done, AUDIO / "step_done.ogg", LEVEL["done"]))


if __name__ == "__main__":
    main()
