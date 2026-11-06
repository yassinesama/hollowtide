"""Groves of single trees: a grove is 3 to 9 "woods" nodes, each node one big tree, touching in an odd shaped cluster
(Yassine, 6 Nov, build 8). Resource groves (the ones placed for lumber camps) have 7 to 9 trees; filler clusters are in
clusters.py.

Everything is in tiles, and every tree and boulder stands on a tile centre (a tile is 2 of the sim's world units).
"""
import math
import random
import re

TREE_R = 0.5        # radius of one tree node: it fills its tile
CAMP_REACH = 3.0    # a lumber camp's work circle: every tree of a cluster stands this close to its camp spot (a camp needs
                    # 4 trees in its circle to run forever on their summer regrowth, 8 in winter)
CAMP_TREES = 9      # trees in a resource grove at most
TREE_WOOD = 40      # wood in a full tree (a bare tree takes about 5 minutes to grow back in summer, 11 in winter)
GROVE_R = 2.75      # the room the generator keeps for a grove, so a seed's other nodes stay where they were
MIN_RING = 1.9      # a ring rock stands this far or more from the middle one


def stands_clear(trees, nodes):
    """Can this grove join these nodes? Its first tree is the camp spot, and the 3 by 3 tiles round it hold no other node, so
    a camp and its belt fit. Every tree keeps off other trees' tiles and a clear tile from any rock or ore."""
    mx, my = trees[0]["pos"]
    for o in nodes:
        if abs(o["pos"][0] - mx) <= 1 and abs(o["pos"][1] - my) <= 1:
            return False
        room = 0.0 if o["kind"] == "woods" else 1.0
        if any(math.dist(t["pos"], o["pos"]) < t["radius"] + o["radius"] + room for t in trees):
            return False
    return True


def snap(x, y):
    """The centre of the tile holding this point."""
    return math.floor(x) + 0.5, math.floor(y) + 0.5


def to_free_tiles(pts, centre=None, min_ring=0.0):
    """Each point moves to its nearest tile that is not taken yet; none closer than min_ring to centre, unless it is
    the centre itself. Keeps the order, so ids stay stable."""
    out = []
    for (x, y) in pts:
        tiles = [(snap(x, y)[0] + dx, snap(x, y)[1] + dy) for dx in range(-2, 3) for dy in range(-2, 3)]
        tiles.sort(key=lambda t: (math.hypot(t[0] - x, t[1] - y), t))
        for t in tiles:
            if t in out:
                continue
            if centre is not None and t != centre and math.dist(t, centre) < min_ring:
                continue
            if centre is not None and t == centre and (x, y) != centre:
                continue
            out.append(t)
            break
    return out


def away(x, y, fire):
    """The direction from the fire to (x, y) in radians: a cluster grown this way leaves its camp spot facing the fire."""
    return math.atan2(y - fire[1], x - fire[0])


def spots(cx, cy, n, turn=0.0):
    """Tile centres for a cluster of n touching trees (Yassine, 6 Nov, build 8: rings let no belt through and looked nothing
    like a wood). The first is the camp spot at (cx, cy), on the cluster's edge, so the ground behind it stays free for a belt.
    The rest grow towards turn (radians) in an odd shape, none further than CAMP_REACH from the camp spot, so a camp there has
    the whole cluster in its work circle. Same arguments, same shape."""
    if not 3 <= n <= 9:
        raise ValueError("a grove has 3 to 9 trees")
    cx, cy = snap(cx, cy)
    rng = random.Random(f"{cx}:{cy}:{n}:{turn:.4f}")
    ux, uy = math.cos(turn), math.sin(turn)
    focus = (cx + 1.6 * ux, cy + 1.6 * uy)

    def allowed(t):
        dx, dy = t[0] - cx, t[1] - cy
        return math.hypot(dx, dy) <= CAMP_REACH and dx * ux + dy * uy >= -0.2

    chosen = [(cx, cy)]
    frontier = set()
    while len(chosen) < n:
        x, y = chosen[-1]
        frontier |= {t for t in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)) if allowed(t) and t not in chosen}
        pick = min(sorted(frontier), key=lambda t: math.dist(t, focus) + rng.uniform(0, 1.4))
        frontier.discard(pick)
        chosen.append(pick)
    return chosen


def nodes(gid, cx, cy, n, amount, purity, turn=0.0):
    """The grove as map nodes, ids gid_1 .. gid_n, each tree holding `amount` wood."""
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [x, y], "radius": TREE_R, "amount": amount, "purity": purity}
            for i, (x, y) in enumerate(spots(cx, cy, n, turn))]


