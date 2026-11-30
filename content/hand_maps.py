"""The hand-made maps, drawn below in the old two metre tiles and written in one metre tiles (halve_grid.py): content/maps/first.json, equilibrium.json and mountain-hold.json, with their pictures in docs/map.

Usage: python3 -I -B hand_maps.py first equilibrium mountain-hold barracks testbed

first: its lake, rocks, plateaus, rifts, ruins and resource nodes stay as drawn by hand. A map still in the old world
units is halved first, and every node moves to the nearest free tile. The woods that fill the map (clusters.py) are
grown again each run.

equilibrium: the whole prebuilt layout is written below in tile numbers: (i, j) is the tile whose south west corner is
(i, j), so its centre is (i + 0.5, j + 0.5). A belt runs from a building's tile or a fork to a building's tile or a
fork. West and east are mirrors: tile i on one side is tile -1 - i on the other.
"""
import glob
import importlib.util
import json
import math
import os
import random
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)


def load_module(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


terrain = load_module("terrain")
groves = load_module("groves")
clusters = load_module("clusters")
mapgen = load_module("mapgen")
halve_grid = load_module("halve_grid")
detail = load_module("detail")
smooth_waves = load_module("smooth_waves")
FILLER = re.compile(r"_wood_|_loose_")
LIGHT_GROVES = "woods_light_"  # the two groves add_light_groves puts in


def add_light_groves(m, spots, amount=groves.TREE_WOOD):
    """Two more woods in the start light (Yassine, 6 Nov, build 7: "more trees in the base"). They go in before the filler
    woods, which then leave a lane to them."""
    new = []
    for k, (x, y, trees) in enumerate(spots, 1):
        new += groves.nodes(f"{LIGHT_GROVES}{k}", x, y, trees, amount, 1.0, turn=groves.away(x, y, m["hearthfire"]["pos"]))
    m["nodes"] += new


def regroup(m):
    """The hand-placed groves become clusters growing away from the fire. Each keeps its first tree, its id and its wood, so a
    camp or a tutorial spot on that tree stays right."""
    fire = m["hearthfire"]["pos"]
    groups, out = {}, []
    for n in m["nodes"]:
        if n["kind"] == "woods":
            groups.setdefault(group_of(n), []).append(n)
        else:
            out.append(n)
    for gid, trees in groups.items():
        head = trees[0]
        size = 7 + sum(map(ord, gid)) % 3  # 7 to 9, the same each run
        new = groves.nodes(gid, *head["pos"], size, head["amount"], head["purity"], turn=groves.away(*head["pos"], fire))
        new[0]["id"] = head["id"]
        out += new
    m["nodes"] = out


def half_poly(poly):
    return [[round(x / 2, 2), round(y / 2, 2)] for x, y in poly]


def group_of(n):
    return re.sub(r"_\d+$", "", n["id"])


def nodes_to_tiles(nodes):
    """World units to tiles, hand-placed nodes only. A group keeps its middle on the tile under it and its ring off the
    tiles beside it; each node takes the nearest tile no other node holds."""
    taken, out = set(), []
    groups = {}
    for n in nodes:
        groups.setdefault(group_of(n) if n["kind"] in ("woods", "quarry") else n["id"], []).append(n)
    for members in groups.values():
        pts = [(n["pos"][0] / 2, n["pos"][1] / 2) for n in members]
        centre = groves.snap(*pts[0])
        snapped = groves.to_free_tiles([centre] + pts[1:], centre, groves.MIN_RING if len(pts) >= 4 else 0)
        for n, p in zip(members, snapped):
            while p in taken:
                p = (p[0] + 1, p[1])
            taken.add(p)
            radius = groves.TREE_R if n["kind"] in ("woods", "quarry") else n["radius"] / 2
            out.append({**n, "pos": list(p), "radius": radius})
    return out


FIRST_LIGHT_GROVES = [(1.5, 7.5, 8), (1.5, -4.5, 8)]  # x, y, trees, from find_grove_room.py


def first():
    path = os.path.join(HERE, "maps", "first.json")
    with open(path) as f:
        m = halve_grid.shrink(json.load(f))  # the tables below are in old two metre tiles
    if m.get("lengthsIn") != "tiles":
        kept = [n for n in m["nodes"] if not FILLER.search(n["id"])]
        new = {"lengthsIn": "tiles", **m}
        new["width"], new["height"] = m["width"] // 2, m["height"] // 2
        new["startRevealRadius"] = m["startRevealRadius"] / 2
        new["hearthfire"] = {"pos": [m["hearthfire"]["pos"][0] / 2, m["hearthfire"]["pos"][1] / 2]}
        new["nodes"] = nodes_to_tiles(kept)
        for key in ("water", "mountains", "forest", "plateaus"):
            for row in new.get(key, []):
                row["polygon"] = half_poly(row["polygon"])
                if "ramps" in row:
                    row["ramps"] = [half_poly(r) for r in row["ramps"]]
        for key in ("rifts", "ruins"):
            new[key] = [{**r, "pos": list(terrain.on_tile(r["pos"][0] / 2, r["pos"][1] / 2))} for r in m[key]]
        m = new
    m["nodes"] = [n for n in m["nodes"] if not FILLER.search(n["id"]) and not n["id"].startswith(LIGHT_GROVES)]
    regroup(m)
    with open(os.path.join(HERE, "rings.json")) as f:
        ring_ruins = [(r["pos"][0] / 2, r["pos"][1] / 2) for r in json.load(f)["0"]["maps/first"]["ruins"]]  # rings.json is in one metre tiles
    add_light_groves(m, FIRST_LIGHT_GROVES)
    say = clusters.add(m, random.Random("first:tiles"), terrain, groves, extra_targets=ring_ruins)
    return "first", m, say


# ---- equilibrium, in tile numbers ----

# Makers take belts only at their back and give only at their front (8 Nov, DESIGN.md "Makers take in at the back and
# give out at the front"): every input reaches a maker through one fork behind it, and its product leaves the other way.
WEST = [("arrow_tower", -6, 2), ("lumber_camp", -13, 12),
        ("mine", -7, 12), ("mine", -4, 12), ("forge", -7, 8), ("combiner", -11, 4),
        ("lumber_camp", -16, 11), ("mine", -13, 6)]   # the last: stone into the combiner's free side (9 Nov)
EAST = [(k, -1 - i, j) for k, i, j in WEST]
# 17 Nov (Yassine): the flame, frost and light towers, the kiln and the pot maker are gone; the catapult takes stone.
MIDDLE = [("tesla_tower", 0, 3), ("catapult", 2, -6), ("mine", 0, 13), ("mine", -19, 7), ("storehouse", -15, 3)]
SOUTH_MINES = [2]  # turned to give north, on row -13: stone to the catapult
SOUTH_MINE_ROW = {}
TURNED = {}
FORGE_FORK, COMBINER_FORK, SAW_FORK = (-7, 10), (-11, 7), (-13, 11)

# node id, kind, tile. Ores keep the old map's ids and stand under their mines.
ORES = [("iron_w", "iron", -7, 12), ("copper", "copper", 0, 13), ("iron_e", "iron", 6, 12),
        ("coal_w", "coal", -4, -13), ("silver", "silver", 0, -13), ("coal_e", "coal", 5, -13),
        ("coal_forge_w", "coal", -4, 12), ("coal_forge_e", "coal", 3, 12)]
ROCKS = [("quarry_store", -19, 7), ("quarry_catapult", 2, -13), ("quarry_comb_w", -13, 6), ("quarry_comb_e", 12, 6)]
CAMPS = [("woods_w", -13, 12), ("woods_e", 12, 12), ("woods_w2", -16, 11), ("woods_e2", 15, 11)]  # two camps a combiner, 60 wood a minute
ENDLESS = 1000000
LANE_WALL_HP = 24000  # 20 stone walls: no wall is unbreakable, so monsters never hit one forever


def mirror(path):
    return [(-1 - i, j) for i, j in path]


def belts():
    """Every belt as its corner tiles, flow first."""
    west = [
        [(-7, 12), FORGE_FORK],                                    # iron ore to the forge's fork
        [(-4, 12), (-4, 10), FORGE_FORK],                          # coal to the forge's fork
        [FORGE_FORK, (-7, 8)],                                     # both into the forge's back (north)
        [(-13, 12), SAW_FORK],                                     # wood from the first camp to the wood fork
        [(-16, 11), SAW_FORK],                                     # wood from the second camp to the same fork
        [SAW_FORK, (-13, 7), COMBINER_FORK],                       # both down to the combiner's fork (a sawmill stood at (-13, 9) until plank merged into wood, 15 Nov)
        [(-7, 8), (-7, 6), (-9, 6), (-9, 7), COMBINER_FORK],       # iron out of the forge's front (south) to the same fork
        [COMBINER_FORK, (-11, 4)],                                 # both into the combiner's back
        [(-11, 4), (-11, 2), (-6, 2)],                             # arrows out of its front to the tower
        [(-13, 6), (-13, 4), (-11, 4)],                            # stone into the combiner's west side (9 Nov: none reached it)
    ]
    return west + [mirror(p) for p in west] + [
        [(-19, 7), (-19, 3), (-15, 3)],                            # stone to the storehouse
        [(0, 13), (0, 3)],                                         # copper to the lightning tower
        [(2, -13), (2, -6)],                                       # stone to the catapult
    ]


def centre(c):
    return [c[0] + 0.5, c[1] + 0.5]


def equilibrium():
    path = os.path.join(HERE, "maps", "equilibrium.json")
    with open(path) as f:
        old = json.load(f)
    hw_buildings = [{"kind": k, "pos": centre((i, j)), "rotation": TURNED.get(k, 0)} for k, i, j in WEST + EAST + MIDDLE]
    hw_buildings += [{"kind": "mine", "pos": centre((i, SOUTH_MINE_ROW.get(i, -13))), "rotation": 180} for i in SOUTH_MINES]
    lines = [[centre(c) for c in b] for b in belts()]
    nodes = [{"id": nid, "kind": kind, "pos": centre((i, j)), "radius": 1.25, "amount": ENDLESS, "purity": 1.0} for nid, kind, i, j in ORES]
    nodes += [{"id": nid, "kind": "quarry", "pos": centre((i, j)), "radius": groves.ROCK_R, "amount": ENDLESS, "purity": 1.0} for nid, i, j in ROCKS]
    for gid, i, j in CAMPS:
        if gid.startswith("woods_e"):
            continue
        # The cluster grows north, their belts leave south. No tree under the camp: it would only be cleared by the camp.
        west = groves.nodes(gid, i + 0.5, j + 0.5, groves.CAMP_TREES, ENDLESS, 1.0, turn=math.pi / 2)[1:]
        # The east grove is the exact mirror, so the east belts are as clear of trees as the west ones.
        east = [dict(n, id=n["id"].replace("woods_w", "woods_e", 1), pos=[-n["pos"][0], n["pos"][1]]) for n in west]
        nodes += west + east
    walls = []
    for x in (-22, 22):
        for sgn in (1, -1):
            walls.append({"from": [x, 2 * sgn], "to": [x, 5 * sgn], "kind": "stone", "hp": LANE_WALL_HP})
    m = {"lengthsIn": "tiles", "name": "Equilibrium", "width": 80, "height": 50, "origin": "centre", "maxRing": old["maxRing"],
         "hearthfire": {"pos": [0, 0]}, "startRevealRadius": 30, "startLevel": 3, "startPile": old["startPile"], "riftsAlwaysVisible": True,
         "nodes": nodes, "water": [], "rifts": [{"id": "rift_west", "pos": [-34.5, 0.5]}, {"id": "rift_east", "pos": [34.5, 0.5]}], "ruins": [],
         "prebuilt": {"buildings": hw_buildings + [{"kind": "belt_junction", "pos": centre(f), "rotation": 0} for f in [g for c in (FORGE_FORK, COMBINER_FORK, SAW_FORK) for g in (c, (-1 - c[0], c[1]))]], "splitters": [], "belts": lines, "walls": walls},
         "endless": old["endless"]}
    avoid = [(b["pos"][0], b["pos"][1], 1.5) for b in hw_buildings]
    for line in lines:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
            avoid += [(a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps, 1.5) for s in range(steps + 1)]
    add_light_groves(m, [(-14.5, -4.5, 9), (14.5, -4.5, 9)], ENDLESS)
    extra_buildings, extra_belts = sandbox_extras()
    for b in extra_buildings:
        avoid.append((b["pos"][0] / 2, b["pos"][1] / 2, 2.0))
    for line in extra_belts:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
            avoid += [((a[0] + (b[0] - a[0]) * k / steps) / 2, (a[1] + (b[1] - a[1]) * k / steps) / 2, 1.0) for k in range(steps + 1)]
    say = clusters.add(m, random.Random("equilibrium:tiles"), terrain, groves, avoid=avoid)
    m = halve_grid.grow(m)
    add_sandbox_extras(m, extra_buildings, extra_belts)
    return "equilibrium", m, say


# The sandbox's barracks corner (9 Nov, in one metre tiles, after the grow): he asked to see a barracks fed with wood, forge
# iron, stone and coal, an unloader and an overflow junction at work. The west forge's iron goes through an overflow
# junction whose front (east, rotation 270) feeds the barracks; only when the barracks is full does iron go on to the
# combiner. Coal, wood and stone come from the pile through unloaders on two storehouses. Barracks sides: iron west,
# coal north, wood east, stone south. New units walk to a rally spot just west of the fire.
SANDBOX_OVERFLOW = (-13.5, 12.5)       # the corner of the west forge's output line
SANDBOX_BARRACKS = (-6.5, 9.5)         # tiles x -8 to -5, y 8 to 11
SANDBOX_RALLY = [-4.5, 0.5]
SANDBOX_START_COAL = 200
SANDBOX_ENDLESS_FROM_MINUTE = 3        # the swarm waits three minutes, so the belts run before it comes (sim's "fromMinute")


def sandbox_extras():
    bx, by = SANDBOX_BARRACKS
    ox, oy = SANDBOX_OVERFLOW
    buildings = [
        {"kind": "storehouse", "pos": [-7.0, 17.0], "rotation": 0},     # north store: x -9 to -5, y 15 to 19
        {"kind": "storehouse", "pos": [-7.0, 3.0], "rotation": 0},      # south store: x -9 to -5, y 1 to 5
        {"kind": "unloader", "pos": [-7.0, 14.0], "rotation": 0, "item": "coal"},    # under the north store
        {"kind": "unloader", "pos": [-4.0, 16.0], "rotation": 0, "item": "wood"},    # east of the north store
        {"kind": "unloader", "pos": [-7.0, 6.0], "rotation": 0, "item": "stone"},    # over the south store
        {"kind": "belt_overflow", "pos": [ox, oy], "rotation": 270},
        {"kind": "barracks", "pos": [bx, by], "rotation": 0, "fill": 1.0, "rally": SANDBOX_RALLY},
    ]
    belts = [
        [[ox, oy], [-9.5, oy], [-9.5, by], [bx - 1.0, by]],            # forge iron, the overflow's front, into the west side
        [[-6.5, 13.5], [-6.5, by + 1.0]],                              # coal into the north side
        [[-3.5, 15.5], [-3.5, by], [bx + 1.0, by]],                    # wood into the east side
        [[-6.5, 6.5], [-6.5, by - 1.0]],                               # stone into the south side
    ]
    return buildings, belts


def add_sandbox_extras(m, buildings, belts):
    pre = m["prebuilt"]
    ox, oy = SANDBOX_OVERFLOW
    # Cut the west forge's output line at its corner, where the overflow junction now stands.
    for k, line in enumerate(pre["belts"]):
        if [ox, oy] in line[1:-1]:
            i = line.index([ox, oy])
            pre["belts"][k:k + 1] = [line[:i + 1], line[i:]]
            break
    else:
        raise SystemExit("equilibrium: the west forge's output line has no corner at the overflow spot")
    pre["buildings"] += buildings
    pre["belts"] += belts
    m["startPile"] = {**m["startPile"], "coal": SANDBOX_START_COAL}
    if "endless" in m:
        m["endless"] = {**m["endless"], "fromMinute": SANDBOX_ENDLESS_FROM_MINUTE}
    sides = {"storehouse": 4, "unloader": 2, "belt_overflow": 1, "barracks": 3}
    taken = set()
    for line in belts:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
            taken |= {(a[0] + (b[0] - a[0]) * k / steps, a[1] + (b[1] - a[1]) * k / steps) for k in range(steps + 1)}
    for b in buildings:
        side = sides[b["kind"]]
        h = (side - 1) / 2
        taken |= {(b["pos"][0] - h + i, b["pos"][1] - h + j) for i in range(side) for j in range(side)}
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or not (terrain.tree_cells(n) & taken)]


