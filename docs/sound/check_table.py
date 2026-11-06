#!/usr/bin/env python3
"""Check content/sounds.json: it parses, and every clip it names is in Art/Audio with a .meta file.

Usage: check_table.py
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
AUDIO = ROOT / "unity/Assets/Hollowtide/Art/Audio"
table = json.loads((ROOT / "content/sounds.json").read_text())
names = set()
for part in ("events", "loops", "random"):
    for row in table[part].values():
        clip = row.get("clip", [])
        names.update([clip] if isinstance(clip, str) else clip)
missing = sorted(n for n in names if not (AUDIO / n).exists() or not (AUDIO / f"{n}.meta").exists())
print(f"{len(names)} clips named, missing: {missing or 'none'}")
