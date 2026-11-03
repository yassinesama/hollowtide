"""Describe short sound files without listening: length, loudness, and whether the melody goes up or down.

Usage: python audio_profile.py <file> [<file> ...]   (needs ffmpeg on the PATH and numpy)

For each file prints: seconds, peak level, and the strongest pitch in the first and last third.
A jingle whose last third is higher than its first reads as "rising" (a win, the dawn); lower reads
as "falling" (a loss). It is a rough guide for a first pick, the ear still decides.
"""

import subprocess
import sys

import numpy as np

RATE = 22050


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "quiet", "-i", path, "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32)


def pitch(chunk):
    if len(chunk) < 2048:
        return 0.0
    spec = np.abs(np.fft.rfft(chunk * np.hanning(len(chunk))))
    freqs = np.fft.rfftfreq(len(chunk), 1 / RATE)
    band = (freqs > 80) & (freqs < 2000)
    return float(freqs[band][np.argmax(spec[band])])


def main():
    for path in sys.argv[1:]:
        s = decode(path)
        secs = len(s) / RATE
        third = len(s) // 3
        a, b = pitch(s[:third]), pitch(s[2 * third:])
        trend = "rising" if b > a * 1.1 else "falling" if b < a / 1.1 else "flat"
        print(f"{secs:6.2f} s  peak {np.max(np.abs(s)):.2f}  {a:6.0f} Hz -> {b:6.0f} Hz  {trend:7s}  {path.split('/')[-1]}")


if __name__ == "__main__":
    main()
