#!/usr/bin/env python3
"""Cut the picked footstep sets into game clips: step_grass_1.ogg and so on.

Usage: build_steps.py <folder with the unpacked packs> <output folder>
Each step gets the same cut as on the page, docs/sound/footsteps.html, and the same loudness.
A clip gets a Unity .meta file the first time, with a new id, and keeps it on later runs.
Then every written clip is decoded again and measured, because what counts is what comes out of the encoder.
"""
import pathlib
import subprocess
import sys
import uuid

import numpy as np
from numpy.lib.stride_tricks import sliding_window_view

from build_footsteps import CEILING_DB, TARGET_DB, cards, loudest_tenth, prepare
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio"
AXE = AUDIO / "hero_chop.ogg"
SETS = {"grass": "grass", "earth": "earth", "road": "gravel"}   # file name: card key on the page
# The pack's nine grass clips are one step at nine pitches, so take five spread evenly from low to high.
GRASS = (8, 4, 0, 3, 7)
PRESS = 44   # samples, about 1 ms either side of a click
TOO_ALIKE = 0.9   # two clips that match this well would sound like one clip played twice
META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def even(x, target_db=TARGET_DB):
    """Bring a step to the loudness target. Where that pushes a short click past the ceiling, press only
    that click down, for a couple of milliseconds, instead of leaving the whole step quieter."""
    limit = 10 ** (CEILING_DB / 20)
    target = 10 ** (target_db / 20)
    window = np.hanning(2 * PRESS + 1)
    window /= window.sum()
    for _ in range(4):
        x = x * target / loudest_tenth(x)
        room = np.minimum(1.0, limit / (np.abs(x) + 1e-9))
        padded = np.pad(room, PRESS, mode="edge")
        lowest = sliding_window_view(padded, 2 * PRESS + 1).min(axis=1)
        x = x * np.convolve(np.pad(lowest, PRESS, mode="edge"), window, "valid")
    return x


def to_ogg(x, path):
    """The Vorbis encoder inside ffmpeg takes stereo only, so the mono step goes in as two equal sides."""
    subprocess.run(
        ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-",
         "-ac", "2", "-ar", str(RATE), "-c:a", "vorbis", "-strict", "-2", "-q:a", "5", str(path)],
        input=x.astype(np.float32).tobytes(), check=True,
    )


def write_clip(x, path, target_db=TARGET_DB):
    """Level one sound, encode it, give it a .meta if it has none, and return it as decoded from the file."""
    to_ogg(even(x, target_db), path)
    meta = path.with_name(path.name + ".meta")
    if not meta.exists():
        meta.write_text(META.format(guid=uuid.uuid4().hex))
    return load(path)


def likeness(a, b):
    """How well two clips match at the best time offset, from 0 (nothing alike) to 1 (the same clip)."""
    n = len(a) + len(b)
    cross = np.fft.irfft(np.fft.rfft(a, n) * np.conj(np.fft.rfft(b, n)), n)
    return float(np.abs(cross).max() / (np.sqrt((a ** 2).sum() * (b ** 2).sum()) + 1e-12))


def report(name, x):
    loud = 20 * np.log10(loudest_tenth(x))
    peak = 20 * np.log10(np.abs(x).max())
    print(f"{name:24} {len(x) / RATE:5.2f} s   loudness {loud:6.1f} dB   peak {peak:6.1f} dB", flush=True)
    return loud


def main():
    packs, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    picked = {c["key"]: c["files"] for c in cards(packs)}
    picked["grass"] = [picked["grass"][0].with_name(f"{i}.ogg") for i in GRASS]
    report(AXE.name + " (the axe)", load(AXE))
    for name, key in SETS.items():
        made = []
        for i, source in enumerate(picked[key], 1):
            path = out / f"step_{name}_{i}.ogg"
            back = write_clip(prepare(source), path)
            report(path.name, back)
            made.append(back)
        pairs = [likeness(made[i], made[j]) for i in range(len(made)) for j in range(i + 1, len(made))]
        print(f"{name}: closest two clips match {max(pairs):.2f}, more than {TOO_ALIKE} would be too alike", flush=True)


if __name__ == "__main__":
    main()