# ---- mountain-hold: a base in the mountains (Yassine, 5 Nov) ----

# Inner edge of each ridge, south to north, as (x, y).
# The valley runs on north past y 20 since 8 Nov night (DESIGN.md "Raw and refined, the outside base"): the rift moved
# 12 tiles further away, leaving open ground between the base and the rift for a second base.
HOLD_NORTH = 32.5   # the map's north and south edges, in old tiles from the middle (the map is 65 high)
RIDGE_WEST = [(-15, -20), (-15, -9), (-12, -7), (-12, -5), (-14, -2), (-15, 2), (-13.5, 6), (-14.5, 10), (-13, 14), (-14, 18), (-13.5, 20),
              (-13, 24), (-14.5, 28), (-13.5, HOLD_NORTH)]
RIDGE_EAST = [(15, -20), (15, -9), (12, -7), (12, -5), (14.5, -2), (14, 2), (15, 6), (13.5, 10), (14.5, 14), (13, 18), (14, 20),
              (13.5, 24), (14.5, 28), (13, HOLD_NORTH)]
# Inner foot of the south ridge, west to east: about y -18, so the core at y -10 stands 8 tiles from it. The map grew 2
# tiles each way (36 to 40) for this, so nothing else had to move.
RIDGE_SOUTH = [(-25, -18), (-12, -17.6), (-6, -18), (-1, -17.6), (3, -18), (8, -18), (13, -17.6), (25, -18)]
# The front (Yassine, 6 Nov): a lake on the west and forest then rock on the east close the valley, so the only way in is
# the entrance, x -3 to 3 on the line y -3. Both sides reach past that line so no monster can step round a wall end.
HOLD_LAKE = [(-16, -4), (-9, -4.5), (-3, -4), (-3, -1), (-5, 1), (-9, 2.5), (-13, 2), (-16, 2.5)]
# The river (8 Nov evening): two metre tiles wide, from the north edge past the rift down to the lake, so swimmers come out of the rift
# like everyone and take the water. Walkers and the hero cross only at the ford (or, later, a belt over the water); the
# ford is on the way from the gate to the iron north of the wall. Ford tiles are metre tile centres, in old tiles here.
HOLD_RIVER = [(-3, HOLD_NORTH + 0.5), (-3, 16), (-3.5, 12), (-4.5, 6), (-5.5, 0.5), (-4.5, -0.5), (-3.5, 6), (-2.5, 12), (-2, 16), (-2, HOLD_NORTH + 0.5)]
HOLD_FORD = [(-3.25, 13.25), (-2.75, 13.25)]
HOLD_RIFT = (-0.5, 29.5)
HOLD_GROWTH = 1.5   # every wave from night 3 is half again as big (8 Nov night, now that the catapult is in)
STONE_LASTS = 1.5   # stone and ore hold half again as much (8 Nov night)
HOLD_FOREST = [(3, -4), (8.5, -4), (8.5, 1.5), (6, 2.5), (3.5, 0.5), (3, -1)]
HOLD_SPUR = [(8, -4), (13, -4.5), (16, -4.5), (16, 2.5), (12, 3), (8, 1.5)]
HOLD_WALL_Y = -3
HOLD_GATE_X = -1  # the gate's west end: the road runs down the tiles at x -0.5, from the rift to the fire
HOLD_TOWERS = [[-2.5, -4.5], [1.5, -4.5]]
HOLD_CAMP_GROVE = (8.5, -7.5)  # a camp on its middle tree, its belt to the towers is the player's first job
# night, batches, runners a batch, seconds apart. Four times the batch sizes swept on 6 Nov (Yassine, build 7, held at x5 on
# the Admin slider). What the sweep said at a quarter of these: 1 holds on the towers' own arrows, 2 needs the belt, 3 needs
# three fed towers. Nothing here is swept at this size.
# 11 Nov (early game audit): night 2 up to 160 runners (was 120), so the bow alone no longer carries it. Nights 3 and 4
# are written out in HOLD_EARLY below; their rows here are not used.
HOLD_NIGHTS = [(1, 2, 40, 20), (2, 4, 40, 20), (3, 4, 40, 15), (4, 4, 80, 15), (5, 5, 80, 15), (6, 6, 80, 15)]
# The second wave (8 Nov evening, from night 5 since 11 Nov): the new enemies come with the runners.
# (enemy, count) a night, one group each, after the runners.
# 26 Nov (FTT-294, his "add fewer of them but way more tanky"): the shield giant has three times its life, so a third as many (4 and 6 were).
HOLD_EXTRAS = {5: [("bone_archer", 8), ("mire_eel", 8), ("carrion_kite", 6), ("drowned", 6), ("shield_husk", 1)],
               6: [("bone_archer", 10), ("mire_eel", 10), ("carrion_kite", 8), ("drowned", 8), ("shield_husk", 2)]}
# Twelve nights, four seasons of three (8 Nov night, the whole game on one map): past night 6 every row is about a quarter
# bigger each night, the golem (ring 3) comes from night 7, and five bosses come out of the one rift. Every enemy is also
# 6 percent stronger each night (nightlyStrength, the sim scales hp and damage by it to the power of night minus 1).
HOLD_LAST_NIGHT = 12
HOLD_SMOOTH_FROM = 4   # nights up to this one as written, the rest on an even curve to the last night (12 Nov)
HOLD_LATE_GROWTH = 1.25
HOLD_STRENGTH = 1.06
HOLD_GOLEMS = (7, 6)  # first night, golems that night
HOLD_BOSSES = {4: "bone_hound", 5: "rift_ox", 7: "rift_mother", 8: "necromancer", 9: "bone_dragon", 12: "skull_colossus"}   # necromancer 10 Nov
HOLD_LIGHT_GROVES =[(-9.5, -10.5, 9), (9.5, -10.5, 8)]  # either side of the fire, clear of the first belt to the towers
HOLD_RING_NODES = [("copper_east", "copper", 4.5, -7.5), ("coal_south", "coal", -1.5, -15.5)]
# Outside the base toward the rift: the iron across the river by the ford, and a rich stone group on the open ground where a
# second base can stand, with a grove beside it.
HOLD_IRON = (-8, 14)
# Ring 3 opens here too (8 Nov night, the whole game on one map): silver for the lightning tower, the furthest node, past the
# iron on the far side of the river, near the rift.
HOLD_SILVER = (-9, 22)
HOLD_RICH_STONE = (6, 16)
HOLD_FAR_GROVE = (9, 22, 8)
HOLD_TREE_SHARE = 0.12  # thin mountain woods, not the third of the lowland maps


def ridge(rid, edge, outer):
    """A full height ridge: its inner edge, closed along the map's side."""
    return {"id": rid, "passable": False, "polygon": [[x, y] for x, y in edge] + [[outer, HOLD_NORTH], [outer, -HOLD_NORTH]]}


def grown(night, count):
    return int(math.ceil(count * HOLD_GROWTH)) if night >= 3 else count


# 11 Nov (sim's newcomer bot fell on night 3 every time): one new threat a night, the counts as written, not grown.
# Night 3 brings the bone archers in (240 runners, 4 archers, no boss); night 4 the bone hound, the first boss, with 320
# runners and 6 archers; the eels and kites wait for night 5. Night, groups, runners, seconds apart, extras.
HOLD_EARLY = {3: (4, 240, 15, [("bone_archer", 4)]), 4: (4, 320, 15, [("bone_archer", 6)])}


def hold_nights():
    """Nights 1 to 6 as swept, then each row a quarter bigger a night up to HOLD_LAST_NIGHT, golems and bosses on top."""
    out = []
    last_n, last_b, last_size, last_gap = HOLD_NIGHTS[-1]
    for n in range(1, HOLD_LAST_NIGHT + 1):
        if n in HOLD_EARLY:
            b, total, gap, extras = HOLD_EARLY[n]
            rows = [{"enemy": "runner", "count": total, "groups": b, "secondsApart": gap}]
            rows += [{"enemy": e, "count": c, "groups": 1} for e, c in extras]
        elif n <= last_n:
            _, b, size, gap = HOLD_NIGHTS[n - 1]
            rows = [{"enemy": "runner", "count": grown(n, size * b), "groups": b, "secondsApart": gap}]
            rows += [{"enemy": e, "count": grown(n, c), "groups": 1} for e, c in HOLD_EXTRAS.get(n, [])]
        else:
            k = HOLD_LATE_GROWTH ** (n - last_n)
            rows = [{"enemy": "runner", "count": int(math.ceil(grown(last_n, last_size * last_b) * k)), "groups": last_b, "secondsApart": last_gap}]
            rows += [{"enemy": e, "count": int(math.ceil(grown(last_n, c) * k)), "groups": 1} for e, c in HOLD_EXTRAS[last_n]]
        if n >= HOLD_GOLEMS[0]:
            rows.append({"enemy": "golem", "count": int(math.ceil(HOLD_GOLEMS[1] * HOLD_LATE_GROWTH ** (n - HOLD_GOLEMS[0]))), "groups": 1})
        night = {"night": n, "perRift": rows}
        if n in HOLD_BOSSES:
            night.update({"boss": HOLD_BOSSES[n], "bossRift": 0})
        out.append(night)
    # 12 Nov (Yassine): no later doubling. Nights 1 to 4 stay as above (night 2's 160 runners is his 11 Nov call), and
    # nights 5 to 11 are scaled onto an even curve from night 4 to night 12 (count times strength, about 1.4 a night),
    # each row by the same factor so who comes is unchanged.
    return smooth_waves.smooth(out, HOLD_STRENGTH, rifts=1, start=HOLD_SMOOTH_FROM)


def mountain_hold():
    fire = [0, -10]
    nodes = []
    for gid, x, y, size in (("woods_west", -10, -14, 9), ("woods_east", 10, -14, 8), ("woods_north", 8, 7, 9), ("woods_hold", *HOLD_CAMP_GROVE, 9),
                            ("woods_far", *HOLD_FAR_GROVE)):
        nodes += groves.nodes(gid, x, y, size, groves.TREE_WOOD, 1.0, turn=groves.away(x, y, fire))
    # The quarry south of the core (8 Nov evening): 300 stone a rock and bigger rocks, 1.5 m across in one metre tiles, so a
    # mine on it lasts; 0.75 here, before the grid is halved.
    nodes += [dict(n, radius=0.75) for n in groves.rock_nodes("quarry_south", 5, -15, int(300 * STONE_LASTS), 1.0)]
    nodes += [dict(n, radius=0.75) for n in groves.rock_nodes("quarry_rich", *HOLD_RICH_STONE, int(300 * STONE_LASTS), QUARRY_PURITY)]
    nodes.append({"id": "coal_near", "kind": "coal", "pos": [-7.5, -8.5], "radius": 1.25, "amount": int(400 * STONE_LASTS), "purity": 1.0})
    nodes.append({"id": "iron_north", "kind": "iron", "pos": list(HOLD_IRON), "radius": 1.25, "amount": int(500 * STONE_LASTS), "purity": 1.0})
    # Rings 1 and 2 open here (8 Nov evening): copper for the lightning tower, a second coal for the forge, all inside the
    # wall so the player reaches them by day (lapis went with the frost tower, 17 Nov).
    for nid, kind, x, y in HOLD_RING_NODES:
        nodes.append({"id": nid, "kind": kind, "pos": [x, y], "radius": 1.25, "amount": int(500 * STONE_LASTS), "purity": 1.0})
    south = {"id": "ridge_south", "passable": False, "polygon": [[x, y] for x, y in RIDGE_SOUTH] + [[25, -HOLD_NORTH], [-25, -HOLD_NORTH]]}
    m = {"lengthsIn": "tiles", "name": "Mountain hold", "width": 50, "height": int(HOLD_NORTH * 2), "origin": "centre", "maxRing": 3,
         "hearthfire": {"pos": fire}, "startRevealRadius": 13, "fireClearTiles": 7, "startPile": {"wood": 80, "stone": 40},
         "riftsAlwaysVisible": True, "nodes": nodes,
         "water": [{"id": "lake_west", "freezes": False, "polygon": [list(p) for p in HOLD_LAKE]},
                   {"id": "river_north", "kind": "river", "freezes": False, "polygon": [list(p) for p in HOLD_RIVER],
                    "fords": [list(p) for p in HOLD_FORD]}],
         "mountains": [ridge("ridge_west", RIDGE_WEST, -25), ridge("ridge_east", RIDGE_EAST, 25), south,
                       {"id": "spur_east", "passable": False, "polygon": [list(p) for p in HOLD_SPUR]}],
         "forest": [{"id": "forest_east", "polygon": [list(p) for p in HOLD_FOREST]}],
         "rifts": [{"id": "rift_north", "pos": list(HOLD_RIFT), "widthTiles": HOLD_PORTAL_W}], "ruins": [],
         "waves": {"nightlyStrength": HOLD_STRENGTH, "day": {"enemy": "runner", "count": 1, "everySeconds": 60, "fromNight": 1},
                   "nights": hold_nights()}}
    add_light_groves(m, HOLD_LIGHT_GROVES)
    say = clusters.add(m, random.Random("mountain-hold"), terrain, groves, share=HOLD_TREE_SHARE)
    m["nodes"] = [n for n in m["nodes"] if "_loose_" not in n["id"] or n["kind"] != "quarry"]  # one stone node, as asked
    # The silver goes in after the random woods, so the woods stay as they were (placed before, they reroll and wall off
    # the iron); the trees on and around its spot make way.
    silver = {"id": "silver_far", "kind": "silver", "pos": list(HOLD_SILVER), "radius": 1.25, "amount": int(500 * STONE_LASTS), "purity": 1.0}
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or math.dist(n["pos"], silver["pos"]) >= silver["radius"] + n["radius"] + 1.0]
    m["nodes"].append(silver)
    # The gate comes first: a wall line over the road without one refuses to load (needs_gate).
    gate = {"from": [HOLD_GATE_X, HOLD_WALL_Y], "to": [HOLD_GATE_X + 1, HOLD_WALL_Y], "kind": "gate"}
    line = {"from": [-3, HOLD_WALL_Y], "to": [3, HOLD_WALL_Y], "kind": "palisade"}
    m["prebuilt"] = {"buildings": [{"kind": "arrow_tower", "pos": t, "rotation": 0, "fill": 1.0} for t in HOLD_TOWERS]
                     + [{"kind": "lumber_camp", "pos": list(HOLD_CAMP_GROVE), "rotation": 90}],
                     "splitters": [], "belts": [], "walls": [gate, line]}
    return "mountain-hold", m, say


