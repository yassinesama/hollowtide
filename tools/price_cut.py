#!/usr/bin/env python3
"""One pass of small content edits on buildings.json, by text so the hand layout is kept.

Usage: python3 tools/price_cut.py <path to buildings.json> <factor, for example 0.6>
- cuts the build cost of the listed kinds by the factor (wood rounded to 5, the rest to 1)
- stick and point makers move to level 2
- volley tower and ballista accept stone arrows
Written beside the file and renamed over it, so the game never reads half a file.
"""
import os
import re
import sys

CUT = ["arrow_tower", "ballista_mast", "volley_tower", "catapult", "mine", "sawmill", "mason", "combiner",
       "stick_maker", "point_maker", "forge", "unloader", "barracks", "outpost"]


def cut_cost(text, kind, factor):
    start = text.find('"%s": {' % kind)
    if start < 0:
        print("skip, not found:", kind)
        return text
    m = re.compile(r'"cost": \{([^}]*)\}').search(text, start)

    def one(n):
        item, value = n.group(1), float(n.group(2)) * factor
        value = max(5, 5 * round(value / 5)) if item == "wood" else max(1, round(value))
        return '"%s": %d' % (item, value)

    new = '"cost": {%s}' % re.sub(r'"(\w+)": (\d+)', one, m.group(1))
    print(kind, m.group(0), "->", new)
    return text[:m.start()] + new + text[m.end():]


def main():
    path, factor = sys.argv[1], float(sys.argv[2])
    text = open(path).read()
    for kind in CUT:
        text = cut_cost(text, kind, factor)
    for kind in ("stick_maker", "point_maker"):
        start = text.find('"%s": {' % kind)
        at = text.find('"level": 3', start)
        if start >= 0 and 0 <= at - start < 400:
            text = text[:at] + '"level": 2' + text[at + 10:]
            print(kind, "level 3 -> 2")
    swaps = [
        ('"feedPriority": ["iron", "wood"]', '"feedPriority": ["iron", "stone_arrow", "wood"]'),
        ('"storeMax": 50, "pierceCount": 5},\n',
         '"storeMax": 50, "pierceCount": 5},\n      "stone_arrow": {"projectile": "bolt", "damageKind": "physical", '
         '"damage": 110, "shotsPerSecond": 0.333, "effect": "pierce", "shotsPerItem": 6, "storeMax": 50, '
         '"pierceCount": 5},\n'),
        ('"volleyArrows": 12, "feedPriority": ["wood"]', '"volleyArrows": 12, "feedPriority": ["stone_arrow", "wood"]'),
        ('"splashRadius": 2.5, "shotsPerItem": 2, "storeMax": 40}\n',
         '"splashRadius": 2.5, "shotsPerItem": 2, "storeMax": 40},\n      "stone_arrow": {"projectile": "volley", '
         '"damageKind": "physical", "damage": 14, "shotsPerSecond": 0.4, "effect": null, "splashRadius": 2.5, '
         '"shotsPerItem": 2, "storeMax": 40}\n'),
    ]
    for old, new in swaps:
        if text.count(old) == 1:
            text = text.replace(old, new)
            print("ammo edit done:", old[:40])
        else:
            print("ammo edit SKIPPED (found %d times):" % text.count(old), old[:40])
    tmp = path + ".new"
    open(tmp, "w").write(text)
    os.replace(tmp, path)


if __name__ == "__main__":
    main()
