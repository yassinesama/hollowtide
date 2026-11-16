#!/usr/bin/env python3
"""Every kind the game shows that still has no real picture, so it shows the "?" tile (16 Nov, Yassine: "placeholder should be ?").

Usage: python3 unity/Assets/Hollowtide/UI/Check~/missing_icons.py   (from the repo root, or give the repo root as the first argument)
Reads content/{enemies,units,buildings,items}.json and looks for unity/Assets/Hollowtide/UI/Resources/Icons/<Group>/<kind>.png.
"""
import json
import os
import sys

here = os.path.dirname(os.path.abspath(__file__))
repo = sys.argv[1] if len(sys.argv) > 1 else os.path.abspath(os.path.join(here, "..", "..", "..", "..", ".."))
icons = os.path.join(repo, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")


def kinds(name, walls_inside=False):
    with open(os.path.join(repo, "content", name + ".json")) as f:
        data = json.load(f)
    for k, v in data.items():
        if not isinstance(v, dict):
            continue
        if walls_inside and k == "walls":
            for wk, wv in v.items():
                if isinstance(wv, dict):
                    yield wk
            continue
        yield k


missing = []
for file, group, walls in (("enemies", "Enemies", False), ("units", "Units", False), ("buildings", "Buildings", True), ("items", "Items", False)):
    for k in kinds(file, walls):
        if not os.path.exists(os.path.join(icons, group, k + ".png")):
            missing.append(f"{group}/{k}")

if missing:
    print(f"{len(missing)} kinds still show the ? tile:")
    for m in missing:
        print("  " + m)
else:
    print("every kind has its own picture")