# ---- barracks: a small test map for the units (8 Nov night) ----
# Everything built and fed from the start: a lumber camp and three mines (iron, stone, coal) each send a belt into the
# barracks south of the fire, which cooks archers (wood and iron), knights (iron and stone) and fire mages (coal) in turn.
# One rift north sends light waves so the units have work. Nodes are endless, so the test never runs dry. Drawn in old
# tiles, then grown; the prebuilt block below is in one metre tiles (tile centres).
# Fix (9 Nov, sim's probe): a mine on iron gives iron ore and the barracks wants iron, so the ore now goes through a forge
# with its own coal mine, and every mined node is rich (purity 2, twice as fast). The barracks also starts stocked
# ("fill"), since three units cook one after the other, 20 s each, and all three are wanted out by 70 s.
BARRACKS_NODES = [("iron_test", "iron", -4, -7, 1.25), ("coal_test", "coal", 5, -7, 1.25), ("quarry_test", "quarry", 0, -9, groves.ROCK_R),
                  ("coal_forge", "coal", -7, -6, 1.25),
                  ("quarry_spare", "quarry", 2, -10, groves.ROCK_R)]  # the start ring wants 2 rocks; the hero can pick at this one
BARRACKS_GROVE = (-6.5, -1.5, 9)
BARRACKS_RIFT = (0, 10)
BARRACKS_RALLY = [0.5, 6.5]   # in front of the fire, toward the rift
BARRACKS_WAVE = (10, 1.2, 12)  # runners on night 1, growth a night, last night


def barracks():
    fire = [0, 0]
    gx, gy, gn = BARRACKS_GROVE
    nodes = groves.nodes("woods_camp", gx, gy, gn, groves.TREE_WOOD, 1.0, turn=groves.away(gx, gy, fire))
    nodes += [{"id": nid, "kind": kind, "pos": [x, y], "radius": r, "amount": ENDLESS, "purity": QUARRY_PURITY if kind == "quarry" else 2.0}
              for nid, kind, x, y, r in BARRACKS_NODES]
    first, growth, last = BARRACKS_WAVE
    m = {"lengthsIn": "tiles", "name": "Barracks test", "width": 25, "height": 25, "origin": "centre", "maxRing": 3,
         "hearthfire": {"pos": fire}, "startRevealRadius": 12, "fireClearTiles": 10, "startLevel": 3,
         "startPile": {"wood": 120, "block": 40}, "riftsAlwaysVisible": True, "nodes": nodes, "water": [], "mountains": [],
         "forest": [], "rifts": [{"id": "rift_north", "pos": list(BARRACKS_RIFT)}], "ruins": [],
         "waves": {"day": {"enemy": "runner", "count": 1, "everySeconds": 60, "fromNight": 1},
                   "nights": [{"night": n, "perRift": [{"enemy": "runner", "count": int(math.ceil(first * growth ** (n - 1)))}]}
                              for n in range(1, last + 1)]}}
    say = clusters.add(m, random.Random("barracks"), terrain, groves, share=HOLD_TREE_SHARE)
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "quarry" or n["id"] in ("quarry_test", "quarry_spare")]
    m = halve_grid.grow(m)
    camp = [m["nodes"][0]["pos"][0], m["nodes"][0]["pos"][1]]  # the grove's first tree, the camp spot
    mines = {nid: next(n["pos"] for n in m["nodes"] if n["id"] == nid) for nid, *_ in BARRACKS_NODES if nid != "quarry_spare"}
    bx, by = 0.5, -8.5   # barracks, 3 by 3: tiles x -0.5 to 1.5, y -9.5 to -7.5
    cx, cy = camp
    ix, iy = mines["iron_test"]
    kx, ky = mines["coal_test"]
    qx, qy = mines["quarry_test"]
    fx, fy = mines["coal_forge"]
    belts = [
        [[cx + 0.5, cy - 0.5], [-9.5, cy - 0.5], [-9.5, -6.5], [-0.5, -6.5], [-0.5, -7.5]],   # wood, into the north side
        [[ix + 0.5, iy + 0.5], [ix + 0.5, -11.5]],                                             # iron ore, into the forge's south side
        [[fx + 0.5, fy + 0.5], [-8.5, fy + 0.5]],                                              # the forge's coal, into its west side
        [[-7.5, -9.5], [-7.5, -8.5], [-0.5, -8.5]],                                            # iron out of the forge's north side, into the barracks' west side
        [[kx - 0.5, ky + 0.5], [kx - 0.5, -8.5], [1.5, -8.5]],                                 # coal, into the east side
        [[qx + 0.5, qy + 0.5], [qx + 0.5, -9.5]],                                              # stone, into the south side
    ]
    buildings = [{"kind": "barracks", "pos": [bx, by], "rotation": 0, "fill": 1.0, "rally": BARRACKS_RALLY},
                 {"kind": "lumber_camp", "pos": camp, "rotation": 0}]
    buildings += [{"kind": "mine", "pos": p, "rotation": 0} for p in mines.values()]
    buildings.append({"kind": "forge", "pos": [-7.5, -10.5], "rotation": 180})   # turned: in south, east, west; out north
    # No tree on a belt or under a building (the camp's own tile excepted, a camp clears the tree under it).
    taken = set()
    for line in belts:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
            taken |= {(a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps) for s in range(steps + 1)}
    for b in buildings[:1] + buildings[2:]:
        side = 3 if b["kind"] in ("barracks", "forge") else 2
        h = (side - 1) / 2
        taken |= {(b["pos"][0] - h + i, b["pos"][1] - h + j) for i in range(side) for j in range(side)}
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or n is m["nodes"][0] or not (terrain.tree_cells(n) & taken)]
    m["prebuilt"] = {"buildings": buildings, "splitters": [], "belts": belts, "walls": []}
    return "barracks", m, say


# ---- testbed: a flat map for building belt tests by hand (9 Nov) ----
# No rift, no nights ("dayOnly", sim), every raw node in a row 15 m south of the fire, all rich and endless, a river 20 m
# north with a ford for water belts, a lake in the north east corner, 200 of everything to start. Nothing prebuilt.
# Drawn in old two metre tiles, then grown.
TESTBED_ROW_Y = -7.5
TESTBED_ORES = [("iron_test", "iron", -5), ("coal_test", "coal", -1), ("copper_test", "copper", 3),
                ("silver_test", "silver", 11)]
TESTBED_RIVER = [(-20.5, 10), (20.5, 10), (20.5, 11), (-20.5, 11)]
TESTBED_FORD = [(0.25, 10.25), (0.25, 10.75)]   # metre tile centres, in old tiles
TESTBED_LAKE = [(10, 13), (20.5, 13), (20.5, 20.5), (12, 20.5), (10, 17)]


def testbed():
    fire = [0, 0]
    nodes = groves.nodes("woods_test", -16, TESTBED_ROW_Y, 9, ENDLESS, 2.0, turn=-math.pi / 2)
    nodes += groves.rock_nodes("quarry_test", -10, TESTBED_ROW_Y, ENDLESS, QUARRY_PURITY)
    nodes += [{"id": nid, "kind": kind, "pos": [x, TESTBED_ROW_Y], "radius": 1.25, "amount": ENDLESS, "purity": 2.0} for nid, kind, x in TESTBED_ORES]
    with open(os.path.join(HERE, "items.json")) as f:
        pile = {item: 200 for item, row in json.load(f).items() if not row.get("retired")}   # retired items (plank, 15 Nov) stay out
    m = {"lengthsIn": "tiles", "name": "Test bed", "width": 40, "height": 40, "origin": "centre", "maxRing": 3, "dayOnly": True,
         "hearthfire": {"pos": fire}, "startRevealRadius": 20, "fireClearTiles": 6, "startLevel": 3, "startPile": pile,
         "riftsAlwaysVisible": True, "nodes": nodes,
         "water": [{"id": "river_north", "kind": "river", "freezes": False, "polygon": [list(p) for p in TESTBED_RIVER],
                    "fords": [list(p) for p in TESTBED_FORD]},
                   {"id": "lake_corner", "freezes": False, "polygon": [list(p) for p in TESTBED_LAKE]}],
         "mountains": [], "forest": [], "rifts": [], "ruins": []}
    # The filler woods keep off a band round the node row and the way to the ford, so belts have room.
    avoid = [(x, TESTBED_ROW_Y + dy, 2.5) for x in range(-19, 20) for dy in (-3, 0, 3)] + [(0.25, y, 2.0) for y in range(-4, 10)]
    say = clusters.add(m, random.Random("testbed"), terrain, groves, share=0.05, avoid=avoid)
    m["nodes"] = [n for n in m["nodes"] if "_loose_" not in n["id"] or n["kind"] != "quarry"]
    return "testbed", m, say


# ---- valley: croquis B, twin valleys and a central ridge (10 Nov, DESIGN.md "The glowing side, the valley pick") ----
# Two valley floors fall from the top corners, a rift at the head of each; the enemy road runs down the floor to a ramp at
# the bottom, the only way up onto the high ground, where a gate in a wall closes it. All the high ground (the outer banks,
# the ridge between the valleys, the base at the bottom) is one plateau traced round both valleys, so it is one height
# with cliffs along the floors. Lakes sit on the outer side of each floor so the road hugs the ridge and its towers.
# Valuable nodes (silver, iron, coal) sit high on the ridge near the rifts, wood and stone near the base. Twice the
# resources of Mountain hold. Drawn in old two metre tiles, then grown.
# 11 Nov (Yassine, after playing: "too big, halve it"): 50 by 65 old tiles (100 by 130 m, Mountain hold's size), the same
# layout at half the size. Kept at full size: the 8 m dry lane beside each lake, a 10 m mouth at the foot of each floor with
# its 6 m ramp, the amount in each node. Fewer nodes, about Mountain hold's count times 1.5.
# 19 Nov late (no strip of raised building ground under 3 tiles, check.py check_thin_ground): the outer bank ran to a point on the
# map's edge, its last 14 m one or two tiles wide. The outer cliff now stops 3 m short of the edge and the bank ends square.
VALLEY_W = [(-25, 32.5), (-15, 32.5), (-7.5, 7.5), (-7.5, -15), (-8.5, -20), (-13.5, -20), (-20, -17.5), (-22.5, 7.5), (-23.5, 17.5), (-25, 17.5)]   # the west floor
# The canyon (11 Nov, DESIGN.md "The valley as a canyon"): no ruler lines. Each cliff edge of the floor and each lake shore
# gets gentle bays and noses, old tiles out (+) or in (-) from the straight line, per edge in order; None stays straight
# (the map's edge, the mouth and its ramp). The ridge cliff by the lane and the lake's lane side only move away from the
# lane, and the outer cliff and the lake's outer side only away from each other, so the 8 m lane never narrows.
VALLEY_W_BENDS = [None, (-1.0, 1.5), (0.0, 1.5), None, None, (0.0, 1.0), (0.0, 1.5), (-1.0, 0.0), None, None]
VALLEY_LAKE_BENDS = [(-0.75, 0.75), (-1.0, 0.0), (-0.75, 0.75), None, (-0.75, 0.0), (-0.75, 0.0)]
VALLEY_RAMP_W = [(-12.5, -20), (-9.5, -20)]   # 6 m of slope in the 10 m mouth at the foot of the west floor
# The lake fills the floor from its outer cliff to 4 old tiles (8 m) short of the ridge cliff, so the summer road runs
# down that dry lane under the ridge towers (arrow tower range 18 m); in winter the road crosses the ice further out.
VALLEY_LAKE_W = [(-22, 6.5), (-11.5, 6), (-11.5, -13.5), (-19, -15), (-19.8, -15), (-20.6, -10)]
VALLEY_TOWERS = [[-16.5, -22.5], [16.5, -22.5]]   # one fed arrow tower beside each gate, the ramp top in reach
VALLEY_GATE_Y = -22                               # the U of palisade round each ramp top, its gate in the bottom
VALLEY_U = (14.5, 7.5)                            # the U's outer and inner side, from the middle
VALLEY_GATE_X = 11                                # the west gate runs from -11 to -10, the east one from 10 to 11
VALLEY_RIFT_W = (-20, 30)
VALLEY_FIRE = [0, -24]
VALLEY_BLIGHT = 15.0   # metres of dead soil round each rift (detail.py), 25 on the big maps
# 11 Nov (Yassine): the first map has no fog, the fire sees the whole map from minute one, the horde on the dead soil too.
# 63 old tiles is 126 m, past the furthest corner (about 124 m from the fire).
VALLEY_SIGHT = 63
VALLEY_LASTS = 2.0   # twice Mountain hold's stone and ore in each node
VALLEY_ORES = [("silver_top", "silver", 0, 28.5), ("iron_w", "iron", -5.5, 23.5), ("iron_e", "iron", 5.5, 23.5),
               ("coal_w", "coal", -3.5, 18), ("coal_e", "coal", 3.5, 18), ("copper_mid", "copper", -2.5, 11)]
