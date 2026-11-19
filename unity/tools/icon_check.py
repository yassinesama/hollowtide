#!/usr/bin/env python3
# 19 Nov (Yassine: the new buildings show no picture): every content building, wall, gate and enemy that is not retired or hidden
# from the bar must have its own icon, and that icon must not be the "?" tile. Prints one line per missing one; exit 1 when any.
# Usage: python3 icon_check.py [repo root]
import hashlib, json, os, sys

root = sys.argv[1] if len(sys.argv) > 1 else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
icons = os.path.join(root, "unity/Assets/Hollowtide/UI/Resources/Icons")
# The bytes IconRender.Unknown writes (the "?" tile at the icon size); every "?" file is this exact file.
QUESTION_MD5 = "f4010dc77f851d85fbbae61c9015af68"


def md5(path):
    with open(path, "rb") as f:
        return hashlib.md5(f.read()).hexdigest()


wanted = []   # (folder, kind)
buildings = json.load(open(os.path.join(root, "content/buildings.json")))
for kind, row in buildings.items():
    if kind == "walls":
        for w, wrow in row.items():
            if not wrow.get("retired"):
                wanted.append(("Buildings", w))
    elif isinstance(row, dict) and ("group" in row or "shape" in row) and not row.get("retired"):
        wanted.append(("Buildings", kind))
enemies = json.load(open(os.path.join(root, "content/enemies.json")))
for kind, row in (enemies.get("enemies", enemies) if isinstance(enemies, dict) else {}).items():
    if isinstance(row, dict) and not row.get("retired"):
        wanted.append(("Enemies", kind))

bad = []
for folder, kind in wanted:
    path = os.path.join(icons, folder, kind + ".png")
    if not os.path.exists(path):
        bad.append(f"{folder}/{kind}: no icon")
    elif md5(path) == QUESTION_MD5:
        bad.append(f"{folder}/{kind}: the ? tile")
for line in bad:
    print("icon check: " + line)
print(f"icon check: {len(wanted)} kinds, {len(bad)} without a real icon")
sys.exit(1 if bad else 0)
