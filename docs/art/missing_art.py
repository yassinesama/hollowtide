"""Which content things have no model of their own (feel, 18 Nov). Prints one line per thing: kind, name, what it has.

A building counts as modelled when a glb of its name (or of world's OakBuildings file for it) is under Art/Models or Art/Feel.
An enemy counts when a glb of its name is there, or CreatureLook names a skinned body for it. An item counts with
item_<name>.glb. A projectile counts with <name>.glb. Everything else is listed as missing, for the gap list.
Usage: python3 docs/art/missing_art.py
"""
import json
import os
import re

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
ART = os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art")
GAME = os.path.join(REPO, "unity", "Assets", "Hollowtide", "World", "Game")


def glbs():
    names = set()
    for root, _, files in os.walk(ART):
        names.update(f[:-4] for f in files if f.endswith(".glb"))
    return names


def load(name):
    with open(os.path.join(REPO, "content", name)) as f:
        return json.load(f)


def flat(d):
    """content files keep rows either at the top or under group keys; yield (name, row) for rows with a displayName."""
    for k, v in d.items():
        if isinstance(v, dict) and ("displayName" in v or "hp" in v):
            yield k, v
        elif isinstance(v, dict):
            yield from flat(v)


def main():
    have = glbs()
    wg = open(os.path.join(GAME, "WorldGame.cs")).read()
    oak = dict(re.findall(r'\("([a-z_]+)", "([a-z_]+)"\)', wg[wg.index("OakBuildings ="):wg.index("OakBuildings =") + 1200]))
    look = open(os.path.join(GAME, "CreatureLook.cs")).read()
    skinned = set(re.findall(r'"([a-z_]+)" => \("Characters/', look))
    rows = []
    for name, row in flat(load("buildings.json")):
        if row.get("group") == "hidden":
            continue
        ok = name in have or oak.get(name, "") in have
        rows.append(("building", name, row.get("group", "?"), ok))
    for name, row in flat(load("enemies.json")):
        ok = name in have or name in skinned
        rows.append(("enemy", name, "skinned" if name in skinned else "", ok))
    shots = set(re.findall(r'"projectile": *"([A-Za-z_]+)"', open(os.path.join(REPO, "content", "buildings.json")).read()))
    shots |= set(re.findall(r'"projectile": *"([A-Za-z_]+)"', open(os.path.join(REPO, "content", "units.json")).read()))
    for name in sorted(shots):
        rows.append(("projectile", name, "", name in have))
    for name, row in flat(load("items.json")):
        rows.append(("item", name, "", "item_" + name in have))
    for kind, name, note, ok in rows:
        if not ok:
            print(f"{kind:10} {name:22} {note}")
    print("checked", len(rows), "missing", sum(1 for r in rows if not r[3]))


if __name__ == "__main__":
    main()