VALLEY_ROCKS = [("quarry_base_w", -8.5, -30.5), ("quarry_base_e", 8.5, -30.5), ("quarry_ridge", 0, -11)]
VALLEY_GROVES = [("woods_low_w", -19, -28, 9), ("woods_low_e", 19, -28, 9), ("woods_ridge_w", -4, -14.5, 6), ("woods_ridge_e", 4, -14.5, 6)]
# Two groves 11 m from the fire, one each side, the first lumber camp's obvious spot (11 Nov), and two more further out.
VALLEY_LIGHT_GROVES = [(-4.5, -25.5, 8), (4.5, -25.5, 8), (-14, -28, 8), (14, -28, 8)]
# 11 Nov (early game audit): one poor iron and one poor coal on the ridge about 35 m up from the fire, so iron arrows are in
# reach by night 4; the rich ones stay out by the rifts. Placed after the random woods so those stay as they were.
VALLEY_POOR = [("iron_poor", "iron", -3, -6.5), ("coal_poor", "coal", 3, -6.5)]
VALLEY_POOR_AMOUNT = 200
VALLEY_ROAM = 10   # metres the roamers wander from their rift (radiusTiles is read in the grown one metre tiles)
VALLEY_ROAMERS = [("mire_eel", 2, 0), ("carrion_kite", 2, 1), ("carrion_kite", 2, 0), ("mire_eel", 2, 1)]   # enemy, count, rift


def mirror_x(pts):
    return [(-x, y) for x, y in reversed(pts)]


def wavy(poly, bends, rng, step=3.0):
    """The polygon with gentle bays and noses along the edges that have a bend (lo, hi): extra points every step old tiles,
    pushed out from the polygon (+) or in (-) along a slow wave between lo and hi, back to the line at both corners."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        out.append(tuple(a))
        if bends[i] is None:
            continue
        lo, hi = bends[i]
        dx, dy = b[0] - a[0], b[1] - a[1]
        length = math.hypot(dx, dy)
        nx, ny = dy / length, -dx / length
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        if terrain.inside([list(p) for p in poly], mx + nx * 0.1, my + ny * 0.1):
            nx, ny = -nx, -ny   # (nx, ny) points out of the polygon
        k = max(2, int(round(length / step)))
        phase, waves = rng.uniform(0, 2 * math.pi), rng.uniform(0.8, 1.8)
        for j in range(1, k):
            t = j / k
            wave = 0.5 + 0.5 * math.sin(phase + 2 * math.pi * waves * t)
            off = (lo + (hi - lo) * wave) * math.sin(math.pi * t) ** 0.5
            out.append((round((a[0] + dx * t + nx * off) * 4) / 4, round((a[1] + dy * t + ny * off) * 4) / 4))
    return out


def valley_outlines():
    """The west floor, the plateau traced round both floors, and the west lake, all with their bays (seeded)."""
    rng = random.Random("valley-edges")
    floor = wavy(VALLEY_W, VALLEY_W_BENDS, rng)
    west = list(reversed(floor[1:]))   # the plateau's edge along the west floor, from its outer bank round to the ridge top
    high = [(-25, -32.5)] + west + mirror_x(west) + [(25, -32.5)]
    lake = wavy(VALLEY_LAKE_W, VALLEY_LAKE_BENDS, rng)
    return floor, high, lake


def valley():
    fire = VALLEY_FIRE
    floor_w, high, lake_w = valley_outlines()
    nodes = []
    for gid, x, y, n in VALLEY_GROVES:
        nodes += groves.nodes(gid, x, y, n, groves.TREE_WOOD, 1.0, turn=groves.away(x, y, fire))
    for gid, x, y in VALLEY_ROCKS:
        nodes += [dict(n, radius=0.75) for n in groves.rock_nodes(gid, x, y, int(300 * STONE_LASTS * VALLEY_LASTS), 1.0)]
    for nid, kind, x, y in VALLEY_ORES:
        nodes.append({"id": nid, "kind": kind, "pos": [x, y], "radius": 1.25, "amount": int(500 * STONE_LASTS * VALLEY_LASTS), "purity": 1.0})
    ramp_e = [(-x, y) for x, y in reversed(VALLEY_RAMP_W)]
    gate_y, rim = VALLEY_GATE_Y, VALLEY_RAMP_W[0][1]
    walls = []
    for sign in (-1, 1):   # a U of palisade round each ramp top, its gate at the bottom of the U
        x0, x1 = sorted((sign * VALLEY_U[0], sign * VALLEY_U[1]))
        gx = -VALLEY_GATE_X if sign < 0 else VALLEY_GATE_X - 1
        walls += [{"from": [gx, gate_y], "to": [gx + 1, gate_y], "kind": "gate"},
                  {"from": [x0, rim], "to": [x0, gate_y], "kind": "palisade"},
                  {"from": [x0, gate_y], "to": [x1, gate_y], "kind": "palisade"},
                  {"from": [x1, gate_y], "to": [x1, rim], "kind": "palisade"}]
        # 12 Nov (Yassine's game, found by sim): the plateau's middle tongue meets the U's inner corner at the rim, so a
        # walker stepped round the wall's end onto it. A short palisade along the rim, from the ramp's inner end to the
        # U's inner side, closes that corner and leaves the tongue inside the base.
        inner = x1 if sign < 0 else x0
        ramp_end = sign * min(abs(x) for x, _ in VALLEY_RAMP_W)
        walls.append({"from": [min(inner, ramp_end), rim], "to": [max(inner, ramp_end), rim], "kind": "palisade"})
    hn = hold_nights()
    m = {"lengthsIn": "tiles", "name": "The valley", "width": 50, "height": 65, "origin": "centre", "maxRing": 3,
         "hearthfire": {"pos": fire}, "startRevealRadius": VALLEY_SIGHT, "fireClearTiles": 5, "blightMetres": VALLEY_BLIGHT, "canyon": True, "startPile": {"wood": 80, "stone": 40},
         "riftsAlwaysVisible": True, "woodedPlateaus": True, "nodes": nodes,
         "water": [{"id": "lake_west", "freezes": True, "polygon": [list(p) for p in lake_w]},
                   {"id": "lake_east", "freezes": True, "polygon": [list(p) for p in mirror_x(lake_w)]}],
         "mountains": [], "forest": [],
         "plateaus": [{"id": "high_ground", "polygon": [list(p) for p in high],
                       "ramps": [[list(p) for p in VALLEY_RAMP_W], [list(p) for p in ramp_e]]}],
         "beltOnly": [{"id": "valley_west", "polygon": [list(p) for p in floor_w]},
                      {"id": "valley_east", "polygon": [list(p) for p in mirror_x(floor_w)]}],
         "rifts": [{"id": "rift_west", "pos": list(VALLEY_RIFT_W), "widthTiles": VALLEY_PORTAL_W},
                   {"id": "rift_east", "pos": [-VALLEY_RIFT_W[0], VALLEY_RIFT_W[1]], "widthTiles": VALLEY_PORTAL_W}],
         "ruins": [],
         "waves": {"nightlyStrength": HOLD_STRENGTH, "oneRiftPerNight": True,
                   "roamers": [{"enemy": e, "count": c, "rift": r, "radiusTiles": VALLEY_ROAM} for e, c, r in VALLEY_ROAMERS],
                   "nights": hn}}
    add_light_groves(m, VALLEY_LIGHT_GROVES)
    # Keep the woods off the prebuilt towers and the wall lines (sim refused a tower standing in a tree, "blocked").
    avoid = [(t[0], t[1], 2.0) for t in VALLEY_TOWERS]
    # and off every rock and ore, the poor ones placed later included, so no tree has to make way afterwards
    avoid += [(n["pos"][0], n["pos"][1], n["radius"] + 0.75) for n in m["nodes"] if n["kind"] != "woods"]
    avoid += [(x, y, 1.75) for _, _, x, y in VALLEY_POOR]
    for w in walls:
        (ax, ay), (bx, by) = w["from"], w["to"]
        steps = max(1, int(max(abs(ax - bx), abs(ay - by)) * 2))
        avoid += [(ax + (bx - ax) * k / steps, ay + (by - ay) * k / steps, 1.5) for k in range(steps + 1)]
    say = clusters.add(m, random.Random("valley"), terrain, groves, share=0.14, avoid=avoid)
    m["nodes"] = [n for n in m["nodes"] if "_loose_" not in n["id"] or n["kind"] != "quarry"]
    for nid, kind, x, y in VALLEY_POOR:
        node = {"id": nid, "kind": kind, "pos": [x, y], "radius": 1.0, "amount": VALLEY_POOR_AMOUNT, "purity": 0.5}
        m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or math.dist(n["pos"], node["pos"]) >= node["radius"] + n["radius"]]
        m["nodes"].append(node)
    # On the halved map a grove's edge can reach a rock or ore: the tree makes way.
    rocks = [n for n in m["nodes"] if n["kind"] != "woods"]
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or all(math.dist(n["pos"], r["pos"]) >= n["radius"] + r["radius"] + 0.5 for r in rocks)]
    m["prebuilt"] = {"buildings": [{"kind": "arrow_tower", "pos": t, "rotation": 0, "fill": 1.0} for t in VALLEY_TOWERS],
                     "splitters": [], "belts": [], "walls": walls}
    return "valley", m, say


# ---- abbey: the jam map (15 Nov, DESIGN.md "15 Nov, the jam map", drawing docs/map/jam-sketches/4-free-choice.png) ----
# A small map: the fire in the middle of an open clearing, wood touching it on the east, a stone quarry further north east
# (a longer belt), iron and coal further still. Rift A on the west at the end of a short straight road; rift B in the south
# east, its road zig-zagging down and west and then running straight north into the clearing (the ox's charge). Each
# road has one narrow neck (8 m) next to the clearing for a wall and towers. Everything else is cliff. Drawn in old two
# metre tiles, then grown; the prebuilt base is placed after the grow, in one metre tiles.
# 16 Nov (sim's WallSiegeTests): rift B's road was 57 m, a runner reached the fire in 13 s with no wall on it. Now a zig-zag
# about 100 m long (two drops and two runs west, then the 35 m straight), with a prebuilt wall and gate across its neck too.
# 16 Nov evening (Yassine, playing): rift A further west with a real road before the gate, a low plateau to build on inside
# rift B's hook, more and richer stone. 54 wide now (108 m).
ABBEY_HALF = 27                 # old tiles
ABBEY_HALF_H = 25               # and 50 tall (100 m), room under the clearing for rift B's road
ABBEY_FIRE = (0, 1)
# The open ground as one outline, counter clockwise from the west map edge under rift A. The cliffs are the rest of the map.
ABBEY_OPEN = [(-27, 0), (-21, 0), (-20, 2.5), (-10, 2.5),                     # rift A's pocket, then its road and neck (y 2.5 to 6.5), 20 m
              (-9, -2), (-13, -3), (-13, -8), (-7, -8.5), (-6, -5.5), (-1, -6.5),   # the clearing's south west and its stone bay

              (-1, -24), (12, -24),                                           # rift B's road: the straight's west side, the last run's bottom
              (12, -16), (19, -16),                                           # the second drop's east side, the first run's bottom
              (19, -24), (26.5, -24), (26.5, -12),                            # 19 Nov night: rift B's pocket in the bottom right corner and its corridor north (x 19 to 26.5, y -24 to -12)
              (8, -12),                                                       # the first run west (y -16 to -12), from the corridor
              (8, -20), (3, -20),                                             # the second drop (x 8 to 12), the last run west (y -24 to -20)
              (3, -6.5),                                                      # the straight stretch north (x -1 to 3), 35 m
              (4.5, -6.3), (4.5, -10.5), (3.5, -10.5), (3.5, -19.5), (7.5, -19.5), (7.5, -10.5), (6.5, -10.5), (6.5, -6),   # the plateau inside the hook, then its path up
              (7, -5.5), (10.5, -2), (13.5, -0.5), (14.5, 4), (11, 6.5), (9.5, 7.5),   # the clearing's south east and its east stone bay
              (13, 9), (19, 11.5), (19.5, 17), (15, 19.5), (10, 18.5), (6, 14), (3.5, 10.5),   # the north east lobe (stone, iron, coal)
              (-2, 10.5), (-7, 8.5), (-10, 6.5), (-20, 6.5), (-21, 9), (-27, 9)]
# The plateau (16 Nov evening): rock rims (2 m) part it from the road on every side, so towers on it cover the straight and the
# second drop; one ramp at the top of its path joins it to the clearing, a dead end the road never needs.
# 16 Nov late (Yassine: "we can get up the hill by going from the side"): only the pad is high ground; the path to it is floor
# between rock rims, and the one ramp is where the path meets the pad, so nothing steps on or off anywhere else.
# 19 Nov (Yassine: "the plateau should be wider ... that's not enough" towers): about double, 8 m by 18 m (was 6 by 12), with room for
# a tower either side of a belt up its middle. The road is not moved (his saved walls stay valid): the rims are 1 m (were 2) and the
# pad starts 5 m further north, so the path up is 8 m (was 10).
ABBEY_PLATEAU = [(3.5, -10.5), (3.5, -19.5), (7.5, -19.5), (7.5, -10.5)]
ABBEY_PLATEAU_RAMP = [(4.5, -10.5), (6.5, -10.5)]   # on the pad's north edge, the path's end
# The slope world draws (metres, after the grow): from the path's floor at the foot up to the pad's height at the top.
# 17 Nov (Yassine: "the plateau can be less high and also the slope can start way before to be less steep"): 10 m long
# instead of 5, its foot 4 m inside the path from the clearing, and the pad 3 m high instead of 6 (the plateau's "height").
ABBEY_PLATEAU_SLOPE = {"foot": [11, -13], "top": [11, -21], "width": 4}
ABBEY_PLATEAU_HEIGHT = 3
ABBEY_PATH_CLEAR = (3.5, 6.6, -19.5, -4)        # old tiles x0, x1, y0, y1: the path, the pad and a 2 tile approach, no trees or rocks (19 Nov: the pad's east edge keeps its small grove)
ABBEY_RIFT_A = (-24, 4.5)
ABBEY_RIFT_B = (23.5, -22)   # 19 Nov night (Yassine): the bottom right corner, away from his base (was 18.5, -5.5 beside the clearing)
ABBEY_PORTAL_W = 12             # one metre tiles: both pockets are about 18 m across
ABBEY_WOOD_EAST = (6, 2.5, 9)    # touching the clearing's east side, 16 m from the fire
ABBEY_WOOD_WEST = (-5, 6, 6)
# 16 Nov: the wood chapter runs three days and wood stays useful all game, so more groves in and round the clearing.
ABBEY_WOOD_MORE = [("woods_north", (1, 6.5, 7)), ("woods_south", (-5, -2, 8)), ("woods_south_east", (5, -3, 7)),
                   ("woods_pad", (7, -13.5, 3)),
                   ("woods_east_field", (14, 6, 3)), ("woods_east_field_south", (17, 0, 3))]   # 22 Nov (grey-floor): two groves on the field opened where the bare rock floor was, east of the quarry (found with grove_try.py: no tile without a tree in sight). 19 Nov: three trees on the wider plateau's east edge, so the road beside it has wood in sight   # woods_south holds the prebuilt lumber camp (18 Nov)
ABBEY_QUARRIES = [("quarry_ne", (10.5, 14.5), 1.0), ("quarry_west", (-10, -5.5), 1.0), ("quarry_east", (11.5, 2), 1.0)]   # id, old tiles, purity (1.0 since FTT-516)
ABBEY_ORES = [("iron_ne", "iron", 15, 16.5), ("coal_ne", "coal", 17.5, 13),
              ("copper_ne", "copper", 14.5, 10.5),   # 17 Nov: the lightning tower opens at level 3 with iron, so its copper sits by the iron
              ("silver_ne", "silver", 12, 8)]   # 26 Nov (FTT-213, his pick: silver stun arrows): one silver deposit by the copper, reachable mid game
ABBEY_LASTS = 600               # stone and ore in each node: plenty for a 20 minute game
ABBEY_SIGHT = 32                # old tiles: the whole map from the start
ABBEY_NECK_A_X = -11            # grown metres x = -22: rift A's neck, wall and gate across it
ABBEY_NECK_B_Y = -8             # grown metres y = -16: the top of the straight stretch
# Nights, counted as the design counts them: night 0 opens the game. Rift B (index 1) opens on night 2.
ABBEY_GROUPS = {"runner": [2, 3, 4, 4, 5], "_": [2, 2, 2, 2, 2]}   # groups a kind comes in, per night; "_" for any other kind
ABBEY_APART = {"runner": [10, 15, 15, 15, 12], "_": [20, 20, 20, 20, 20]}
# 16 Nov (Yassine): the opening night lasts about a minute, and ends sooner when the hero clears it (routed to sim).
ABBEY_OPENING = {"endsWhenClear": True}   # 17 Nov (design, Yassine: a night ends when cleared, the 5 minute cap): no 60 s cap


# 16 Nov (design: one source): once the wave page saves maps/abbey-waves-design.json, it is the only place the abbey's waves
# live and abbey-nights.txt goes. Its shape (shift-sound): {"waves": [{"night", "fire" (a note only), "rift_a": [rows],
# "rift_b": [rows]}]}, each row {"enemy", "count"} for that rift's whole night, a boss row with "hpScale". Groups and
# spacing are filled here from ABBEY_GROUPS and ABBEY_APART when the page leaves them out.
ABBEY_DESIGN_FILE = os.path.join(HERE, "maps", "abbey-waves-design.json")


def read_design(path, rift_ids):
    with open(path) as f:
        d = json.load(f)
    with open(os.path.join(HERE, "enemies.json")) as f:
        enemies = json.load(f)
    nights = []
    for w in sorted(d["waves"], key=lambda w: w["night"]):
        n = w["night"]
        by_rift, bosses = {r: [] for r in rift_ids}, []
        for r in rift_ids:
            for row in w.get(r, []):
                e, c = row["enemy"], int(row.get("count", 0))
                if c <= 0:
                    continue
                if enemies.get(e, {}).get("boss"):
                    bosses += [{"enemy": e, "rift": r, "hpScale": row.get("hpScale", 1.0)}] * c
                    continue
                g = row.get("groups", ABBEY_GROUPS.get(e, ABBEY_GROUPS["_"])[min(n, 4)])
                apart = row.get("secondsApart", ABBEY_APART.get(e, ABBEY_APART["_"])[min(n, 4)])
                out = {"enemy": e, "count": c, "groups": max(1, min(g, c)), "secondsApart": apart, "delaySeconds": 0}   # 25 Nov: the rules' own default, written
                # 19 Nov (sim rules 52, a wave is a composed attack): a row may come later and may keep under a dome.
                # 23 Nov: and when it sets off (sim rules 96, "leaves" with or after the kind it follows, "breakOffTiles"); these
                # were dropped here before, so no escort row of the design file reached the game
                for k in ("delaySeconds", "follows", "leaves", "breakOffTiles"):
                    if k in row:
                        out[k] = row[k]
                by_rift[r].append(out)
        night = {"night": n, "byRift": by_rift}
        # 17 Nov (Yassine: "waves of monsters don't stop coming from the rift, during the day and the night"): the day before
        # this night has its own small rows; the sim spreads each row's groups evenly over the day, in the day form.
        # 19 Nov (sim rules 82): a day row may start later (delaySeconds) or trickle its count every everySeconds to the day's end.
        # 25 Nov: a day row writes the rules' defaults too (spacing 0, start 0), except a trickle row (everySeconds), whose start 0 means "after the first interval"
        day = {r: [dict({"enemy": row["enemy"], "count": int(row["count"]), "groups": max(1, min(int(row.get("groups", 2)), int(row["count"])))},
                        **{**({} if "everySeconds" in row else {"secondsApart": 0, "delaySeconds": 0}), **{k: row[k] for k in ("delaySeconds", "everySeconds") if k in row}})
                   for row in w.get("day", {}).get(r, []) if int(row.get("count", 0)) > 0] for r in rift_ids}
        if any(day.values()):
            night["day"] = {"byRift": day}
        if n == 0:
            night.update(ABBEY_OPENING)
        if bosses:
            night["bosses"] = bosses
        if w.get("strength"):
            night["strength"] = w["strength"]   # 29 Nov (his year 2 hard mode): this night's own strength, life and hits (sim rules: NightWaves.Strength)
        nights.append(night)
    return nights


# 16 Nov (Yassine: "up to the first winter. After winter, it grows by itself"): after the last hand made night, each night
# repeats the last one per rift with counts times countGrowth and enemy strength times strengthGrowth, compounding, and
# every bossEveryNights nights the next boss of bossPool on its rift, its hp times bossHpGrowth each time it comes back.
# The numbers live only in the page's file, content/maps/abbey-waves-design.json: "growth" (countGrowth, strengthGrowth, bossEveryNights,
# bossHpGrowth, bossPool) and "moons" (full, blood, fullEvery, bloodEvery; the sim's own key, the full moon nights his monsters come
# enraged). 19 Nov (one source rule): no copy here, a missing block is an error.


ABBEY_TURRET = [-3, -15]   # FTT-513: metres, the start arrow tower (2 by 2), his spot from his save 29 Nov (was -4, -17)


def abbey_moons():
    with open(ABBEY_DESIGN_FILE) as f:
        return json.load(f)["moons"]


def abbey_growth():
    with open(ABBEY_DESIGN_FILE) as f:
        return json.load(f)["growth"]


def abbey_cliffs():
    """The cliff outline: the map's edge clockwise from the top of rift A's pocket, then the open ground's outline back."""
    w, h = ABBEY_HALF, ABBEY_HALF_H
    top, bottom = ABBEY_OPEN[-1], ABBEY_OPEN[0]   # the open ground's edge on the west map edge
    return [top, (-w, h), (w, h), (w, -h), (-w, -h), bottom] + ABBEY_OPEN[1:-1]