def areas(nodes):
    """Where each forest may grow back (Yassine, 6 Nov 21:30): the map's "groves" list, one circle per grove, its most trees in
    "max". A tree is inside a circle when it stands closer to the centre than the radius, so a tree on the rim is outside.

    Every tree ends up inside exactly one circle, and two circles overlap by at most a tile. A cluster gets one circle, its
    reach plus a tile, less where a neighbour stands in the way. Clusters that lie too close for that are cut into smaller
    circles, and what is left is single trees with a circle of radius 1."""
    trees = {tuple(n["pos"]): n["id"] for n in nodes if n["kind"] == "woods"}
    clusters = {}
    for pos, tree in trees.items():
        clusters.setdefault(re.sub(r"_\d+$", "", tree), []).append(pos)
    free = set(trees)
    out, placed = [], []

    def inside(cx, cy, r):
        reach = int(math.ceil(r)) + 1
        x0, y0 = math.floor(cx) + 0.5, math.floor(cy) + 0.5
        return [(x0 + i, y0 + j) for i in range(-reach, reach + 1) for j in range(-reach, reach + 1)
                if (x0 + i, y0 + j) in trees and math.dist((x0 + i, y0 + j), (cx, cy)) < r]

    def room(cx, cy, r):
        return all(r + pr - math.dist((cx, cy), (px, py)) <= 1 for px, py, pr in placed if abs(px - cx) <= r + pr and abs(py - cy) <= r + pr)

    def add(gid, cx, cy, r, members):
        out.append({"id": gid, "centre": [cx, cy], "radius": r, "max": len(members)})
        placed.append((cx, cy, r))
        free.difference_update(members)

    named = lambda g: "_wood_" not in g and "_loose_" not in g
    for gid, pts in sorted(clusters.items(), key=lambda c: (not named(c[0]), -len(c[1]), c[0])):
        cx, cy = round(sum(p[0] for p in pts) / len(pts), 2), round(sum(p[1] for p in pts) / len(pts), 2)
        reach = max(math.dist(p, (cx, cy)) for p in pts)
        for extra in (1.0, 0.75, 0.5, 0.25, 0.02):
            r = round(reach + extra, 2)
            if len(inside(cx, cy, r)) == len(pts) and room(cx, cy, r):
                add(gid, cx, cy, r, pts)
                break
    part = 0
    for r in (5.0, 4.0, 3.0, 2.0):
        for p in sorted(free):
            if p not in free:
                continue
            members = inside(p[0], p[1], r)
            if len(members) >= 2 * r and all(m in free for m in members) and room(p[0], p[1], r):
                part += 1
                add(f"woods_part_{part}", p[0], p[1], r, members)
    for p in sorted(free):
        out.append({"id": trees[p], "centre": list(p), "radius": 1, "max": 1})
    return out


# Rocks go the way of the trees (Yassine, 2026-11-04): a quarry node is one boulder, about a tree's size, and they
# come in groups of 4: one in the middle for the mine, 3 on a ring. Stone regrows (nodes.json), 1 every 18 s per rock,
# so the 3 ring rocks feed one mine at its rate of 1 every 6 s. The mine sits on the middle rock and keeps it.
ROCK_R = 0.5         # radius of one boulder
ROCK_RING_R = 2.0    # the 3 ring rocks, this far from the middle one (inside the mine's 3 tile circle)
ROCK_STONE = 60      # stone in a full boulder (nodes.json maxAmount)
ROCK_GROUP_R = ROCK_RING_R + ROCK_R


def rock_spots(cx, cy, turn=0.0, angles=None):
    """The middle boulder and 3 on the ring (evenly spaced from turn, or at the given angles in radians), on tiles."""
    cx, cy = snap(cx, cy)
    if angles is None:
        angles = [turn + 2 * math.pi * i / 3 for i in range(3)]
    return to_free_tiles([(cx, cy)] + [(cx + ROCK_RING_R * math.cos(a), cy + ROCK_RING_R * math.sin(a)) for a in angles], (cx, cy), MIN_RING)


def rock_nodes(gid, cx, cy, amount, purity, turn=0.0, angles=None):
    """A rock group as map nodes: the middle boulder keeps gid, the ring ones are gid_2 .. gid_4."""
    out = []
    for i, (x, y) in enumerate(rock_spots(cx, cy, turn, angles)):
        out.append({"id": gid if i == 0 else f"{gid}_{i + 1}", "kind": "quarry", "pos": [x, y], "radius": ROCK_R,
                    "amount": amount, "purity": purity})
    return out
