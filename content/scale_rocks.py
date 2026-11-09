#!/usr/bin/env python3
"""Scale the stone and ore in generated maps: every quarry rock and ore node's amount times a factor, endless nodes left
alone. Written for "stone lasts 1.5 times longer" (8 Nov night, DESIGN.md "Raw and refined"); mapgen.py and groves.py
carry the same factor for maps made later. Hand made maps (equilibrium, mountain-hold) are rebuilt by hand_maps.py.

Usage: python3 -I content/scale_rocks.py <factor> <map stem> [<map stem> ...]
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mapgen  # noqa: E402

KINDS = {"quarry", "iron", "coal", "copper", "lapis", "silver"}
ENDLESS = 1000000


def main():
    factor = float(sys.argv[1])
    for stem in sys.argv[2:]:
        path = os.path.join(HERE, "maps", stem + ".json")
        with open(path) as f:
            m = json.load(f)
        if "prebuilt" in m:
            sys.exit(f"{stem}: a hand made map, rebuild it with hand_maps.py instead")
        n = 0
        for node in m["nodes"]:
            if node["kind"] in KINDS and node.get("amount", 0) < ENDLESS:
                node["amount"] = int(math.ceil(node["amount"] * factor))
                n += 1
        with open(path, "w") as f:
            f.write(mapgen.dump(m))
        print(f"{stem}: {n} rock and ore nodes times {factor:g}")


if __name__ == "__main__":
    main()
