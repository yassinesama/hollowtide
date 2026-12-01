"""1 Dec (his words, the two rifts: "even with 6 or more lumber jack, we don't have enough wood to build defenses ... I think the wood
should arrive twice as fast on that map"). For each map named below, every tree is cut that many times faster (its node "purity", which
the rules' camp speed and the camp's card read) and holds that many times the wood (so the woods last as long as before). Run after the
map's own maker; it sets the values from the base tree (TREE_WOOD), so running it twice changes nothing.
Usage: python3 -I content/wood_speed.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
TREE_WOOD = 40          # one tree's wood on a plain map (content/map_from_design.py, the hand made maps)
WOOD_SPEED = {"two-gates": 2}


def main():
    for name, speed in WOOD_SPEED.items():
        path = os.path.join(HERE, "maps", name + ".json")
        text = open(path).read()
        # one tree per line, as the map makers write them: only its amount and purity change, the rest of the file stays as it is
        tree = re.compile(r'(\{"id": "woods_[^"]*", "kind": "woods", [^\n]*?"amount": )[0-9.]+(, "purity": )[0-9.]+')
        text, n = tree.subn(lambda m: f"{m.group(1)}{TREE_WOOD * speed}{m.group(2)}{float(speed)}", text)
        trees = sum(1 for x in json.loads(text)["nodes"] if x["kind"] == "woods")
        if n != trees:
            raise SystemExit(f"{name}: {n} tree lines changed of {trees} trees: the map's layout changed, fix this step")
        open(path, "w").write(text)
        print(f"{name}: {n} trees cut {speed} times faster, {TREE_WOOD * speed} wood each")


if __name__ == "__main__":
    main()
