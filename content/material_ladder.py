"""19 Nov night (Yassine: "at the beginning, with 0 planks we can't make anything but belt + sawmill and lumberjack and arrow turret.
The rest will be greyed because no planks yet ... Even the gate and others should use a bit of plank, maybe even stone if they are
level 2"). Every price follows a material ladder, small amounts (the material is the gate, not the wall):
- wood only, buildable from the first second: belt (and the bridge it lays), lumber camp, sawmill, arrow tower, palisade wall;
- level 1, everything else: a few planks on top of wood under 100;
- level 2: a little cut stone (blocks) on top, as check.py wants (the mine and the mason, which make the stone and the blocks,
  ask planks instead);
- level 3: a little iron on top (the forge, which makes the iron, asks stone instead).
Prints the table before and after. Run once: python3 -I content/material_ladder.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
NEW = {   # building or wall key: its new price (per tile for belts, per piece for walls, as each row prices it)
    "belt_junction": {"wood": 1, "plank": 1}, "belt_overflow": {"wood": 1, "plank": 1}, "belt_gate": {"wood": 2, "plank": 1},
    "storehouse": {"wood": 80, "plank": 20}, "unloader": {"wood": 20, "plank": 5},
    "walls/gate": {"wood": 15, "plank": 4},
    "belt_filter": {"wood": 3, "block": 1}, "watcher": {"wood": 3, "block": 1},
    "combiner": {"wood": 60, "block": 4}, "mason": {"wood": 60, "plank": 5},
    "point_maker": {"wood": 50, "block": 3}, "stick_maker": {"wood": 50, "block": 3},
    "mine": {"wood": 35, "plank": 5},
    "barracks": {"wood": 70, "block": 18, "iron": 5}, "outpost": {"wood": 60, "block": 12, "iron": 5},
}
p = os.path.join(HERE, "buildings.json")
s = open(p).read()
before = json.loads(s)
walls_at = s.index('"walls":')
for key, price in NEW.items():
    where, name = (walls_at, key.split("/")[1]) if key.startswith("walls/") else (0, key)
    m = re.compile(r'\n\s*"' + re.escape(name) + r'":\s*\{').search(s, where)
    assert m, key
    c = re.compile(r'"(cost|costPerTile)": \{[^}]*\}').search(s, m.end())
    assert c, key
    s = s[:c.start()] + f'"{c.group(1)}": ' + json.dumps(price) + s[c.end():]
after = json.loads(s)
open(p, "w").write(s)


def rows(b):
    out = {k: v for k, v in b.items() if isinstance(v, dict) and k != "walls"}
    out.update({"wall " + k: v for k, v in b["walls"].items()})
    return out


old, new = rows(before), rows(after)
for k in sorted(new, key=lambda k: (new[k].get("level", 0), k)):
    a = old[k].get("cost") or old[k].get("costPerTile")
    b = new[k].get("cost") or new[k].get("costPerTile")
    print(f"level {new[k].get('level')}  {k:22s} {a} -> {b}" if a != b else f"level {new[k].get('level')}  {k:22s} {b}")
