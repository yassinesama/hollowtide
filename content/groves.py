"""Groves of single trees (Yassine, 2026-11-04): a grove is 3 to 9 "woods" nodes a few metres apart, each node one big tree.
Resource groves (the ones placed for lumber camps) have CAMP_TREES; the loose filler groves 3 to 6.

Used by mapgen.py and by the one-off conversion of the hand-made maps.

The spacing rule: a drill is 2 m square and sits on one tree's centre, so a neighbouring tree (radius TREE_R) must stay
clear of that square. Trees on a ring of RING_R around a centre tree, or on a ring of SMALL_RING_R with no centre
tree, are all at least 3.5 m apart, which keeps them clear.
"""
import math

TREE_R = 1.0        # radius of one tree node, metres
RING_R = 3.2        # 5 or 6 trees: one in the middle, the rest on this ring
SMALL_RING_R = 2.6  # 3 or 4 trees: all on this ring, none in the middle
CAMP_RING_R = 4.5   # 7 to 9 trees (a camp grove): one in the middle, the rest on this ring, so a lumber camp on the
                    # middle tree has every tree of the grove inside its 6 m work circle (Yassine, 2026-11-04: a camp
                    # needs about 8 trees in its circle to run forever on their regrowth)
CAMP_TREES = 9      # trees in a resource grove
TREE_WOOD = 40      # wood in a full tree (Yassine: a bare tree with 40 wood max takes about 11 minutes to grow back)
GROVE_R = CAMP_RING_R + TREE_R  # how far a grove reaches from its centre (the biggest shape)


def spots(cx, cy, n, turn=0.0, skip=None):
    """Tree centres for a grove of n trees (3 to 9) around (cx, cy): 3 or 4 on a small ring, 5 or 6 a middle tree and a
    3.2 m ring, 7 to 9 a middle tree and a 4.5 m ring.

    turn: rotation of the ring in radians. skip: (from_deg, to_deg), a sector of the ring left empty (for a belt
    leaving a drill on the middle tree); with skip the grove always has a middle tree and the ring trees share the
    rest of the circle.
    """
    if not 3 <= n <= 9:
        raise ValueError("a grove has 3 to 9 trees")
    ring_r = CAMP_RING_R if n >= 7 else RING_R
    if skip is not None:
        a0, a1 = math.radians(skip[0]), math.radians(skip[1])
        free = 2 * math.pi - (a1 - a0)
        ring = n - 1
        out = [(cx, cy)]
        for i in range(ring):
            a = a1 + free * (i + 0.5) / ring
            out.append((cx + ring_r * math.cos(a), cy + ring_r * math.sin(a)))
        return out
    if n <= 4:
        return [(cx + SMALL_RING_R * math.cos(turn + 2 * math.pi * i / n), cy + SMALL_RING_R * math.sin(turn + 2 * math.pi * i / n)) for i in range(n)]
    out = [(cx, cy)]
    for i in range(n - 1):
        a = turn + 2 * math.pi * i / (n - 1)
        out.append((cx + ring_r * math.cos(a), cy + ring_r * math.sin(a)))
    return out


def nodes(gid, cx, cy, n, amount, purity, turn=0.0, skip=None, r=lambda v: round(v, 1)):
    """The grove as map nodes, ids gid_1 .. gid_n, each tree holding `amount` wood."""
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [r(x), r(y)], "radius": TREE_R, "amount": amount, "purity": purity}
            for i, (x, y) in enumerate(spots(cx, cy, n, turn, skip))]
