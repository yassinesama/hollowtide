"""The two small maps of the guided start (DESIGN.md "12 Nov 2026: the guided start"), and the ready made base of game 2.

Run: python3 -I content/guided_maps.py
It writes maps/guided-wood.json (game 1) and maps/guided-stone.json (game 2) with their pictures in docs/map, and prints
the places and game 2's prebuilt base as JSON for tutorial.json.

Both maps are 80 by 60 metres, the Hearthfire in the middle, and have the same base ground, so what the player learned
in game 1 sits in the same place in game 2.
- Three groves near the fire, 9 trees each: two north (A east, B west) and one south (C). The player builds camps
  at any of them (free building, 12 Nov). A camp needs 4 trees in reach to run forever, so 9 is plenty. Inside 22 metres
  of the fire there is no filler tree, so the ground between the groves stays free for belts.
- Game 1 has a rift on each side: the first wave comes from the right, where the tower stands; the surprise group comes
  from the left, where there is no tower, and the hero meets it.
- Game 2 has one rift, on the right, a palisade barrier across the map between it and the base with a gate on the road,
  and a stone rock group just inside the barrier.
The tree filler (clusters.py) puts woods everywhere else, seeded by the map's name, so the map is the same every run.

The maps are drawn in old two metre tiles like every hand map (hand_maps.py), then grown. Places and the base are given in
metres, after growing.
"""
import importlib.util
import json
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def load_module(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


hand_maps = load_module("hand_maps")
groves, clusters, terrain, halve_grid = hand_maps.groves, hand_maps.clusters, hand_maps.terrain, hand_maps.halve_grid

WIDTH, HEIGHT = 40, 30            # old tiles: 80 by 60 metres
GROVE_A = (2.5, 5.5)              # old tiles; its first tree is the camp spot, (5, 11) in metres
GROVE_B = (-2.5, 5.5)             # (-5, 11) in metres
GROVE_C = (0, -7)                 # (0, -14) in metres, south of the fire
RIFT_RIGHT, RIFT_LEFT = (17, 0), (-17, 0)
STONE = (6, -3)                   # game 2 rock group, old tiles: (12, -6) in metres, well inside the barrier
FAR_STONE = (-6, -6)              # a spare rock group, so the start ring holds stone on both maps (check.py)
BARRIER_X = 20                    # metres: game 2's palisade line, edge to edge, its gate across the road at y -2 to 1

# The base, in metres. Belts start on a tile of the giver and end on a tile of the taker (tile centres).
CAMP_A, CAMP_B = [5, 11], [-5, 11]
JOIN = [5.5, 7.5]                 # the junction where camp B's belt meets camp A's
SPLIT = [5.5, 2.5]                # the junction south of the join: wood to the tower and to the fire (the sawmill stood between them until plank merged into wood, 15 Nov)
TOWER = [12, 2]                   # 2 by 2, tiles x 11.5 to 12.5, y 1.5 to 2.5: the right side
BELTS = [
    [[5.5, 10.5], [5.5, 7.5]],                      # camp A down to the junction
    [[-4.5, 10.5], [-4.5, 7.5], [5.5, 7.5]],        # camp B along to the junction
    [[5.5, 7.5], [5.5, 2.5]],                       # the join straight down to the split
    [[5.5, 2.5], [11.5, 2.5]],                      # wood east to the tower
    [[5.5, 2.5], [5.5, 0.5], [2.5, 0.5]],           # wood into the fire by its east socket (17 Nov: the fire is 6 tiles wide)
]


def base_map(name, rifts, stone):
    fire = [0, 0]
    nodes = []
    for gid, (x, y) in (("woods_rich", GROVE_A), ("woods_second", GROVE_B), ("woods_south", GROVE_C)):
        nodes += groves.nodes(gid, x, y, 9, groves.TREE_WOOD, 1.0, turn=groves.away(x, y, fire))
    for gid, (x, y) in stone:
        # The base rocks are rich (2x): with one mine at normal speed the first stone arrow took 2 minutes (sim run, 12 Nov).
        nodes += groves.rock_nodes(gid, x, y, groves.ROCK_STONE, 2.0 if gid == "quarry_base" else 1.0, turn=groves.away(x, y, fire))
    return {"lengthsIn": "tiles", "name": name, "width": WIDTH, "height": HEIGHT, "origin": "centre", "maxRing": 0,
            "hearthfire": {"pos": fire}, "startRevealRadius": 20, "fireClearTiles": 6, "startPile": {"wood": 80}, "blightMetres": 10.0,
            "riftsAlwaysVisible": True, "nodes": nodes, "water": [], "mountains": [], "forest": [],
            "rifts": [{"id": rid, "pos": list(p)} for rid, p in rifts], "ruins": []}


def tiles_of(belts, buildings):
    """The tile centres under the base, so no filler tree stands on them."""
    out = set()
    for line in belts:
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1]))) or 1
            out |= {(a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps) for s in range(steps + 1)}
    for pos, side in buildings:
        h = (side - 1) / 2
        out |= {(pos[0] - h + i, pos[1] - h + j) for i in range(side) for j in range(side)}
    return out