# 27 Nov (FTT-313, his words: "have the fishing ponds added to the map, just 1 is ok"): one pond north east of the fire (20 walking tiles), in the open field off both
# roads, 15 to 30 walking tiles from the fire, room round it for 4 fishing machines (2 by 2) and their belts. Old tiles like the rest of this
# table: radius 0.75 is a pond 3 m across (the art's pond.glb is 3 m), 3 tiles of the finished map.
ABBEY_PONDS = []   # 29 Nov (his words: "Remove the ponds also"): no pond on the abbey


def abbey(design_file=None, stem="abbey", title="The abbey"):
    """The abbey; abbey_hard() is the same ground with the hard nights (his call 30 Nov), kept off the menu."""
    fire = list(ABBEY_FIRE)
    nodes = []
    for gid, (x, y, n) in [("woods_east", ABBEY_WOOD_EAST), ("woods_west", ABBEY_WOOD_WEST)] + ABBEY_WOOD_MORE:
        nodes += groves.nodes(gid, x, y, n, groves.TREE_WOOD, 1.0, turn=groves.away(x, y, fire))
    for qid, (qx, qy), purity in ABBEY_QUARRIES:
        nodes += [dict(n, radius=0.75) for n in groves.rock_nodes(qid, qx, qy, ABBEY_LASTS * 2, purity)]
    for nid, kind, x, y in ABBEY_ORES:
        nodes.append({"id": nid, "kind": kind, "pos": [x, y], "radius": 1.25, "amount": ABBEY_LASTS, "purity": 1.0})
    nodes += [{"id": nid, "kind": "pond", "pos": [x, y], "radius": 0.75, "amount": ABBEY_LASTS, "purity": 1.0} for nid, x, y in ABBEY_PONDS]
    # 16 Nov: the wave page's save file is the only source of the abbey's nights (design: one source); the page's server
    # reruns this maker after each Save. abbey-nights.txt is gone.
    nights = read_design(design_file or ABBEY_DESIGN_FILE, ["rift_a", "rift_b"])
    m = {"lengthsIn": "tiles", "name": title, "width": ABBEY_HALF * 2, "height": ABBEY_HALF_H * 2, "origin": "centre", "maxRing": 2,
         "hearthfire": {"pos": fire}, "startRevealRadius": ABBEY_SIGHT, "fireClearTiles": 5, "blightMetres": 10.0,
         # 16 Nov (Yassine, resource chapters): level 1, wood only; stone opens at level 2 (day 3), iron and coal at level 3 (day 6).
         # 19 Nov (Yassine: "maybe have more wood so they can build the 2 first lumber jacks directly + belts"): 2 camps 90, their belts
         # about 30 tiles at 0.25, a junction or two.
         "startLevel": 1, "startPile": {"wood": 110},
         # 19 Nov (Yassine: "make abbey normal game that starts during the day, day 1"; the tutorial is separate from the game):
         # no night 0, no opening steps, day 1 with the normal clock. 16 Nov: no end and no win; the score is the nights survived
         # ("noWin"), so no "lastNight".
         "opensAtNight": False, "noWin": True,
         "riftsAlwaysVisible": True, "nodes": nodes, "water": [], "forest": [],
         "mountains": [{"id": "cliffs", "passable": False, "polygon": [list(p) for p in abbey_cliffs()]}],
         "plateaus": [{"id": "hook_plateau", "polygon": [list(p) for p in ABBEY_PLATEAU], "ramps": [[list(p) for p in ABBEY_PLATEAU_RAMP]]}],
         # 18 Nov (Yassine: "focus on the south rift, up to the first winter"): the south is open from night 0; the west sleeps
         # until the first winter is over (nights 7 to 9), its rows parked in the wave page's file to design later.
         # 18 Nov (design, Yassine): "side" is where a rift's road reaches the defences (the gate its monsters come through),
         # the word every screen shows; the south rift sits further east than south, but its road comes up from the south.
         "rifts": [{"id": "rift_a", "pos": list(ABBEY_RIFT_A), "side": "west", "widthTiles": ABBEY_PORTAL_W, "opensNight": 10},
                   {"id": "rift_b", "pos": list(ABBEY_RIFT_B), "side": "south", "widthTiles": ABBEY_PORTAL_W, "opensNight": 0}],
         "ruins": [],
         # 16 Nov: moon nights (limits.json enemyForms has what a moon does). full lists hand made nights; past the last
         # listed one a full moon every fullEvery nights and a blood moon every bloodEvery (a blood moon wins a tie).
         # 19 Nov (Yassine): the blood moon comes once, on the last night of winter (night 9 with 3 nights a season), the year's finale.
         "moons": abbey_moons(),
         "waves": {"nightlyStrength": 1.0, "nights": nights, "afterLastNight": abbey_growth()}}
    # Filler woods only off the roads, the necks and the middle of the clearing, so the factory has room.
    avoid = [(x, y, 2.0) for x in range(-27, -9) for y in (3, 4.5, 6)]                       # rift A's pocket and neck
    avoid += [(x, y, 2.0) for x in (0, 1, 2) for y in range(-24, -5)]                        # the straight stretch
    avoid += [(x, y, 2.0) for x in (4.5, 5.5, 6.5) for y in range(-19, -5)]                  # the plateau and its path: room for towers
    avoid += [(x, y, 2.0) for x in range(-1, 12) for y in (-23, -22, -21)]                   # the last run west
    avoid += [(x, y, 2.0) for x in (9, 10, 11) for y in range(-24, -12)]                     # the second drop
    avoid += [(x, y, 2.0) for x in range(8, 26) for y in (-15, -14, -13)]                    # the first run west
    avoid += [(x, y, 2.0) for x in (21, 22, 23, 24) for y in range(-24, -12)]                # rift B's corridor and pocket
    avoid += [(fire[0], fire[1], 7.0)]
    avoid += [(n["pos"][0], n["pos"][1], n["radius"] + 2.0) for n in m["nodes"] if n["kind"] != "woods"]   # room for a mine and its belt
    say = clusters.add(m, random.Random("abbey"), terrain, groves, share=0.12, avoid=avoid)
    m["nodes"] = [n for n in m["nodes"] if "_loose_" not in n["id"] or n["kind"] != "quarry"]
    x0, x1, y0, y1 = ABBEY_PATH_CLEAR
    m["nodes"] = [n for n in m["nodes"] if not (x0 - 1 <= n["pos"][0] <= x1 + 1 and y0 <= n["pos"][1] <= y1 + 2)]
    m = halve_grid.grow(m)
    m["plateaus"][0]["slope"] = ABBEY_PLATEAU_SLOPE
    m["plateaus"][0]["height"] = ABBEY_PLATEAU_HEIGHT   # metres, world draws the pad at it (17 Nov)
    m["clearGround"] = [[[x0 * 2, y0 * 2], [x1 * 2, y0 * 2], [x1 * 2, y1 * 2], [x0 * 2, y1 * 2]]]   # metres: no tree needed in sight here
    # The prebuilt base, in one metre tiles (18 Nov, Yassine: only the south rift plays until the first winter is over, so
    # the starting set faces the south road): a palisade with a gate across the top of the straight, an arrow tower just
    # above it, and a lumber camp in the south grove belting wood into the tower. The west neck keeps its palisade and gate
    # (every road crosses a wall, audit wall_holes), ready for night 10 when the west wakes; no tower or mage there now.
    # The south gate is x 1 to 4 in metres, where the ox comes up.
    nx = ABBEY_NECK_A_X * 2
    y0, y1 = 2.5 * 2, 6.5 * 2
    walls = [{"from": [nx, 8], "to": [nx, 11], "kind": "gate"},
             {"from": [nx, y0], "to": [nx, 8], "kind": "palisade"},
             {"from": [nx, 11], "to": [nx, y1], "kind": "palisade"}]
    ny = ABBEY_NECK_B_Y * 2
    walls += [{"from": [1, ny], "to": [4, ny], "kind": "gate"},
             {"from": [-2, ny], "to": [1, ny], "kind": "palisade"},
             {"from": [4, ny], "to": [6, ny], "kind": "palisade"}]
    camp = next(n["pos"] for n in m["nodes"] if n["id"] == "woods_south_1")
    # 20 Nov (his review of the west ramp: "The arrow tower is useless if not in altitude or near the wall. It has a wall in front of
    # it ... Install on the plateau near the wall"): the tower stands on the west ground beside the south wall's west end, 2 by 2:
    # tiles x -4.5 to -3.5, y -17.5 to -16.5, the road beyond the gate in its reach. The rules give no line of sight and no height
    # bonus (a tower hits what is in its reach, walls or not), so this is for its reach down the road and for how it reads.
    # 29 Nov (FTT-513, his ask: the start turret where he has it): he moved it to (-3, -15) in his game (save-2, MoveBuilding of the
    # arrow tower, tick 2780), so a new game starts it there; the tower's lane turns east at its row to reach its west tile.
    tower = ABBEY_TURRET
    cx, cy = camp
    # 19 Nov (Yassine: "the overflow junction to route the rest to the base ... prioritise one lane"): an overflow junction; its front
    # (rotation 0, south) is the tower's lane, served first; the rest goes north into the fire. 20 Nov: it stands at the west ramp's
    # foot, so the tower's lane runs straight up the ramp (belts may climb a ramp) onto the west ground and into the tower.
    ox, oy = -4.5, -0.5
    belts = [[[cx + 0.5, cy - 0.5], [-6.5, cy - 0.5], [-6.5, oy], [ox, oy]],
             list(dict.fromkeys(map(tuple, [[ox, oy], [ox, tower[1] + 0.5], [tower[0] - 0.5, tower[1] + 0.5]]))),
             [[ox, oy], [ox, 1.5], [-3.5, 1.5]]]   # into the fire's west door (its middle one, tile 2)
    buildings = [{"kind": "lumber_camp", "pos": list(camp), "rotation": 0},
                 {"kind": "belt_overflow", "pos": [ox, oy], "rotation": 0},
                 {"kind": "arrow_tower", "pos": tower, "rotation": 0, "fill": 1.0}]
    taken = set()
    for line in belts:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1]))) or 1
            taken |= {(a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps) for s in range(steps + 1)}
    taken |= {(tower[0] - 0.5 + i, tower[1] - 0.5 + j) for i in range(2) for j in range(2)}
    for w in walls:
        (ax, ay), (bx, by) = w["from"], w["to"]
        for x in range(int(min(ax, bx)) - 1, int(max(ax, bx)) + 1):
            for y in range(int(min(ay, by)) - 1, int(max(ay, by)) + 1):
                taken.add((x + 0.5, y + 0.5))
    m["nodes"] = [n for n in m["nodes"] if n["kind"] != "woods" or n["id"] == "woods_south_1" or not (terrain.tree_cells(n) & taken)]
    # 19 Nov (Yassine: "we will get rid of the mage"): no unit in the start set; the hero, the fed arrow tower and the camp.
    m["prebuilt"] = {"buildings": buildings, "splitters": [], "belts": belts, "walls": walls}
    abbey_terrain_from_design(m)
    return stem, m, say


