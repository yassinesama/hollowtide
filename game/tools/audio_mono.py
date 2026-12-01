#!/usr/bin/env python3
"""Sound effects played in one channel (1 Dec, his ask: "make them mono" to shrink the game).

Unity keeps a stereo sound as two channels; "force to mono" in its import settings keeps one, half the bytes. The game places
each sound effect in the world itself, so the left and right of the file are not heard anyway. Music and the long background
loops (wind, crickets, fire) keep their two channels: there the width is part of the sound.

  python3 -I game/tools/audio_mono.py           list the stereo sound effects and what they would save
  python3 -I game/tools/audio_mono.py --apply   set force to mono on them (their .meta files)
"""
import os
import re
import subprocess
import sys

AUDIO = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "Hollowtide", "Art", "Audio")
KEEP_WIDE = re.compile(r"^music_|ambient|ambience|loop|wind|cricket|crackl", re.I)


def say(line):
    print("audio mono: " + line, flush=True)


def channels(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=channels",
                          "-of", "csv=p=0", path], capture_output=True, text=True).stdout.strip()
    return int(out) if out.isdigit() else 0


def main():
    apply = "--apply" in sys.argv[1:]
    picked, saved, kept = 0, 0, []
    for f in sorted(os.listdir(AUDIO)):
        meta = os.path.join(AUDIO, f + ".meta")
        if f.endswith(".meta") or not os.path.exists(meta):
            continue
        if KEEP_WIDE.search(f):
            kept.append(f)
            continue
        if channels(os.path.join(AUDIO, f)) < 2:
            continue
        text = open(meta).read()
        if "forceToMono: 0" not in text:
            continue
        picked += 1
        saved += os.path.getsize(os.path.join(AUDIO, f)) // 2
        if apply:
            open(meta, "w").write(text.replace("forceToMono: 0", "forceToMono: 1", 1))
    say(f"{picked} stereo sound effects {'set to mono' if apply else 'would go mono'}, about {saved / 1048576:.1f} MB of source files saved")
    say(f"kept in stereo: {', '.join(kept)}")


if __name__ == "__main__":
    main()