def clear(m, taken, keep_ids):
    """Drops filler trees and loose rocks that stand on a base tile; the groves and rock groups placed by hand stay."""
    m["nodes"] = [n for n in m["nodes"] if n["id"] in keep_ids or not (terrain.tree_cells(n) & taken)]


BASE_PIECES = [(CAMP_A, 2), (CAMP_B, 2), (JOIN, 1), (SPLIT, 1), (TOWER, 2)]


WOOD_MAGE = [-4, -5]   # metres, south west of the fire: 17 Nov (Yassine), the mage the player walks to the gate before the first wave


def guided_wood():
    m = base_map("Guided: wood", [("rift_right", RIFT_RIGHT), ("rift_left", RIFT_LEFT)], [("quarry_spare", FAR_STONE)])
    m["maxRing"] = 2   # the fire mage is a ring 2 unit; a prebuilt unit above the map's ring is a load error (sim 1e69c97)
    keep = {n["id"] for n in m["nodes"]}
    say = clusters.add(m, random.Random("guided-wood"), terrain, groves)
    m = halve_grid.grow(m)
    clear(m, tiles_of(BELTS, BASE_PIECES) | {(WOOD_MAGE[0] - 0.5 + i, WOOD_MAGE[1] - 0.5 + j) for i in range(2) for j in range(2)}, keep)
    # 19 Nov evening (Yassine: overflow "as an example, don't teach"): the chapter starts with camp A, its belt through an overflow
    # junction whose front (east) feeds the arrow tower first, the rest on to the fire. No mage in any start set (19 Nov).
    m["prebuilt"] = {"buildings": [{"kind": "lumber_camp", "pos": CAMP_A, "rotation": 0},
                                   {"kind": "belt_overflow", "pos": SPLIT, "rotation": 90},
                                   {"kind": "arrow_tower", "pos": TOWER, "rotation": 0, "fill": 1.0}],
                     "splitters": [], "belts": [BELTS[0][:1] + [SPLIT], BELTS[3], BELTS[4]], "walls": []}
    return "guided-wood", m, say


# 16 Nov (Yassine: "we should have one about just manipulating the hero"): game 0, the hero alone. The same ground as game 1,
# no factory; two archers stand by the fire for calling and letting go. maxRing 2 so archers and bats are in this build.
HERO_ARCHERS = [[6, -5], [8, -5]]   # metres, south east of the fire
STONES = [-14, 10]                  # metres: the marked spot the first step walks to, north west, past grove B


