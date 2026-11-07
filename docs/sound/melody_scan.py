#!/usr/bin/env python3
"""Score tracks for a tune you could hum, with numbers. This stands in for ears and does not replace them.

Usage: melody_scan.py <file> [<file> ...]
It follows the strongest note between 300 and 2000 Hz every 50 ms and prints, for the first 30 s of each track that
scores within GOOD of its best 30 s:
  start    where that stretch begins, in seconds, moved onto a note
  lead     share of the time one clear note stands over everything else
  notes    notes per second in that lead
  steps    share of moves of 4 semitones or less (tunes walk, arpeggios jump)
  range    semitones between the low and high end of the tune
  repeat   how strongly the tune comes back later (0 none, 1 exact)
  beat     how steady the pulse is (0 none, 1 metronome), with the beats per minute
  tune     the first notes of the lead, to read
"""
import pathlib
import subprocess
import sys

import numpy as np

RATE = 22050
HOP = int(RATE * 0.05)
WINDOW = 4096
LOW, HIGH = 300, 2000
CLEAR = 0.30        # share of the band's energy one note needs to count as a lead
NOTE_FRAMES = 2     # a note must hold this many frames
CUT = 30
GOOD = 0.9          # the cut may start early if it scores this share of the best stretch
NAMES = "C C# D D# E F F# G G# A A# B".split()


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32)


def follow(x):
    """Strongest note per frame as a semitone number, nan when no note stands out. Also the onset strength."""
    frames = (len(x) - WINDOW) // HOP
    hann = np.hanning(WINDOW)
    hz = np.fft.rfftfreq(WINDOW, 1 / RATE)
    band = (hz >= LOW) & (hz <= HIGH)
    pitch = np.full(frames, np.nan)
    flux = np.zeros(frames)
    last = np.zeros(band.sum())
    for i in range(frames):
        power = np.abs(np.fft.rfft(x[i * HOP:i * HOP + WINDOW] * hann))[band] ** 2
        total = power.sum() + 1e-12
        top = int(np.argmax(power))
        near = power[max(0, top - 2):top + 3].sum()
        if near / total >= CLEAR and power[top] > 1e-6:
            pitch[i] = 69 + 12 * np.log2(hz[band][top] / 440)
        flux[i] = np.maximum(np.sqrt(power) - last, 0).sum()
        last = np.sqrt(power)
    return pitch, flux


def notes(pitch):
    """Runs of one held note: list of (first frame, rounded semitone)."""
    held, start = [], 0
    rounded = np.round(pitch)
    for i in range(1, len(pitch) + 1):
        if i == len(pitch) or rounded[i] != rounded[start] or np.isnan(rounded[i]):
            if not np.isnan(rounded[start]) and i - start >= NOTE_FRAMES:
                held.append((start, int(rounded[start])))
            start = i
    return held


def repeat(pitch):
    """Best match of the tune against itself 2 to 16 s later."""
    filled = np.nan_to_num(pitch - np.nanmean(pitch))
    best = 0.0
    for lag in range(40, min(320, len(filled) // 2), 2):
        a, b = filled[:-lag], filled[lag:]
        both = (a != 0) & (b != 0)
        if both.sum() > 100:
            best = max(best, float(np.mean(np.abs(a[both] - b[both]) < 0.6)))
    return best


def beat(flux):
    f = flux - flux.mean()
    corr = np.correlate(f, f, "full")[len(f) - 1:]
    corr /= corr[0] + 1e-12
    lags = np.arange(6, 24)     # 2.5 to 8 beats per second at 20 frames per second, covers 50 to 200 beats a minute
    top = lags[int(np.argmax(corr[lags]))]
    return float(corr[top]), 1200.0 / top


def scan(path):
    x = load(path)
    pitch, flux = follow(x)
    size = CUT * 20
    scores = []
    for at in range(0, max(1, len(pitch) - size), 20):
        part = pitch[at:at + size]
        lead = float(np.mean(~np.isnan(part)))
        held = notes(part)
        moves = np.abs(np.diff([n for _, n in held])) if len(held) > 2 else np.array([99])
        moved = moves[moves > 0]
        steps = float(np.mean(moved <= 4)) if len(moved) else 0.0
        scores.append((at, lead * steps))
    best_score = max(v for _, v in scores)
    best_at = next(at for at, v in scores if v >= best_score * GOOD)
    best_at += int(np.argmax(flux[best_at:best_at + 60]))   # the strongest note start in the next 3 s
    part, flux_part = pitch[best_at:best_at + size], flux[best_at:best_at + size]
    held = notes(part)
    moves = np.abs(np.diff([n for _, n in held])) if len(held) > 2 else np.array([99])
    moved = moves[moves > 0]
    kept = np.array([n for _, n in held]) if held else np.array([0])
    tune = " ".join(NAMES[n % 12] for i, (_, n) in enumerate(held[:24]) if i == 0 or n != held[i - 1][1])
    strength, tempo = beat(flux_part)
    return dict(name=pathlib.Path(path).stem, length=len(x) / RATE, start=best_at / 20, lead=float(np.mean(~np.isnan(part))), notes=len(held) / CUT,
                steps=float(np.mean(moved <= 4)) if len(moved) else 0.0, range=int(np.percentile(kept, 95) - np.percentile(kept, 5)),
                repeat=repeat(part) if np.any(~np.isnan(part)) else 0.0, beat=strength, tempo=tempo, tune=tune, middle=int(np.median(kept)))


def main():
    for path in sys.argv[1:]:
        r = scan(path)
        print(f'{r["name"]:26} {r["length"]:4.0f}s start {r["start"]:4.0f} lead {r["lead"]:.2f} notes {r["notes"]:.1f}/s steps {r["steps"]:.2f} range {r["range"]:2d} repeat {r["repeat"]:.2f} beat {r["beat"]:.2f} at {r["tempo"]:3.0f}  middle {NAMES[r["middle"] % 12]}{r["middle"] // 12 - 1}  {r["tune"]}', flush=True)


if __name__ == "__main__":
    main()
