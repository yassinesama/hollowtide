"""Groves of single trees (Yassine, 2026-11-04): a grove is 3 to 9 "woods" nodes close together, each node one big tree.
Resource groves (the ones placed for lumber camps) have CAMP_TREES; the loose filler groves 3 to 6.

Everything is in tiles, and every tree and boulder stands on a tile centre (a tile is 2 of the sim's world units). A
grove's ideal ring is worked out in plain geometry, then each point moves to the nearest free tile. Ring trees keep at
least MIN_RING from the middle, so the tiles beside a camp on the middle tree stay free for its belt.
"""
import math

TREE_R = 0.5        # radius of one tree node: it fills its tile
RING_R = 1.6        # 5 or 6 trees: one in the middle, the rest on this ring
SMALL_RING_R = 1.3  # 3 or 4 trees: all on this ring, none in the middle
CAMP_RING_R = 2.25  # 7 to 9 trees (a camp grove): one in the middle, the rest on this ring, so a lumber camp on the
                    # middle tree has every tree of the grove inside its 3 tile work circle (a camp needs 4 trees in its
                    # circle to run forever on their summer regrowth, 8 in winter)
CAMP_TREES = 9      # trees in a resource grove
TREE_WOOD = 40      # wood in a full tree (a bare tree takes about 5 minutes to grow back in summer, 11 in winter)
GROVE_R = CAMP_RING_R + TREE_R  # how far a grove reaches from its centre
MIN_RING = 1.9      # a ring tree stands this far or more from the middle of a camp grove


def stands_clear(trees, nodes):
    """Can this grove join these nodes? Its first tree is the middle one, and the 3 by 3 tiles round it hold no other node, so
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


def spots(cx, cy, n, turn=0.0, skip=None):
    """Tile centres for a grove of n trees (3 to 9) around (cx, cy): 3 or 4 on a small ring, 5 or 6 a middle tree and a
    small ring, 7 to 9 a middle tree and a camp ring.

    turn: rotation of the ring in radians. skip: (from_deg, to_deg), a sector of the ring left empty (for a belt
    leaving a camp on the middle tree); with skip the grove always has a middle tree and the ring trees share the
    rest of the circle.
    """
    if not 3 <= n <= 9:
        raise ValueError("a grove has 3 to 9 trees")
    cx, cy = snap(cx, cy)
    ring_r = CAMP_RING_R if n >= 7 else RING_R
    if skip is not None:
        a0, a1 = math.radians(skip[0]), math.radians(skip[1])
        free = 2 * math.pi - (a1 - a0)
        ring = n - 1
        pts = [(cx, cy)]
        for i in range(ring):
            a = a1 + free * (i + 0.5) / ring
            pts.append((cx + ring_r * math.cos(a), cy + ring_r * math.sin(a)))
        return to_free_tiles(pts, (cx, cy), MIN_RING if n >= 7 else 1.0)
    if n <= 4:
        return to_free_tiles([(cx + SMALL_RING_R * math.cos(turn + 2 * math.pi * i / n), cy + SMALL_RING_R * math.sin(turn + 2 * math.pi * i / n)) for i in range(n)])
    pts = [(cx, cy)]
    for i in range(n - 1):
        a = turn + 2 * math.pi * i / (n - 1)
        pts.append((cx + ring_r * math.cos(a), cy + ring_r * math.sin(a)))
    return to_free_tiles(pts, (cx, cy), MIN_RING if n >= 7 else 1.0)


def nodes(gid, cx, cy, n, amount, purity, turn=0.0, skip=None):
    """The grove as map nodes, ids gid_1 .. gid_n, each tree holding `amount` wood."""
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [x, y], "radius": TREE_R, "amount": amount, "purity": purity}
            for i, (x, y) in enumerate(spots(cx, cy, n, turn, skip))]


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