def guided_hero():
    m = base_map("Guided: hero", [("rift_right", RIFT_RIGHT), ("rift_left", RIFT_LEFT)], [("quarry_spare", FAR_STONE)])
    m["maxRing"] = 2
    m["startLevel"] = 2   # stone opens at level 2; game 0 has the hero dig it by hand (16 Nov)
    keep = {n["id"] for n in m["nodes"]}
    say = clusters.add(m, random.Random("guided-hero"), terrain, groves)
    m = halve_grid.grow(m)
    clear(m, {(x - 0.5 + i, y - 0.5 + j) for x, y in HERO_ARCHERS + [STONES] for i in range(2) for j in range(2)}, keep)
    m["prebuilt"] = {"buildings": [], "splitters": [], "belts": [], "walls": [],
                     "units": [{"kind": "archer", "pos": p} for p in HERO_ARCHERS]}
    return "guided-hero", m, say


def barrier():
    """Game 2's palisade line on x = BARRIER_X, edge to edge, with a gate (3 wide, the only width a gate has) across the road at y -2 to 1."""
    top, bottom = HEIGHT, -HEIGHT
    return [{"from": [BARRIER_X, bottom], "to": [BARRIER_X, -2], "kind": "palisade"},
            {"from": [BARRIER_X, -2], "to": [BARRIER_X, 1], "kind": "gate"},
            {"from": [BARRIER_X, 1], "to": [BARRIER_X, top], "kind": "palisade"}]


def guided_stone():
    m = base_map("Guided: stone", [("rift_right", RIFT_RIGHT)], [("quarry_base", STONE), ("quarry_spare", FAR_STONE)])
    keep = {n["id"] for n in m["nodes"]}
    say = clusters.add(m, random.Random("guided-stone"), terrain, groves)
    m = halve_grid.grow(m)
    walls = barrier()
    wall_tiles = {(BARRIER_X + dx, y + 0.5) for dx in (-0.5, 0.5) for y in range(-HEIGHT, HEIGHT)}
    clear(m, tiles_of(BELTS, BASE_PIECES) | wall_tiles, keep)
    # The base stands in the map too, so the map checks (walls on tiles, the wall hole check) read it.
    m["prebuilt"] = {"buildings": base_buildings(), "splitters": [], "belts": BELTS, "walls": walls}
    # 20 Nov (rules 95: walls block a ground tower's sight; the night "Hold until dawn" took the bench 64 s, its towers blind behind
    # the palisade): the base stands on high ground, so every tower in it sees over the wall below and the chapter teaches it
    # ("Walls block shots from towers on the ground; build up high to shoot over"). The road climbs a ramp from the gate.
    m["plateaus"] = [{"id": "base_hill", "polygon": [list(p) for p in BASE_HILL], "height": BASE_HILL_HEIGHT,
                      "ramps": [[[BASE_HILL_RIM, -3.0], [BASE_HILL_RIM, 3.0]]],
                      "slope": {"foot": [float(BARRIER_X), 0.0], "top": [BASE_HILL_RIM, 0.0]}}]
    return "guided-stone", m, say


# The stone chapter's high ground (metres): everything the base needs (fire, camps, groves, the quarry, the spare rocks), its east
# rim BASE_HILL_RIM, a 6 m ramp down east to the gate at BARRIER_X (1.5 m up: 25 percent).
BASE_HILL_RIM = 14.0
BASE_HILL_HEIGHT = 1.5
BASE_HILL = [(-26.0, -24.0), (BASE_HILL_RIM, -24.0), (BASE_HILL_RIM, 22.0), (-26.0, 22.0)]


def base_buildings():
    return [{"kind": "lumber_camp", "pos": CAMP_A, "rotation": 0}, {"kind": "lumber_camp", "pos": CAMP_B, "rotation": 0},
            {"kind": "belt_junction", "pos": JOIN, "rotation": 0},
            {"kind": "belt_junction", "pos": SPLIT, "rotation": 0}, {"kind": "arrow_tower", "pos": TOWER, "rotation": 0}]


def stone_spots(m):
    head = next(n["pos"] for n in m["nodes"] if n["id"] == "quarry_base")
    return head


if __name__ == "__main__":
    for make in (guided_hero, guided_wood, guided_stone):
        stem, m, say = make()
        hand_maps.write(stem, m, say)
        if stem == "guided-stone":
            print("quarry_base middle rock (the mine spot):", stone_spots(m))
            print(json.dumps(m["prebuilt"]))
