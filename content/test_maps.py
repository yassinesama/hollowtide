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


def grove(name, x, y, amount):   # FTT-490: x, y is where the grove stands, always beside its camp, never under it
    """A grove for check_groves: ids start with woods_, the head is `name` and its three trees are name_1 to name_3 (a grove is the ids that
    differ only by the last number), each within two metres of the head, so it is one connected piece."""
    return [{"id": name, "kind": "woods", "pos": [x, y], "radius": 1.0, "amount": amount, "purity": 1.0}] + \
        [{"id": f"{name}_{n + 1}", "kind": "woods", "pos": [x + dx, y + dy], "radius": 1.0, "amount": 400, "purity": 1.0} for n, (dx, dy) in enumerate([(0, 2), (-2, 0), (-2, 2)])]


GROUND = ("stake_trap", "belt_bridge", "belt_elevator", "belt_water")


def ground(m, kind, x, y, i, entry):
    """FTT-419: the four things that are not a building on flat ground get their ground, so they stand and work like the rest. A source camp
    on trees feeds a belt down the bay (x + 0.5) into a storehouse at (x, y - 6), as the other bays have, and the ground is round that belt:
    a pond the belt crosses (water belt), a cliff step it climbs (elevator), a second belt it crosses (bridge). The stake trap is a row of
    stakes with nothing to feed."""
    pre = m.setdefault("prebuilt", {"buildings": [], "splitters": [], "belts": [], "walls": []})
    if kind == "stake_trap":
        pre.setdefault("traps", []).append({"kind": kind, "from": [x - 4, y], "to": [x + 4, y]})
        entry["ground"] = "trap row"
        return
    sy = y + 9
    m["nodes"] += grove(f"woods_gal{i}", x - 3, sy, 5000)   # rules 156 (FTT-490): a camp stands beside its trees, 3 m east of the grove, within its 8 tiles
    pre["buildings"] += [{"kind": "lumber_camp", "pos": [x, sy], "rotation": 0}, {"kind": "storehouse", "pos": [x, y - 6], "rotation": 0}]
    if kind == "belt_water":
        # land belt to the shore, a water belt over the pond (its shore tiles at both ends), land belt on to the store
        m["water"].append({"id": f"gal_pond_{i}", "polygon": [[x - 3, y + 3], [x + 4, y + 3], [x + 4, y - 1], [x - 3, y - 1]]})
        pre["belts"] += [[[x + 0.5, sy - 0.5], [x + 0.5, y + 4.5]], {"points": [[x + 0.5, y + 3.5], [x + 0.5, y - 1.5]], "kind": "belt_water"}, [[x + 0.5, y - 2.5], [x + 0.5, y - 4.5]]]
        entry["ground"] = "pond"
        return
    pre["belts"].append([[x + 0.5, sy - 0.5], [x + 0.5, y - 4.5]])
    if kind == "belt_water":
        pass
    elif kind == "belt_elevator":
        m["plateaus"].append({"id": f"gal_step_{i}", "height": 3, "polygon": [[x - 4, y + 4], [x + 5, y + 4], [x + 5, y - 8], [x - 4, y - 8]], "ramps": [[[x + 5, y - 5], [x + 5, y - 1]]]})   # a plateau needs a ramp for people; the belt climbs by elevator
        entry["ground"] = "cliff step"
    else:
        pre["belts"].append([[x - 4.5, y + 0.5], [x + 5.5, y + 0.5]])   # a second line straight across the first: the crossing is the bridge
        entry["ground"] = "crossing belt"


