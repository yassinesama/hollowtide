"""Writes each building's and wall's bar "group" into buildings.json (17 Nov, Yassine: "No handwritten plz, have a group based
logic"; ui reads the group and content/bar.json, no list of its own). Run again after adding a building: it fills in a missing
group from GROUPS and leaves the rest of the file as it is.
Run: python3 -I content/bar_groups.py"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
GROUPS = {
    "belts": ["belt", "belt_water", "belt_junction", "belt_overflow"],
    "gather": ["lumber_camp", "mine"],
    "refine": ["sawmill", "mason", "combiner", "forge", "kiln", "pot_maker"],
    "store": ["storehouse", "unloader", "outpost"],
    "towers": ["arrow_tower", "ballista_mast", "catapult", "flame_tower", "harpoon_pier", "frost_tower", "tesla_tower", "holy_tower", "barracks"],
    "walls": ["palisade", "gate", "stone"],
    # Never on the bar: the fire is there from the start, a bridge lays itself, a stone gate comes from upgrading a gate.
    "hidden": ["hearthfire", "belt_bridge", "gate_stone"],
}


def main():
    path = os.path.join(HERE, "buildings.json")
    text = open(path).read()
    group_of = {k: g for g, ks in GROUPS.items() for k in ks}
    done = []
    for kind, group in group_of.items():
        # The row opens with '"kind": {' at 2 spaces (buildings) or 4 (walls); the group goes first in it.
        pat = re.compile(r'^( {2,4})"' + re.escape(kind) + r'":(\s*)\{(?!\s*"group")', re.M)
        text, n = pat.subn(lambda m: f'{m.group(1)}"{kind}":{m.group(2)}{{"group": "{group}", ', text, count=1)
        if n:
            done.append(kind)
    # A row that opened on its own line now reads '{"group": "x", ' then a newline: keep it tidy.
    text = re.sub(r'\{"group": "([a-z]+)", \n', r'{"group": "\1",\n', text)
    open(path, "w").write(text)
    print(f"groups written for {len(done)} rows")


if __name__ == "__main__":
    sys.exit(main())