# 30 Nov (his words: "right now you made it difficult. I want it to be level normal ... Keep that hard version but don't display it in
# the menu"): the abbey's nights as they were on 29 Nov, played from maps/abbey-hard.json; the menu offers the normal abbey.
ABBEY_HARD_DESIGN_FILE = os.path.join(HERE, "maps", "abbey-hard-waves-design.json")


def abbey_hard():
    return abbey(ABBEY_HARD_DESIGN_FILE, "abbey-hard", "The abbey (hard)")


# 30 Nov (FTT-520, his words: "a second Abbey map now called tutorial ... force the player to build each things one by one"): the abbey's
# ground with nothing built, played by tutorial.json's game "tutorial" (content/tutorial_abbey.py); its nights are never read.
def abbey_tutorial():
    stem, m, say = abbey(None, "abbey-tutorial", "Tutorial")
    m["prebuilt"] = {"buildings": [], "splitters": [], "belts": [], "walls": []}
    return stem, m, say


# The maps made on the abbey's ground: written final, their own bare rock and hand decor are the abbey's.
ABBEY_STEMS = ("abbey", "abbey-hard", "abbey-tutorial")


# 19 Nov afternoon (Yassine drew it in the map designer, content/maps/designs/abbey-copy.map.json: "on the left of the first wall
# we have south, it's all blocked. It shouldn't, so we can build on that side too. And there should be a small forest"; then "give
# an idea from the drawing, no need to be exactly that ... more places to place turrets"). The abbey's rock and raised ground come
# from his drawing (the designer's own builder, map_from_design.py), the straight edges of the raised ground he added roughened
# (seeded, so every build is the same) so they look natural; everything else stays the abbey's (start set, roads, groves,
# quarries, waves, decor). Trees and stone he painted where the abbey had none are added. His raised ground is fenced from the
# monsters' road by rock and ramps down only into the clearing, so it opens no way round the walls.
ABBEY_TERRAIN_DESIGN = os.path.join(HERE, "maps", "designs", "abbey-copy.map.json")


def point_in(pt, poly):
    """Even-odd test: is the point inside the polygon."""
    x, y = pt
    inside = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            inside = not inside
    return inside


# 19 Nov night (Yassine: "why the fuck the slope is so strong, take more space to leave the slope longer"): each ramp is 6 m wide
# and rises 3 m over 11 m. 19 Nov late (Yassine: "you drew the abbey in a weird way where the slope is inside the plateau which I
# don't like. It doesn't look natural but the worst is that you left space to build on the side of the plateau next to the slope
# that is too small to have tower + belt"): the slope is no longer a notch cut into the plateau. The rim stays whole and straight;
# the ramp's top stands on it and the slope runs OUT from the rim over low ground (the sim's own rule 84: a slope runs outward
# from its segment), the same 6 m by 11 m. Both run north:
# - the middle pad's from its north rim down its old path into the clearing, as he drew it (a ramp between two walls north of
#   the pad): rock on its road side, the east ground's straight face on the other;
# - the west ground's from the rim of its north west shoulder down the quarry pocket, the only side with 11 m free: north of its
#   top rim stand the start camp, its grove and the belt that feeds the start tower (his saved bases too), east is the monsters'
#   road, south and west are rock.
# (plateau, x0, x1, the rim's y, metres of slope north of the rim)
# 20 Nov (his words: "with a lower slope, it used to work fine the belts there, so go back to a lower slope"; his pick on the board:
# the west ramp moves straight north into the clearing, out in the open): the pad's ramp runs 15 m (3 m up: 20 percent, was 27);
# the west ground's ramp leaves its north rim at x -6 to -2 and runs 13 m north into the clearing (23 percent, was 27), as long as
# the clearing allows before the fire. It is 4 m wide so the start camp's belt keeps its column west of it (the camp's own grove
# closes the camp's other sides); the start tower moves west of the ramp too. Its old quarry pocket becomes raised ground, so the
# west ground's north rim is one straight line.
ABBEY_RAMPS = [("hook_plateau", 8, 14, -22, 15), ("west", -6, -2, -14, 13)]
# The ground squared round each ramp so nothing thin is left beside it, as (x0, x1, y0, y1, letter): "^" raised, "." low, "#" rock.
ABBEY_RIMS = [(6, 8, -22, -14, "#"),       # the rock wall between the monsters' road and the pad's ramp, from the pad's corner to past his wall's end
              (14, 16, -20, -14, "^"),     # the east ground's west face runs straight down the pad's ramp (was a 2 m low slot beside it)
              (-12, -6, -14, -12, "."),    # the ramp tiles he drew north of the west ground are low ground: its top rim is one line at y -14
              (-18, -12, -24, -14, "^"),   # the old west ramp's quarry pocket is raised ground: the north rim runs straight at y -14
              (-20, -18, -18, -16, "#")]   # the 2 m nook left between the mountain and that ramp's west side


def abbey_ramps_out(rows, W, H):
    """Each ramp on the rows: no ramp tile but these, the squared rims, the slope's run of low ground, and the rim row it tops."""
    for r in range(H):
        for c in range(W):
            if rows[r][c] == "/":
                rows[r][c] = "^"   # his drawn ramp tiles elsewhere are plain raised ground
    for x0, x1, y0, y1, k in ABBEY_RIMS:
        for x in range(x0, x1):
            for y in range(y0, y1):
                rows[int(H / 2 - y - 0.5)][int(x + W / 2)] = k
    for name, x0, x1, rim, run in ABBEY_RAMPS:
        for x in range(x0, x1):
            for y in range(rim, rim + run):
                was = rows[int(H / 2 - y - 0.5)][int(x + W / 2)]
                if was in "#^":
                    raise SystemExit(f"abbey: the {name} ramp's slope would run through {'rock' if was == '#' else 'raised ground'} at ({x + 0.5}, {y + 0.5}); it runs over low ground only")
            if rows[int(H / 2 - (rim - 1) - 0.5)][int(x + W / 2)] != "^":
                raise SystemExit(f"abbey: the {name} ramp's top at ({x + 0.5}, {rim - 0.5}) is not on raised ground")
            rows[int(H / 2 - (rim - 1) - 0.5)][int(x + W / 2)] = "/"   # the rim row the slope steps onto


def abbey_ramp_tiles(W, H):
    """The (row, column) of every tile a ramp needs: its slope and the rim row on top of it."""
    return {(int(H / 2 - y - 0.5), int(x + W / 2)) for _, x0, x1, rim, run in ABBEY_RAMPS for x in range(x0, x1) for y in range(rim - 1, rim + run)}


def abbey_no_thin(rows, W, H):
    """No raised ground narrower than a tower and its belt (terrain.too_thin, the rule check.py holds every map to): such a piece
    is taken away, to low ground when it touches some, else to rock. Again until none is left; says how many tiles went."""
    gone = 0
    while True:
        raised = {(c, r) for r in range(H) for c in range(W) if rows[r][c] in "^/"}
        thin = terrain.pieces(terrain.too_thin(raised))
        if not thin:
            return gone
        for group in thin:
            beside = {rows[r + dr][c + dc] for c, r in group for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1)) if 0 <= r + dr < H and 0 <= c + dc < W}
            k = "." if beside - {"#", "^", "/"} else "#"
            for c, r in group:
                rows[r][c] = k
            gone += len(group)


def abbey_open_bare(m, rows, W, H, may_open=True):
    """22 Nov, card grey-floor, then 26 Nov, card no-grey-floor (his words: never use that grey tile, on any map, the abbey too, careful
    near the ramp on the east one): no rock the world draws as bare grey floor, under no peak (content/bare_rock.py copies its rule),
    is left. bare_rock.settle opens it as ground (raised when raised ground rings it) or grows the rock so a peak covers it, keeping
    every rift's walk to the fire as long as it was (to within bare_rock.WALK_SLACK). Nothing changes round a ramp (its tiles and two cells either side), where his rims
    come back below (ABBEY_RIMS), or round his played bases' walls; and no rock is added on raised ground, trees, stone or ore, where
    it would narrow a monster road, or round the fire, the rifts and the start set. What nothing can fix stays and is printed. may_open
    False (the second pass, after his rims and the blocks a rift's route needs to stay out of his walls came back as rock): rock only
    grows, so no way round his walls can open."""
    bm = load_module("bare_rock")
    rock = {(c, H - 1 - r) for r in range(H) for c in range(W) if rows[r][c] == "#"}   # (column, row counted from the bottom)
    built = os.path.join(HERE, "maps", "abbey.json")
    tracks = json.load(open(built)).get("tracks", []) if os.path.exists(built) else []
    near = lambda cells, d: {(c + a, j + b) for c, j in cells for a in range(-d, d + 1) for b in range(-d, d + 1)}
    frozen = near({(c, H - 1 - r) for r, c in abbey_ramp_tiles(W, H)}, 2)
    frozen |= {(int(x + W / 2), int(y + H / 2)) for x0, x1, y0, y1, _k in ABBEY_RIMS for x in range(x0, x1) for y in range(y0, y1)}
    no_fill = bm.fixed_cells(dict(m, plateaus=[]), W, H, tracks, rock) | {(c, H - 1 - r) for r in range(H) for c in range(W) if rows[r][c] not in ".#"}
    walk = bm.walks(m, rock, W, H)
    raised = {(c, H - 1 - r) for r in range(H) for c in range(W) if rows[r][c] in "^/"}
    bases = [json.load(open(f)) for f in sorted(glob.glob(os.path.join(HERE, "his-bases", "n*.json")))]
    leaking = bm.walls_leaks(m, rock | raised, W, H, bases)
    new, opened, filled, left = bm.settle(rock, W, H, lambda cand: bm.same_walks(bm.walks(m, cand, W, H), walk) and bm.walls_leaks(m, cand | raised, W, H, bases) <= leaking,
                                          no_fill, frozen, may_open)
    for group in bm.groups(rock - new):   # opened: raised when raised ground rings it, else flat
        ring = {rows[H - 1 - j + dr][c + dc] for c, j in group for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))
                if 0 <= H - 1 - j + dr < H and 0 <= c + dc < W and (c + dc, j) not in group}
        k = "^" if ring - {"#"} and ring - {"#"} <= {"^", "/"} else "."
        for c, j in group:
            rows[H - 1 - j][c] = k
    for c, j in new - rock:   # filled: only ever on flat ground
        rows[H - 1 - j][c] = "#"
    print(f"abbey: bare grey rock floor: {opened} cells opened as ground, {filled} filled so a peak covers them, {left} left", flush=True)


