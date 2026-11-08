#!/usr/bin/env python3
"""Cut one sound file into a game clip: drop the silence before it, keep at most some seconds, fade the end, level it.

Usage: cut_clip.py <source sound> <output .ogg> <clip loudness in dB> [seconds to keep, default 1.5] [fade seconds, default 0.2]
Writes a .meta next to the clip if it has none, like the other clips made here.
"""
import pathlib
import sys

import build_choices as bc
from build_steps import report, write_clip
from measure_steps import load


def main():
    source, out, target = sys.argv[1], pathlib.Path(sys.argv[2]), float(sys.argv[3])
    seconds = float(sys.argv[4]) if len(sys.argv) > 4 else 1.5
    fade = float(sys.argv[5]) if len(sys.argv) > 5 else 0.2
    report(out.name, write_clip(bc.trim(load(source), seconds, fade), out, target))


if __name__ == "__main__":
    main()
