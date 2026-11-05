#!/usr/bin/env python3
"""Measure footstep clips: length, peak, and how long the sound rings after its peak.

Usage: measure_steps.py <file or folder> [<file or folder> ...]
A long tail means reverb (a room echo), which we do not want on an outdoor step.
"""
import pathlib
import subprocess
import sys

import numpy as np

RATE = 44100


def load(path):
    """Decode any audio file to mono floats with ffmpeg."""
    raw = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"],
        capture_output=True, check=True,
    ).stdout
    return np.frombuffer(raw, dtype=np.float32).copy()


def envelope(x, window=441):
    """Loudness over time in 10 ms slices."""
    n = len(x) // window
    if n == 0:
        return np.array([np.sqrt(np.mean(x ** 2))])
    return np.sqrt(np.mean(x[: n * window].reshape(n, window) ** 2, axis=1))


def measure(path):
    x = load(path)
    env = envelope(x)
    top = env.max() + 1e-9
    db = 20 * np.log10(env / top + 1e-9)
    loud = np.where(db > -40)[0]
    start, end = loud[0], loud[-1]
    peak_at = int(np.argmax(env))
    active = env[db > -30]
    return {
        "seconds": len(x) / RATE,
        "active": (end - start + 1) * 0.01,
        "tail": (end - peak_at) * 0.01,
        "lead": start * 0.01,
        "peak": 20 * np.log10(np.abs(x).max() + 1e-9),
        "rms": 20 * np.log10(np.sqrt(np.mean(active ** 2)) + 1e-9),
    }


def main():
    paths = []
    for arg in sys.argv[1:]:
        p = pathlib.Path(arg)
        paths += sorted(q for q in p.iterdir() if q.suffix in (".ogg", ".wav", ".flac", ".mp3")) if p.is_dir() else [p]
    print(f"{'file':38} {'len':>5} {'sound':>5} {'tail':>5} {'lead':>5} {'peak':>6} {'rms':>6}")
    for p in paths:
        m = measure(p)
        print(f"{p.parent.name + '/' + p.name:38.38} {m['seconds']:5.2f} {m['active']:5.2f} {m['tail']:5.2f} {m['lead']:5.2f} {m['peak']:6.1f} {m['rms']:6.1f}")


if __name__ == "__main__":
    main()
