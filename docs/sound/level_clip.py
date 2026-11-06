#!/usr/bin/env python3
"""Change the loudness of a clip already in the game, keeping its name, so its Unity id and table rows stay valid.

Usage: level_clip.py <clip file, .mp3 or .ogg> <target dB>
"""
import pathlib
import subprocess
import sys

import numpy as np

from build_steps import even, report, to_ogg
from measure_steps import RATE, load


def main():
    path, target = pathlib.Path(sys.argv[1]), float(sys.argv[2])
    x = load(path)
    report("before " + path.name, x)
    done = even(x, target)
    if path.suffix == ".ogg":
        to_ogg(done, path)
    else:
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-ac", "2", "-b:a", "160k", str(path)],
            input=done.astype(np.float32).tobytes(), check=True,
        )
    report("after " + path.name, load(path))


if __name__ == "__main__":
    main()