def gallery():
    """FTT-419, his order 27 Nov: every building of the rules standing and working on one review map, no enemies, no fog. Made from
    content/buildings.json, so a new row stands on it the next time this runs (the test fails until it does). One bay per building, 12
    tiles apart in rows by group, each bay with a source above (a camp on trees, or a mine on its rock) whose belt runs into the
    building, and a storehouse below it takes what it hands on. "gallery" lists each bay's kind, label (the building's name) and place."""
    rules = json.load(open(os.path.join(HERE, "buildings.json")))
    order = ["gather", "refine", "belts", "towers", "store"]
    skip = {"walls", "hearthfire", "belt", "belt_bridge", "belt_elevator", "belt_water"}   # the belt is every line; the other three need a cliff, a gap or a lake
    kinds = [k for g in order for k, v in rules.items() if isinstance(v, dict) and v.get("group") == g and k not in skip]
    kinds += [k for k, v in rules.items() if isinstance(v, dict) and k not in skip and k not in kinds and k != "walls" and v.get("group") not in ("hidden",)]
    kinds += [k for k in ("belt_bridge", "belt_elevator", "belt_water") if k in rules]
    per_row, step, rowh = 8, 12, 24
    rows = -(-len(kinds) // per_row)
    width, height = per_row * step + 16, rows * rowh + 16
    m = base("Test: gallery", [width // 2 - 4, height // 2 - 4], [])
    m.update({"width": width, "height": height, "dayOnly": True, "buildAnywhere": True, "endlessPile": True, "startRevealRadius": max(width, height)})
    m["startPile"] = {"wood": 1500, "stone": 300, "block": 300, "iron": 300, "coal": 200, "plank": 300}
    nodes, buildings, belts, label = [], [], [], []
    m["nodes"] = nodes
    m["prebuilt"] = {"buildings": buildings, "splitters": [], "belts": belts, "walls": []}
    ore = {"mine": "quarry", "sawmill": "woods", "mason": "quarry", "forge": "iron", "combiner": "coal"}
    for i, kind in enumerate(kinds):
        r, c = divmod(i, per_row)
        x = int(-width / 2 + 12 + c * step)
        y = int(height / 2 - 12 - r * rowh)
        row = rules[kind]
        label.append({"kind": kind, "label": row.get("displayName") or kind, "pos": [x, y - 13]})
        if kind in GROUND:
            ground(m, kind, x, y, i, label[-1])
            continue
        cx, cy = (x + 0.5, y + 0.5) if row.get("tiles", 1) % 2 else (x, y)   # an odd side stands on a tile centre, an even side on a corner (check.snaps)
        feed = ore.get(kind, "woods")
        src = "mine" if feed != "woods" else "lumber_camp"
        sy = y + 9
        if kind in ("lumber_camp", "mine", "fishery"):
            src = None
            if kind == "lumber_camp":
                nodes += grove("woods_gal_lumber_camp", x - 3, y, 5000)   # beside the camp under test, never under it (rules 156)
            else:
                nodes.append({"id": f"gal_{kind}", "kind": {"mine": "quarry", "fishery": "pond"}[kind], "pos": [x - 5, y], "radius": 2.5, "amount": 5000, "purity": 1.0})   # rock 5 m west: the mine beside it, within its 8 tiles (rules 156)
            if kind == "mine":
                # a mine on a quarry head has 3 more boulders inside its work circle (check_flat: a rock group), numbered so they are not heads
                nodes += [{"id": f"gal_mine_{n + 1}", "kind": "quarry", "pos": [x + dx, y + dy], "radius": 1.0, "amount": 400, "purity": 1.0} for n, (dx, dy) in enumerate([(-8, 0), (-5, 3), (-5, -3)])]
            buildings.append({"kind": kind, "pos": [x, y], "rotation": 0})
            belts.append([[x + 0.5, y - 0.5], [x + 0.5, y - 4.5]])
            buildings.append({"kind": "storehouse", "pos": [x, y - 6], "rotation": 0})
            continue
        if src:
            if feed == "woods":
                nodes += grove(f"woods_gal{i}", x - 3, sy, 5000)
            else:
                nodes.append({"id": f"gal_src_{i}", "kind": feed, "pos": [x - 5, sy], "radius": 2.5, "amount": 5000, "purity": 1.0})
            buildings.append({"kind": src, "pos": [x, sy], "rotation": 0})
        if row.get("kind") == "refiner":
            buildings.append({"kind": kind, "pos": [x + 0.5, y], "rotation": 0})
            belts.append([[x + 0.5, sy - 0.5], [x + 0.5, y + 1.5]])   # a belt ends on the tile in front of the refiner's entry end
            belts.append([[x + 0.5, y - 1.5], [x + 0.5, y - 4.5]])
            buildings.append({"kind": "storehouse", "pos": [x, y - 6], "rotation": 0})
        elif row.get("watcher"):
            buildings.append({"kind": kind, "pos": [x + 1.5, y - 0.5], "rotation": 90})   # beside a straight belt, its front towards the belt
            belts.append([[x + 0.5, sy - 0.5], [x + 0.5, y - 4.5]])
            buildings.append({"kind": "storehouse", "pos": [x, y - 6], "rotation": 0})
        elif row.get("shape") == "junction":
            buildings.append({"kind": kind, "pos": [x + 0.5, y + 0.5], "rotation": 0})
            belts.append([[x + 0.5, sy - 0.5], [x + 0.5, y + 0.5]])
            belts.append([[x + 0.5, y + 0.5], [x + 0.5, y - 4.5]])
            buildings.append({"kind": "storehouse", "pos": [x, y - 6], "rotation": 0})
        elif row.get("kind") == "tower":
            buildings.append({"kind": kind, "pos": [cx, cy], "rotation": 0, "fill": 1.0})
            belts.append([[x + 0.5, sy - 0.5], [x + 0.5, y + (2.5 if kind == "catapult" else 0.5)]])
        elif kind == "unloader":
            buildings.append({"kind": "storehouse", "pos": [x, y - 2], "rotation": 0})   # an unloader works off the store it touches (both are 2 across now, so their centres are 2 apart; at 3 a tile of ground lay between them and the rules said no_store)
            buildings.append({"kind": kind, "pos": [x, y], "rotation": 0, "item": "wood"})
        else:
            buildings.append({"kind": kind, "pos": [cx, cy], "rotation": 0})
            if row.get("kind") in ("barracks", "outpost", "storehouse"):
                belts.append([[x + 0.5, sy - 0.5], [x + 0.5, y + (1.5 if kind == "outpost" else 2.5)]])
    m["gallery"] = label
    return m


MAPS = {"test-flat-arena": flat_arena, "test-cliff-ramp": cliff_ramp, "test-frozen-lake": frozen_lake,
        "test-walled-ring": walled_ring, "test-belt-lab": belt_lab, "test-gallery": gallery}

if __name__ == "__main__":
    for name, make in MAPS.items():
        path = os.path.join(HERE, "maps", name + ".json")
        with open(path, "w") as f:
            json.dump(menu_words().apply(name, make()), f, indent=2)
            f.write("\n")
        print("wrote", path)
