"""Writes the small test maps the headless scene test plays (12 Nov). Each is fixed by hand, nothing random, and none is on
the player's map list (GameMaps.cs names the five player maps; these load by id only, like testbed).

Run: python3 -I content/test_maps.py

All maps are 60 by 60 tiles (1 tile = 1 metre), origin in the centre, so x and y run from -30 to 30. North is +y.

test-flat-arena: flat open ground, the Hearthfire at (0, 0), one rift far off in a corner, no nodes at all.
test-cliff-ramp: a plateau 6 m high (the game's one plateau height) over the north half, one ramp in its south edge, the
    Hearthfire on the low ground to the south.
test-frozen-lake: a ridge of rock across the map from edge to edge at y = 0. It has one land gap, closed by a palisade that
    runs into the rock at both ends, and a lake that cuts the ridge. Frozen, the ice is the shorter way; thawed, the
    palisade is the only way.
test-walled-ring: a ring of palisades round the Hearthfire with one gate (3 wide, the only width a gate has) in the south side, room for a combiner
    inside, open ground outside.
"""
import json

import os

HERE = os.path.dirname(os.path.abspath(__file__))


def menu_words():   # -I leaves this folder off sys.path, so the table is loaded by path
    import importlib.util
    spec = importlib.util.spec_from_file_location("menu_words", os.path.join(HERE, "menu_words.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod
SIZE = 60
HALF = SIZE // 2


def base(name, fire, rifts):
    return {
        "lengthsIn": "tiles", "tileMetres": 1, "name": name, "width": SIZE, "height": SIZE, "origin": "centre",
        "maxRing": 3,
        "hearthfire": {"pos": fire}, "startRevealRadius": SIZE, "fireClearTiles": 4, "startLevel": 3,
        "startPile": {"wood": 600, "stone": 200, "block": 200},
        "riftsAlwaysVisible": True,
        "nodes": [], "water": [], "mountains": [], "forest": [], "plateaus": [],
        "rifts": [{"id": f"rift_{i + 1}", "pos": p} for i, p in enumerate(rifts)],
    }


def flat_arena():
    return base("Test: flat arena", [0, 0], [[26, 26]])


def cliff_ramp():
    m = base("Test: cliff and ramp", [0, -20], [[0, 25]])
    # The plateau covers y from 0 to the north edge. The ramp is the edge segment (-3, 0) to (3, 0): its top is that
    # segment and it runs 9 m down to the south, so its foot is the line y = -9.
    m["plateaus"] = [{"id": "test_cliff", "polygon": [[-HALF, 0], [HALF, 0], [HALF, HALF], [-HALF, HALF]],
                      "ramps": [[[-3, 0], [3, 0]]]}]
    return m


def frozen_lake():
    m = base("Test: frozen lake", [0, -22], [[0, 24]])
    # The ridge: rock from y -2 to 2 across the whole width, broken twice. The land gap is x -20 to -16, the lake cuts it
    # at x 4 to 20 and runs from y -8 to 8 so the ice is a real crossing.
    rock = [(-HALF, -20), (-16, 5), (19, HALF)]
    m["mountains"] = [{"id": f"ridge_{i + 1}", "polygon": [[x0, -2], [x1, -2], [x1, 2], [x0, 2]]}
                      for i, (x0, x1) in enumerate(rock)]
    m["water"] = [{"id": "test_lake", "freezes": True, "polygon": [[4, -8], [20, -8], [20, 8], [4, 8]]}]
    # The fence goes from rock edge to rock edge across the gap (a wall may not stand on rock), so there is no lane round either end.
    m["prebuilt"] = {"walls": [{"from": [-20, 0], "to": [-16, 0], "kind": "palisade"}]}
    return m


def walled_ring():
    m = base("Test: walled ring", [0, 0], [[0, 26]])
    # A square of palisades 24 by 24 round the fire (prebuilt walls run on tile corners, north, south, east or west),
    # with a gate 3 wide (buildings.json walls gate "width") near the middle of the south side. A combiner at (0, 6) is 6 m from the north wall, and a
    # bone archer (range 10) at (0, 15) outside reaches it.
    r = 12
    m["prebuilt"] = {"walls": [
        {"from": [-r, r], "to": [r, r], "kind": "palisade"},
        {"from": [r, -r], "to": [r, r], "kind": "palisade"},
        {"from": [-r, -r], "to": [-r, r], "kind": "palisade"},
        {"from": [-r, -r], "to": [-2, -r], "kind": "palisade"},
        {"from": [-2, -r], "to": [1, -r], "kind": "gate"},
        {"from": [1, -r], "to": [r, -r], "kind": "palisade"},
    ]}
    return m


def belt_lab():
    # Yassine 13 Nov: "a map empty but with just reprs of the belts working maybe with a mine on one side and storage".
    # Flat grass, no rift and no night (dayOnly), everything unlocked (startLevel 3, maxRing 3), a big pile.
    # West: stone, coal and iron ore 6 tiles apart, one mine's work circle (8) reaches its own rock, and a clump of trees.
    # East: the Hearthfire at (14, 4) and a storehouse below it at (14, -5). Free ground from x -15 to x 11: about 28 tiles.
    m = base("Test: belt lab", [14, 4], [])
    m["dayOnly"] = True
    m["buildAnywhere"] = True   # no build circle round the hero (sim, 13 Nov)
    m["startPile"] = {"wood": 1500, "stone": 300, "block": 300, "iron": 300, "coal": 200}
    m["nodes"] = [
        {"id": "lab_stone_1", "kind": "quarry", "pos": [-20, 6], "radius": 2.5, "amount": 2000, "purity": 1.0},
        {"id": "lab_coal_1", "kind": "coal", "pos": [-20, 0], "radius": 2.5, "amount": 2000, "purity": 1.0},
        {"id": "lab_iron_1", "kind": "iron", "pos": [-20, -6], "radius": 2.5, "amount": 2000, "purity": 1.0},
    ] + [{"id": f"woods_lab_{i + 1}", "kind": "woods", "pos": p, "radius": 1.0, "amount": 400, "purity": 1.0}
         for i, p in enumerate([[-25, 13], [-23, 13], [-25, 15], [-23, 15]])]
    m["prebuilt"] = {"buildings": [{"kind": "storehouse", "pos": [14, -5], "rotation": 0}]}
    return m


MAPS = {"test-flat-arena": flat_arena, "test-cliff-ramp": cliff_ramp, "test-frozen-lake": frozen_lake,
        "test-walled-ring": walled_ring, "test-belt-lab": belt_lab}

if __name__ == "__main__":
    for name, make in MAPS.items():
        path = os.path.join(HERE, "maps", name + ".json")
        with open(path, "w") as f:
            json.dump(menu_words().apply(name, make()), f, indent=2)
            f.write("\n")
        print("wrote", path)
