"""Groves of single trees (Yassine, 2026-11-04): a grove is 3 to 6 "woods" nodes a few metres apart, each node one big tree.

Used by mapgen.py and by the one-off conversion of the hand-made maps.

The spacing rule: a drill is 2 m square and sits on one tree's centre, so a neighbouring tree (radius TREE_R) must stay
clear of that square. Trees on a ring of RING_R around a centre tree, or on a ring of SMALL_RING_R with no centre
tree, are all at least 3.5 m apart, which keeps them clear.
"""
import math

TREE_R = 1.0        # radius of one tree node, metres
RING_R = 3.2        # 5 or 6 trees: one in the middle, the rest on this ring
SMALL_RING_R = 2.6  # 3 or 4 trees: all on this ring, none in the middle
GROVE_R = RING_R + TREE_R  # how far a grove reaches from its centre


def spots(cx, cy, n, turn=0.0, skip=None):
    """Tree centres for a grove of n trees (3 to 6) around (cx, cy).

    turn: rotation of the ring in radians. skip: (from_deg, to_deg), a sector of the ring left empty (for a belt
    leaving a drill on the middle tree); with skip the grove always has a middle tree and the ring trees share the
    rest of the circle.
    """
    if not 3 <= n <= 6:
        raise ValueError("a grove has 3 to 6 trees")
    if skip is not None:
        a0, a1 = math.radians(skip[0]), math.radians(skip[1])
        free = 2 * math.pi - (a1 - a0)
        ring = n - 1
        out = [(cx, cy)]
        for i in range(ring):
            a = a1 + free * (i + 0.5) / ring
            out.append((cx + RING_R * math.cos(a), cy + RING_R * math.sin(a)))
        return out
    if n <= 4:
        return [(cx + SMALL_RING_R * math.cos(turn + 2 * math.pi * i / n), cy + SMALL_RING_R * math.sin(turn + 2 * math.pi * i / n)) for i in range(n)]
    out = [(cx, cy)]
    for i in range(n - 1):
        a = turn + 2 * math.pi * i / (n - 1)
        out.append((cx + RING_R * math.cos(a), cy + RING_R * math.sin(a)))
    return out


def nodes(gid, cx, cy, n, amount, purity, turn=0.0, skip=None, r=lambda v: round(v, 1)):
    """The grove as map nodes, ids gid_1 .. gid_n, each tree holding `amount` wood."""
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [r(x), r(y)], "radius": TREE_R, "amount": amount, "purity": purity}
            for i, (x, y) in enumerate(spots(cx, cy, n, turn, skip))]