def abbey_apply_rows(m, mfd, d, pad):
    """The abbey's rock and raised ground from design rows: the designer's builder, then each plateau's ramp and its slope."""
    _, dm, _ = mfd.build(d)
    m["mountains"] = dm["mountains"]
    m["plateaus"] = dm["plateaus"]
    for name, x0, x1, rim, run in ABBEY_RAMPS:
        xm = (x0 + x1) / 2
        for p in m["plateaus"]:
            if point_in((xm, rim - 0.5), p["polygon"]):
                if name == "hook_plateau":
                    p["id"] = pad["id"]
                p["ramps"] = [[[float(x0), float(rim)], [float(x1), float(rim)]]]
                p["slope"] = {"foot": [xm, float(rim + run)], "top": [xm, float(rim)]}   # out from the rim, over the low ground
                break
        else:
            raise SystemExit(f"abbey: no raised ground under the {name} ramp's top at ({xm}, {rim - 0.5})")
    return dm


def abbey_terrain_from_design(m):
    mfd = load_module("map_from_design")
    d = json.load(open(ABBEY_TERRAIN_DESIGN))
    rows = [list(r) for r in d["rows"]]
    W, H = d["width"], d["height"]
    old_open = terrain.Terrain(m)
    old_mountains = m["mountains"]
    # flat ground the abbey already had stays flat (his drawing put ramps over the west quarry's mines and the east masons of his
    # played bases): only rock becomes raised ground
    for r in range(H):
        for c in range(W):
            x, y = -W / 2 + c + 0.5, H / 2 - r - 0.5
            if rows[r][c] in "^/" and (x, y) not in old_open.rock and (x, y) not in old_open.plateau_of:
                rows[r][c] = "."
    # 19 Nov late: what he drew ON TOP of his raised ground is raised ground (the builder can only make a tree or a stone on flat
    # ground, so each one was a pit in the plateau, and the grove he drew on the east ground a 4 m slot through its rim). A patch of
    # trees, stone or ore with raised ground or rock all round it becomes raised ground: its trees go (abbey_plateau_woods plants
    # the raised ground's groves), its stone or ore is put back on top below, as he drew it.
    high_nodes = []
    letters = {(c, r) for r in range(H) for c in range(W) if rows[r][c] in "T" + "".join(mfd.ORES)}
    for group in terrain.pieces(letters):
        if len({rows[r][c] for c, r in group}) > 1:
            continue   # two kinds touching: left as drawn
        beside = {rows[r + dr][c + dc] for c, r in group for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))
                  if 0 <= r + dr < H and 0 <= c + dc < W and (c + dc, r + dr) not in letters}
        if not beside <= {"^", "/", "#"} or not beside & {"^", "/"}:
            continue
        ch = rows[group[0][1]][group[0][0]]
        if ch in mfd.ORES:
            high_nodes.append({"id": f"painted_high_{mfd.ORES[ch]}_{len(high_nodes) + 1}", "kind": mfd.ORES[ch],
                               "pos": [round(sum(-W / 2 + c + 0.5 for c, r in group) / len(group)), round(sum(H / 2 - r - 0.5 for c, r in group) / len(group))],
                               "radius": round(max(1.0, math.sqrt(len(group) / math.pi)), 2), "amount": mfd.ORE_PER_TILE * len(group), "purity": 1.0})
        for c, r in group:
            rows[r][c] = "^"
    # 2 m blocks (19 Nov: world draws a 2 by 2 block of cells, aligned to even cells from the grid's corner, as mountain only when all
    # four are rock, so a rock cell in a mixed block looked like grass and still blocked; Yassine: "a border that is continuous, no
    # bumps, so easier to build"): each block takes one kind, rock only when all four are rock, else flat when any cell is flat,
    # else a ramp when any is a ramp, else raised. Borders run on the 2 m grid, with no one tile teeth.
    for r0 in range(0, H - 1, 2):
        for c0 in range(0, W - 1, 2):
            cells = [(r0 + i, c0 + j) for i in (0, 1) for j in (0, 1)]
            kinds = {rows[r][c] for r, c in cells}
            if kinds == {"#"}:
                continue
            flat = any(k not in "#^/" for k in kinds)   # flat ground, trees, stone, ore: anything that is not rock or raised
            k = "." if flat else ("/" if "/" in kinds else "^")
            for r, c in cells:
                if rows[r][c] in "#^/":
                    rows[r][c] = k
    # a tree drawn on raised ground: the game grows trees on flat ground only, so it is raised ground (the forest he drew on
    # flat ground stays)
    for _ in range(2):
        for r in range(1, H - 1):
            for c in range(1, W - 1):
                if rows[r][c] == "T" and sum(rows[r + dr][c + dc] in "^/" for dr, dc in ((1, 0), (-1, 0), (0, 1), (0, -1))) >= 2:
                    rows[r][c] = "^"
    # a piece of raised ground the roughening cut off with no ramp goes back to rock
    raised = {(c, r) for r in range(H) for c in range(W) if rows[r][c] in "^/"}
    while raised:
        start = raised.pop()
        group, todo = {start}, [start]
        while todo:
            c, r = todo.pop()
            for n in ((c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)):
                if n in raised:
                    raised.discard(n)
                    group.add(n)
                    todo.append(n)
        if not any(rows[r][c] == "/" for c, r in group):
            for c, r in group:
                rows[r][c] = "#"
    # ground wholly ringed by raised ground (a rim between the pad's path and his raised ground) is a hole: it becomes raised ground
    rock = {(c, r) for r in range(H) for c in range(W) if rows[r][c] not in "^/"}   # rock, flat or trees
    while rock:
        start = rock.pop()
        group, todo, ring = {start}, [start], set()
        while todo:
            c, r = todo.pop()
            for n in ((c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)):
                if not (0 <= n[0] < W and 0 <= n[1] < H):
                    ring.add("edge")
                elif n in rock:
                    rock.discard(n)
                    group.add(n)
                    todo.append(n)
                elif n not in group:
                    ring.add(rows[n[1]][n[0]])
        if ring and ring <= {"^", "/"}:
            for c, r in group:
                rows[r][c] = "^"
    # 19 Nov night (Yassine: "get rid of those ugly rocks"; world draws every rock group as one solid mass): a rock patch smaller than
    # 4 by 4 m that is no part of a mountain goes back to open ground (raised when raised ground rings it, else flat); a patch a road
    # needs to keep his walls closed comes back below, as a whole block of the mountain beside it
    rock = {(c, r) for r in range(H) for c in range(W) if rows[r][c] == "#"}
    while rock:
        start = rock.pop()
        group, todo, ring = {start}, [start], set()
        while todo:
            c, r = todo.pop()
            for n in ((c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)):
                if not (0 <= n[0] < W and 0 <= n[1] < H):
                    ring.add("edge")
                elif n in rock:
                    rock.discard(n)
                    group.add(n)
                    todo.append(n)
                elif n not in group:
                    ring.add(rows[n[1]][n[0]])
        if len(group) < 16 and "edge" not in ring:
            k = "^" if ring <= {"^", "/"} else "."
            for c, r in group:
                rows[r][c] = k
    pad = m["plateaus"][0]
    leak = load_module("wall_leak")
    bases = [json.load(open(f)) for f in sorted(glob.glob(os.path.join(HERE, "his-bases", "n*.json")))]
    if os.environ.get("ABBEY_ROWS"):   # the ground before the ramps, as text, for whoever places a ramp
        print("     " + "".join(str(abs(x) % 10) for x in range(-W // 2, W // 2)))
        for r in range(H):
            print(f"{H // 2 - r - 1:4d} " + "".join(rows[r]))
    abbey_ramps_out(rows, W, H)
    abbey_open_bare(m, rows, W, H)   # after the rims are rock again, so its leak check starts from the ground the walls were played on
    keep = abbey_ramp_tiles(W, H)
    for _ in range(20):
        abbey_no_thin(rows, W, H)
        abbey_open_bare(m, rows, W, H, may_open=False)   # what the rims and the refilled blocks left bare is covered by peaks
        dm = abbey_apply_rows(m, mfd, dict(d, rows=["".join(r) for r in rows]), pad)
        # no way round his walls (19 Nov): a block a rift's route to the fire crosses, past any of his played bases' walls, where
        # the abbey had rock, goes back to rock whole (drawn as mountain); the rest stay open
        refill = set()
        for base in bases:
            for rid, (reach, through) in leak.leaks(m, base, {"width": m["width"], "height": m["height"], "mountains": old_mountains, "nodes": []}).items():
                if reach:
                    refill |= {(int(H / 2 - y - 0.5) // 2 * 2, int(x + W / 2 - 0.5) // 2 * 2) for x, y in through}
        if not refill:
            break
        for r0, c0 in refill:
            cells = [(r0 + i, c0 + j) for i in (0, 1) for j in (0, 1)]
            if any(rc in keep for rc in cells):
                continue   # a ramp's own tiles are never filled back: the gap lies elsewhere on the route
            for r, c in cells:
                rows[r][c] = "#"
    else:
        raise SystemExit("abbey: a rift still finds a way round his walls after 20 refills")
    # a start set wall piece whose tiles are now rock (a refilled block at a road's edge) is left out; the wall ends one block in
    T = terrain.Terrain(m)
    walls = []
    for w in m.get("prebuilt", {}).get("walls", []):
        (ax, ay), (bx, by) = w["from"], w["to"]
        n = int(max(abs(bx - ax), abs(by - ay)))
        sx, sy = (bx - ax) / n, (by - ay) / n
        run = None
        for k in range(n + 1):
            free = k < n and not ({(ax + sx * (k + 0.5) - (0.5 if sx == 0 else 0), ay + sy * (k + 0.5) - (0.5 if sy == 0 else 0)),
                                   (ax + sx * (k + 0.5) + (0.5 if sx == 0 else 0), ay + sy * (k + 0.5) + (0.5 if sy == 0 else 0))} & T.rock)
            if free and run is None:
                run = k
            if not free and run is not None:
                walls.append(dict(w, **{"from": [ax + sx * run, ay + sy * run], "to": [ax + sx * k, ay + sy * k]}))
                run = None
    if "prebuilt" in m:
        m["prebuilt"]["walls"] = walls
    have = [n["pos"] for n in m["nodes"]]
    for n in dm["nodes"]:
        if n["kind"] != "woods" and all(math.dist(n["pos"], h) > 2.5 for h in have):
            m["nodes"].append(dict(n, id="painted_" + n["id"]))
    slope = terrain.slope_tiles(m)
    for n in high_nodes:   # the stone and ore he drew on top of his raised ground, where it is still raised ground
        c = terrain.on_tile(*n["pos"])
        if c in T.plateau_of and c not in T.rock and c not in slope and all(math.dist(n["pos"], q["pos"]) > 2.5 for q in m["nodes"]):
            m["nodes"].append(n)
    # his small forest west of the clearing, and a few trees on the new west ground so the wood stays in sight there
    m["nodes"] = [n for n in m["nodes"] if n["id"] != "woods_loose_5_1"]   # the filler tree where his forest stands
    for gid, spots in (("woods_painted", [(-24, -14), (-24, -12), (-24, -10)]),):
        for i, (x, y) in enumerate(spots, 1):
            m["nodes"].append({"id": f"{gid}_{i}", "kind": "woods", "pos": [x, y], "radius": 1.0, "amount": groves.TREE_WOOD, "purity": 1.0, "tree": "leafy"})
    abbey_plateau_woods(m)


def front_trees(m, b, side):
    """Trees within 2 tiles in front of a building, on the camera's side (the camera looks north, so in front is south)."""
    h = side / 2
    x, y = b["pos"]
    return [n for n in m["nodes"] if n["kind"] == "woods" and x - h - 1 <= n["pos"][0] <= x + h + 1 and y - h - 2 <= n["pos"][1] < y - h]


def clear_start_view(m):
    """19 Nov (Yassine: "you ask to click on the lumberjack but it is hidden by a tree. Move the tree up from him"): a tree in
    front of a start set building moves to the far side of it, 1 m behind its back edge (so its grove stays joined), where free."""
    sides = {k: v.get("tiles", 1) for k, v in json.load(open(os.path.join(HERE, "buildings.json"))).items() if isinstance(v, dict)}
    taken = {tuple(n["pos"]) for n in m["nodes"]}
    for b in m.get("prebuilt", {}).get("buildings", []):
        side = sides.get(b["kind"], 1)
        for k, n in enumerate(front_trees(m, b, side)):
            for dx in (0, -2, 2, -4, 4):
                spot = (n["pos"][0] + dx, b["pos"][1] + side / 2 + 1)
                if spot not in taken:
                    taken.discard(tuple(n["pos"]))
                    n["pos"] = [spot[0], spot[1]]
                    taken.add(spot)
                    break


# 19 Nov (Yassine: "I expected more woods on the right plateau and some on the middle one. And actually more on the left one too"):
# groves inland on each raised ground, its rim (2 tiles) left free for towers that overlook the road and the walls. Groves of 4 to 6
# trees 2 m apart, 7 m between groves; how many per plateau below.
ABBEY_PLATEAU_GROVES = {"hook_plateau": 2, "east": 5, "west": 3}


def abbey_plateau_woods(m):
    T = terrain.Terrain(m)
    have = [n["pos"] for n in m["nodes"]]
    # the first day's tower spots stay clear (tutorial.json first_day)
    spots = [p["pos"] for g in json.load(open(os.path.join(HERE, "tutorial.json")))["games"] if g.get("map") == "abbey"
             for p in g.get("places", {}).values() if "pos" in p]
    # and where his played bases stand their towers and buildings (content/his-bases)
    for f in glob.glob(os.path.join(HERE, "his-bases", "n*.json")):
        b = json.load(open(f))
        spots += [[q["x"], q["y"]] for q in b.get("towers", []) + b.get("others", []) if "x" in q]
    regions = {}
    for i, p in enumerate(m["plateaus"]):
        cells = {c for c, k in T.plateau_of.items() if k == i} - T.rock - T.ramp_tiles
        # a point (on a tile corner) whose 4 by 4 tiles round it are all this plateau's: 2 tiles of rim stay free
        for x in range(-60, 60):
            for y in range(-60, 60):
                if all((x + dx + 0.5, y + dy + 0.5) in cells for dx in range(-2, 2) for dy in range(-2, 2)):
                    name = "west" if x < 0 else ("hook_plateau" if x < 16 and y < -21 else "east")
                    regions.setdefault(name, set()).add((x, y))
    for name, n_groves in ABBEY_PLATEAU_GROVES.items():
        pts = regions.get(name, set())
        placed = 0
        for cx, cy in sorted(pts, key=lambda q: (-q[1], q[0])):
            if placed >= n_groves:
                break
            if any(math.dist((cx, cy), h) < 7 for h in have) or any(math.dist((cx, cy), sp) < 5 for sp in spots):
                continue
            grove = [q for q in ((cx, cy), (cx + 2, cy), (cx, cy - 2), (cx + 2, cy - 2), (cx - 2, cy), (cx, cy + 2)) if q in pts
                     and not any(math.dist(q, sp) < 4 for sp in spots)][:6]
            if len(grove) < 4:
                continue
            placed += 1
            for j, (x, y) in enumerate(grove, 1):
                m["nodes"].append({"id": f"woods_{name.replace('_plateau', '')}high{placed}_{j}", "kind": "woods", "pos": [x, y], "radius": 1.0,
                                   "amount": groves.TREE_WOOD, "purity": 1.0, "tree": "leafy"})
                have.append([x, y])


# 14 Nov (Yassine: "the portal should be even wider", organized huge groups walking out): a rank as wide as the floor at
# the rift, in one metre tiles (halve_grid does not scale it). Measured on the grown maps: valley 21 at the rift, mountain
# hold about 32. The sim clamps the rank to walkable floor, so hold's rift near the west edge shifts east, never into rock.
VALLEY_PORTAL_W = 21
HOLD_PORTAL_W = 30

RUNNER_SCALE = 2.25  # 14 Nov (Yassine): "throw x3 the runners we used to have"; 15 Nov a quarter fewer ("he barely has time to build by day"), so x3 times 0.75. Every night's runner rows only


def scale_runners(m):
    for night in m.get("waves", {}).get("nights", []):
        for key in ("perRift", "total"):
            for row in night.get(key, []):
                if row["enemy"] == "runner":
                    row["count"] = max(1, int(row["count"] * RUNNER_SCALE + 0.5))


# 19 Nov late: parts of a map this maker no longer makes the way they stand in the game, kept from the game's own file when the
# map is written again, with why. The valley's woods and props were last changed by later tools (tree kinds, the decor
# rocks taken off); a fresh build would deal its woods again and bring the decor rocks back. Its ground (outlines, ramps, walls,
# waves) is this maker's. check.py still holds the whole written map to every rule.
# 20 Nov: the tracks are the maker's again (each centred on its corridor); the first map has the same drift as the valley.
KEEP_FROM_GAME = {"valley": ("nodes", "props"), "first": ("nodes", "props")}


DESIGNS = os.path.join(HERE, "maps", "designs")


def designed(stem):
    """A map drawn in a design file (content/maps/designs/<stem>.map.json, the map sheet tool's or the map designer's) and not made by
    one of the makers below: built by map_from_design.build, its waves written final like the abbey's."""
    return stem not in MAKERS and os.path.exists(os.path.join(DESIGNS, stem + ".map.json"))


def design_map(stem):
    """(stem, map, say) for a designed map: the game's own builder turns the drawing into a map."""
    with open(os.path.join(DESIGNS, stem + ".map.json")) as f:
        design = json.load(f)
    _name, m, lengths = load_module("map_from_design").build(design)
    walk = ", ".join(f"{rid} {d:.0f} tiles" for rid, d in lengths.items())
    return stem, m, f"drawn in maps/designs/{stem}.map.json, rift roads: {walk}"


def fill_shut_pockets(m):
    """check.py wants a tree in sight from every open tile, shut-in pockets of ground too (opening bare rock can leave one, and so can a
    strip opened along the map's border). The map sheet tool fills the ground that can be walked to with groves of its own; what is left
    is a pocket no road reaches or a strip too thin for a grove, and one tree of
    the filler kind (woods_wood_<n>_1, a grove of its own: the check lets filler trees stand where no foot reaches) goes in it, on the
    two metre lattice, until clusters.far_from_trees names no tile. Returns how many trees went in."""
    t = terrain.Terrain(m)
    taken = [n["pos"] for n in m["nodes"]]
    placed = max([int(g.group(1)) for n in m["nodes"] for g in [re.match(r"woods_wood_(\d+)_", n["id"])] if g], default=0)   # its own number
    first = placed
    while placed < first + 400:
        far = clusters.far_from_trees(m, t)
        if not far:
            break
        x, y = far[0]
        options = [(2 * round(x / 2) + 2 * i, 2 * round(y / 2) + 2 * j) for i in range(-4, 5) for j in range(-4, 5)]
        options.sort(key=lambda q: math.dist(q, (x, y)))
        for q in options:
            tiles = [(q[0] + a, q[1] + b) for a in (-0.5, 0.5) for b in (-0.5, 0.5)]
            if all(c in t.open_tiles() if hasattr(t, "open_tiles") else (c not in t.rock and c not in t.water) for c in tiles) \
                    and not any(math.dist(q, p) < 3 for p in taken) and all(math.dist(q, r["pos"]) > 7.5 for r in m["rifts"]):
                placed += 1
                m["nodes"].append({"id": f"woods_wood_{placed}_1", "kind": "woods", "pos": [q[0], q[1]], "radius": 1.0, "amount": 40, "purity": 1.0})
                taken.append(q)
                t = terrain.Terrain(m)
                break
        else:
            raise SystemExit(f"{m.get('name')}: no room for a filler tree near ({x}, {y})")
    return placed - first


def trim_thin_raised(m):
    """Opening or filling bare rock (bare_rock.open_map) can leave a sliver of raised ground, rock laid over the edge of a ledge, that is
    under terrain.USABLE_WIDTH wide and still holds a tower. Such a sliver goes back to rock, the rule's own functions finding it, until
    none is left (check.py and write() refuse a map that keeps one). Returns how many tiles went."""
    bare_rock = load_module("bare_rock")
    gone = 0
    for _ in range(20):
        thin = terrain.thin_strips(m)
        if not thin:
            break
        rock, w, h = bare_rock.map_rock(m)
        for _pid, group in thin:
            for x, y in group:
                rock.add((int(x + w / 2 - 0.5), int(y + h / 2 - 0.5)))
                gone += 1
        m["mountains"] = bare_rock.rectangles(rock, w, h)
    return gone


def beside_nodes(m):
    """28 Nov (rules 156, FTT-481, card maps-beside-nodes): a camp or mine stands BESIDE its trees or rocks and works those within its
    workRadius, never on one (the rules refuse "on_node"). A prebuilt gatherer (a row with onNode) whose footprint covers a tile of a node
    of a kind it works has that node left out: the grove or rock group stands beside it. One place for every map this file writes
    (the rows say which buildings and which kinds, nothing is named here). Returns how many nodes it left out."""
    rows = json.load(open(os.path.join(HERE, "buildings.json")))
    gone = []
    for b in m.get("prebuilt", {}).get("buildings", []):
        row = rows.get(b["kind"])
        if not isinstance(row, dict) or not row.get("onNode"):
            continue
        side, x, y = row.get("tiles", 1), b["pos"][0], b["pos"][1]
        foot = {(x - side / 2 + 0.5 + i, y - side / 2 + 0.5 + j) for i in range(side) for j in range(side)}
        works = set(row.get("nodeKinds", []))
        gone += [n["id"] for n in m["nodes"] if n["kind"] in works and terrain.tree_cells(n) & foot]
    m["nodes"] = [n for n in m["nodes"] if n["id"] not in gone]
    return len(gone)


# 29 Nov (FTT-516, his yes to the mine speeds): every quarry digs at the same speed on every map, so 2 stone mines feed 1 mason
# everywhere. The speed is nodes.json's; a quarry's purity is always this.
QUARRY_PURITY = 1.0


def even_quarries(m):
    for n in m["nodes"]:
        if n["kind"] == "quarry":
            n["purity"] = QUARRY_PURITY


def write(stem, m, say):
    """Grows the map to one metre tiles (halve_grid.py, 8 Nov), then writes it and its picture."""
    final = stem in ABBEY_STEMS or designed(stem)
    if not final:   # the jam map's and a drawn map's counts are written final
        scale_runners(m)
    m = halve_grid.grow(m)
    if stem not in ABBEY_STEMS and m.get("mountains"):   # the abbey opens its own on its rows (abbey_open_bare)
        built = os.path.join(HERE, "maps", f"{stem}.json")
        tracks = json.load(open(built)).get("tracks", []) if os.path.exists(built) else []
        if designed(stem):
            tracks = load_module("bare_rock").road_tracks(m)   # a drawn map has no game file yet: its roads are walked from the map
        opened, filled, necks = load_module("bare_rock").open_map(m, tracks)
        say += f"; {opened} cells of bare grey rock floor opened as field, {filled} filled so a peak keeps a ridge whole, {necks} kept as a ridge's neck by a road"
    if designed(stem):
        say += f"; {trim_thin_raised(m)} tiles of thin raised ground given back to rock"
    if stem in KEEP_FROM_GAME:
        with open(os.path.join(HERE, "maps", f"{stem}.json")) as f:
            game = json.load(f)
        if "nodes" in KEEP_FROM_GAME[stem]:
            m["nodes"] = game["nodes"]   # before the detail, so each road's track is laid round the trees that stand in the game
    even_quarries(m)
    left_out = beside_nodes(m)
    if left_out:
        say += f"; {left_out} trees or rocks left out under a camp or mine (rules 156: it stands beside its nodes)"
    if m.get("mountains"):   # 26 Nov (no-grey-floor): rock opened along the map's border leaves strips with no wood in sight
        say += f"; {fill_shut_pockets(m)} filler trees where no tree was in sight"
    say += "; " + detail.add(m)   # map detail: props, tracks and ground zones (10 Nov)
    if stem in KEEP_FROM_GAME:
        for key in KEEP_FROM_GAME[stem]:
            m[key] = game[key]
        say += f"; {', '.join(KEEP_FROM_GAME[stem])} kept from the game's file"
    # 16 Nov: hand decor from another owner (shift-world's abbey cathedral and pines) rides on top of the generated props, so a
    # rebuild (the wave page reruns this after each Save) keeps it. content/decor/<map>.json: kinds and items, indices its own.
    decor_path = os.path.join(HERE, "decor", ("abbey" if stem in ABBEY_STEMS else stem) + ".json")
    if os.path.exists(decor_path) and "props" in m:
        with open(decor_path) as f:
            decor = json.load(f)
        base = len(m["props"]["kinds"])
        m["props"]["kinds"] += decor["kinds"]
        # 19 Nov (world's picture of the new east ground): decor set on rock that a drawing has since made raised building ground
        # (a bone catapult and flame tower read as enemies standing there, pines in the way) is left out; world re-homes it
        T = terrain.Terrain(m)
        keep = [it for it in decor["items"] if (math.floor(it[1]) + 0.5, math.floor(it[2]) + 0.5) not in T.plateau_of
                and "pine" not in decor["kinds"][it[0]]]   # 19 Nov night (Yassine): every decorative fir goes
        m["props"]["items"] += [[it[0] + base] + it[1:] for it in keep]
        say += f", {len(keep)} hand decor items" + (f" ({len(decor['items']) - len(keep)} on raised ground left out)" if len(keep) < len(decor["items"]) else "")
    # 22 Nov (grey-floor): rock written back as cell rectangles moves an edge by part of a metre, so a filler tree kept from the game
    # can stand just inside it now; such a tree goes (hand drawn groves are never dropped)
    rocks = [r["polygon"] for r in m.get("mountains", [])]
    m["nodes"] = [n for n in m["nodes"] if not (n["kind"] == "woods" and ("_wood_" in n["id"] or "_loose_" in n["id"])
                                                and any(terrain.inside(p, *n["pos"]) for p in rocks))]
    clear_start_view(m)   # every hand map: no tree hides a start building from the camera
    # 19 Nov late (Yassine: beside the abbey's ramp, space "too small to have tower + belt ... It shouldn't build smtg like that"):
    # no map is written with a strip of raised building ground under 3 tiles wide (terrain.thin_strips; check.py and audit.py hold
    # every map in the game to the same rule)
    thin = terrain.thin_strips(m)
    if thin:
        raise SystemExit(f"{stem}: NOT WRITTEN, raised building ground under {terrain.USABLE_WIDTH} tiles wide (a tower and its belt do not fit):\n"
                         + "\n".join(f"  plateau {pid}: {terrain.say_tiles(g)}" for pid, g in thin))
    # HAND_MAPS_OUT (19 Nov): a scratch folder to build into; content/safe_map.py checks it there before it reaches the game
    path = os.path.join(os.environ.get("HAND_MAPS_OUT") or os.path.join(HERE, "maps"), f"{stem}.json")
    # Written beside it, then swapped in (16 Nov: the wave page reruns this after each Save while the game may read the map),
    # so a reader sees the old file or the new one, never half of one.
    load_module("menu_words").apply(stem, m)   # the menu words (FTT-267): every maker writes them, so a rebuild keeps them
    with open(path + ".tmp", "w") as f:
        f.write(mapgen.dump(m) if "prebuilt" not in m else dump_prebuilt(m))
    os.replace(path + ".tmp", path)
    t = terrain.Terrain(m)
    roads = {}
    for season in ("summer", "winter"):
        seen = t.flood(m["hearthfire"]["pos"], season)
        for r in m["rifts"]:
            roads[(r["id"], season)] = terrain.simplify(t.path(seen, r["pos"])[::-1])
    png = mapgen.draw(m, roads, stem)
    print(f"{stem}: {say}; wrote {path} and {png}")


def dump_prebuilt(m):
    """Like mapgen.dump, with the prebuilt block one piece a line."""
    pre = m["prebuilt"]
    text = mapgen.dump({k: v for k, v in m.items() if k != "prebuilt"})
    rows = []
    for key in ("buildings", "splitters", "belts", "walls", "units"):
        if key == "units" and key not in pre:
            continue
        rows.append(f'    "{key}": [\n' + ",\n".join("      " + json.dumps(x) for x in pre[key]) + "\n    ]")
    block = '  "prebuilt": {\n' + ",\n".join(rows) + "\n  },\n"
    for anchor in ('  "endless":', '  "waves":'):
        if anchor in text:
            return text.replace(anchor, block + anchor)
    # Neither (a map on waves.json, like the guided maps, 12 Nov): the block goes last, so it is never dropped.
    body = text.rstrip()
    if not body.endswith("}"):
        raise SystemExit("dump_prebuilt: the map text does not end with }")
    return body[:-1].rstrip() + ",\n" + block.rstrip().rstrip(",") + "\n}\n"


MAKERS = {"first": first, "mountain-hold": mountain_hold, "valley": valley, "abbey": abbey, "abbey-hard": abbey_hard, "abbey-tutorial": abbey_tutorial}   # 19 Nov: barracks, testbed and equilibrium set aside (retired/maps), no longer written


def main():
    for name in sys.argv[1:] or sorted(MAKERS):
        write(*(MAKERS[name]() if name in MAKERS else design_map(name) if designed(name) else sys.exit(f"hand_maps: no maker and no drawing called {name}")))


if __name__ == "__main__":
    main()
