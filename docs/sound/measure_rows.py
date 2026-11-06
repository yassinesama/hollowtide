#!/usr/bin/env python3
"""Show how loud rows of content/sounds.json play in the game: clip level, then level after the row's volume.

Usage: measure_rows.py <row name prefix> [<row name prefix> ...]
Example: measure_rows.py ShotFired belt tesla
Loudness is the loudest tenth of a second, the same measure the choice pages use.
"""
import json
import pathlib
import sys

import numpy as np

from build_footsteps import loudest_tenth
from measure_steps import RATE, load

ROOT = pathlib.Path(__file__).resolve().parents[2]
AUDIO = ROOT / "unity/Assets/Hollowtide/Art/Audio"


def main():
    table = json.loads((ROOT / "content/sounds.json").read_text())
    rows = {**table["events"], **table["loops"], **table["random"]}
    for name, row in rows.items():
        if "clip" not in row or not any(name.startswith(p) for p in sys.argv[1:]):
            continue
        volume = row.get("volume", table["defaults"]["volume"])
        clip = row["clip"]
        for c in [clip] if isinstance(clip, str) else clip:
            x = load(AUDIO / c)
            loud = 20 * np.log10(loudest_tenth(x))
            peak = 20 * np.log10(np.abs(x).max())
            print(f"{name:24} {c:26} {len(x) / RATE:5.2f} s  peak {peak:6.1f}  clip {loud:6.1f}  vol {volume:4.2f}  game {loud + 20 * np.log10(volume):6.1f}")


if __name__ == "__main__":
    main()
