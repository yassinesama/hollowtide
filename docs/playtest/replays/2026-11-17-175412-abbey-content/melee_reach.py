"""Melee reach and stagger (12 and 13 Nov, Yassine: "monsters hit from too far").

A melee enemy's "range" is metres beyond its own edge (sim Content.cs). Against the hero or a unit the sim adds a 0.5 m
margin and measures to the target's centre, so the air left between the bodies is range + 0.5 - target radius
(hero 0.4). Against a building it is range itself. Above 1.0 an enemy shoots instead of striking, so a melee kind stays
at 1.0 or less.

A small kind gets range 0.25: 0.25 + 0.5 - 0.4 = 0.35 m of air against the hero, 0.25 m against a building.
Before, with no range key, the default 1.0 left 1.1 m of air. A big kind keeps a reach that fits its arms: 0.35 m more
for every metre of radius past 0.5, rounded to 0.05, at most 1.0.

It also marks the kinds the hero's sword does not stagger ("noStagger": the golem, every boss, the shield husk).

Run: python3 -I content/melee_reach.py  (prints before and after; rewrites enemies.json in place, keeping its layout)
"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
PATH = os.path.join(HERE, "enemies.json")
SMALL = 0.25
PER_METRE = 0.35
MELEE_MAX = 1.0
HERO_RADIUS, MARGIN = 0.4, 0.5
HEAVY = {"golem", "shield_husk"}


def reach(size):
    r = size / 2
    return min(MELEE_MAX, round((SMALL + PER_METRE * max(0.0, r - 0.5)) * 20) / 20)


def main():
    with open(PATH) as f:
        text = f.read()
    rows = json.loads(text)
    for kind, e in rows.items():
        if not isinstance(e, dict) or e.get("range", 0) > MELEE_MAX:
            continue   # ranged kinds keep their range
        size = e.get("size", 0.8)
        new = reach(size)
        before = e.get("range", 1.0)
        start = text.index(f'\n  "{kind}": {{')
        end = text.find('\n  "', start + 1)
        end = len(text) if end < 0 else end
        block = text[start:end]
        if '"range":' in block:
            block = re.sub(r'"range": [\d.]+', f'"range": {new:g}', block)
        else:
            block = re.sub(r'("size": [\d.]+, )', rf'\1"range": {new:g}, ', block, count=1)
        stagger = (e.get("boss") or kind in HEAVY)
        if stagger and '"noStagger"' not in block:
            block = re.sub(r'("range": [\d.]+, )', r'\1"noStagger": true, ', block, count=1)
        text = text[:start] + block + text[end:]
        air = lambda r: r + MARGIN - HERO_RADIUS
        print(f"{kind:15} size {size:g}: range {before:g} -> {new:g}, air to the hero {air(before):.2f} -> {air(new):.2f} m"
              f"{', no stagger' if stagger else ''}")
    json.loads(text)
    with open(PATH, "w") as f:
        f.write(text)


if __name__ == "__main__":
    main()
