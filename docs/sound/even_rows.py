#!/usr/bin/env python3
"""Set the volume of sound table rows so each plays at one loudness in the game, without touching the clips.

Usage: even_rows.py <target dB> <row name> [<row name> ...]
Game loudness = the clip's loudest tenth of a second + 20 log10(row volume). For a row with several clips the
average of their loudness in dB is used. A volume above 1 is not possible in the game: such a row is set to 1 and
printed with how far it falls short, and its clip needs level_clip.py instead.
Only the "volume" value of each named row in content/sounds.json is changed, the rest of the file stays as written.
"""
import json
import pathlib
import re
import sys

import numpy as np

from build_footsteps import loudest_tenth
from measure_steps import load

ROOT = pathlib.Path(__file__).resolve().parents[2]
AUDIO = ROOT / "unity/Assets/Hollowtide/Art/Audio"
TABLE = ROOT / "content/sounds.json"


def main():
    target = float(sys.argv[1])
    text = TABLE.read_text()
    rows = json.loads(text)["events"]
    for name in sys.argv[2:]:
        clip = rows[name]["clip"]
        clips = [clip] if isinstance(clip, str) else clip
        level = float(np.mean([20 * np.log10(loudest_tenth(load(AUDIO / c))) for c in clips]))
        volume = min(1.0, round(10 ** ((target - level) / 20), 2))
        short = target - (level + 20 * np.log10(volume))
        line = re.search(r'^\s*"' + re.escape(name) + r'":\s*\{.*\},?$', text, re.M)
        old = line.group(0)
        if '"volume"' in old:
            new = re.sub(r'"volume":\s*[0-9.]+', f'"volume": {volume}', old)
        else:
            new = old.replace('{"clip"', '{"volume": ' + str(volume) + ', "clip"', 1)
            new = re.sub(r'\{"volume": ([0-9.]+), ("clip": (?:"[^"]*"|\[[^\]]*\]))', r'{\2, "volume": \1', new)
        text = text.replace(old, new)
        note = f", {short:.1f} dB short: level the clip" if short > 0.5 else ""
        print(f"{name:24} clips {level:6.1f} dB   volume {volume:.2f}   game {level + 20 * np.log10(volume):6.1f} dB{note}")
    TABLE.write_text(text)


if __name__ == "__main__":
    main()
