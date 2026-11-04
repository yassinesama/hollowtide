"""A wooded map (Yassine, 2026-11-04): trees almost everywhere, mostly in dense clusters that block, with clearings
kept round the fire, the rifts, the monster roads and the hero's way to every resource. Used by mapgen.py (knob
--trees) and by the one-off pass on the hand-made maps.

How a tree blocks (content/terrain.py): every 1 m grid point within a tree's radius is solid for walkers, like forest.
A dense cluster (trees DENSE apart on a honeycomb) has no gap, so nobody walks through it until it is cut down; a loose
grove (groves.py, trees 3.2 m or more apart) leaves gaps the hero walks through.

The rules, all measured on the 1 m grid ("open ground" is every point in the map that is not rock, forest, water or
high ground):
1. Kept clear, so the map still plays: FIRE_CLEAR metres round the fire, RIFT_CLEAR round each rift, ROAD_HALF metres
   either side of every summer and winter monster road (so check-maps still finds the roads), PATH_HALF either side of
   the hero's walk from the fire to every resource and ruin (so each can still be reached on foot), and a ring round
   every node and ruin.
2. Dense clusters (woods_wood_k_i, 6 to 30 trees) are grown everywhere else until trees cover `share` of the open
   ground (default a third). A cluster's trees that would break rule 1 are dropped one by one, so the woods hug the
   roads and paths: that narrows the lanes to about 2 x ROAD_HALF metres without closing them.
3. Loose groves (woods_loose_k_i) fill what is left, until every open point outside the fire and rift clearings and
   the lanes has a tree within NEAR metres (12): wherever the player stands, wood is in sight.
"""
import math

DENSE = 1.7         # metres between trees in a dense cluster; with 1 m trees every point between them is solid
TREE_AMOUNT = 40    # wood in one cluster or loose tree: a full tree (groves.TREE_WOOD)
FIRE_CLEAR = 22.0   # the fire's clearing (the start light and the first build area)
RIFT_CLEAR = 15.0
ROAD_HALF = 3.5     # a monster road keeps this much open ground either side
PATH_HALF = 2.5     # the hero's way to a resource or ruin keeps this much either side (the sim's path cells are 2 m)
NODE_RING = 2.0     # open ground round every node and ruin
NEAR = 12.0         # from any open point, a tree within this many metres
LOOSE_ROCKS_PER_HECTARE = 4.0  # loose boulders: 11 on a 200 by 140 m map


def honeycomb(rng, cx, cy, n, stretch=1.0, angle=0.0):
    """n tree centres on a honeycomb of DENSE metres, grown outward from (cx, cy) as a blob (a band when stretch > 1)."""
    ca, sa = math.cos(angle), math.sin(angle)

    def at(i, j):
        return DENSE * (i + j / 2), DENSE * j * math.sqrt(3) / 2

    def cost(c):
        x, y = at(*c)
        return math.hypot(x / stretch, y) + rng.uniform(0, 0.8)

    nbrs = ((1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1))
    chosen, frontier = {(0, 0)}, set(nbrs)
    while len(chosen) < n:
        best = min(sorted(frontier), key=cost)
        frontier.discard(best)
        chosen.add(best)
        frontier |= {(best[0] + d[0], best[1] + d[1]) for d in nbrs} - chosen
    out = []
    for c in sorted(chosen):
        x, y = at(*c)
        out.append((cx + x * ca - y * sa, cy + x * sa + y * ca))
    return out


def tree_nodes(gid, pts, amount=TREE_AMOUNT, purity=1.0, radius=1.0):
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [round(x, 1), round(y, 1)], "radius": radius,
             "amount": amount, "purity": purity} for i, (x, y) in enumerate(pts)]


def disc(x, y, r):
    """Grid points within r of (x, y)."""
    return {(gx, gy) for gx in range(int(math.floor(x - r)), int(math.ceil(x + r)) + 1)
            for gy in range(int(math.floor(y - r)), int(math.ceil(y + r)) + 1) if math.hypot(gx - x, gy - y) <= r}


def grow(cells, r):
    out = set()
    offs = [(dx, dy) for dx in range(-int(math.ceil(r)), int(math.ceil(r)) + 1)
            for dy in range(-int(math.ceil(r)), int(math.ceil(r)) + 1) if math.hypot(dx, dy) <= r]
    for (x, y) in cells:
        for dx, dy in offs:
            out.add((x + dx, y + dy))
    return out


class Bucket:
    """Tree centres in 4 m buckets, for 'is a tree within d' questions."""

    def __init__(self):
        self.b = {}

    def add(self, x, y):
        self.b.setdefault((int(math.floor(x / 4)), int(math.floor(y / 4))), []).append((x, y))

    def near(self, x, y, d):
        k = int(math.ceil(d / 4))
        bx, by = int(math.floor(x / 4)), int(math.floor(y / 4))
        for i in range(bx - k, bx + k + 1):
            for j in range(by - k, by + k + 1):
                for (px, py) in self.b.get((i, j), ()):
                    if (px - x) ** 2 + (py - y) ** 2 <= d * d:
                        return True
        return False


def open_ground(t, m):
    hw, hh = int(m["width"] / 2), int(m["height"] / 2)
    solid = t.rock | t.water | set(t.plateau_of)
    return {(x, y) for x in range(-hw, hw + 1) for y in range(-hh, hh + 1)} - solid


def exempt_from_near(m, p):
    """Open points the 12 m rule leaves alone: the fire's and the rifts' clearings."""
    fire = m["hearthfire"]["pos"]
    return math.dist(p, fire) < FIRE_CLEAR or any(math.dist(p, r["pos"]) < RIFT_CLEAR for r in m["rifts"])


def roads(m, t):
    """The grid points of every summer and winter monster road, rift to fire."""
    fire = tuple(m["hearthfire"]["pos"])
    out = set()
    for season in ("summer", "winter"):
        seen = t.flood(fire, season)
        for r in m["rifts"]:
            out |= set(t.path(seen, r["pos"]))
    return out


def far_from_trees(m, t):
    """Open points with no tree within NEAR metres, outside the fire's and rifts' clearings and the lanes (ROAD_HALF
    either side of a monster road). check.py uses this too."""
    trees = Bucket()
    for n in m["nodes"]:
        if n["kind"] == "woods" and n.get("amount", 1) > 0:
            trees.add(*n["pos"])
    lanes = grow(roads(m, t), ROAD_HALF)
    return [p for p in sorted(open_ground(t, m) - lanes) if not exempt_from_near(m, p) and not trees.near(p[0], p[1], NEAR)]


def add(m, rng, terrain, groves, share=1 / 3, extra_targets=(), avoid=(), say=print):
    """Grow woods on map m (its "nodes" list grows). extra_targets: more (x, y) points the hero must reach (ruins a
    ring adds). avoid: (x, y, r) circles kept clear (prebuilt pieces). Returns a one-line summary."""
    fire = tuple(m["hearthfire"]["pos"])
    hw, hh = m["width"] / 2, m["height"] / 2
    t = terrain.Terrain(m)
    ground = open_ground(t, m)

    # 0. Loose boulders (Yassine, 2026-11-04: "plus loose ones about"): single quarry nodes in the open, beyond the fire's
    # clearing, off the roads, apart from every other node. Placed first, so the woods below keep a ring and a path.
    lanes = grow(roads(m, t), ROAD_HALF + 2)
    solid0 = t.rock | t.water | set(t.plateau_of) | t.trees
    want_rocks = max(4, round(LOOSE_ROCKS_PER_HECTARE * m["width"] * m["height"] / 10000))
    loose_rocks = 0
    for _ in range(4000):
        if loose_rocks >= want_rocks:
            break
        x, y = rng.uniform(-hw + 4, hw - 4), rng.uniform(-hh + 4, hh - 4)
        if math.dist((x, y), fire) < FIRE_CLEAR + 3 or any(math.dist((x, y), r["pos"]) < RIFT_CLEAR + 3 for r in m["rifts"]):
            continue
        if (round(x), round(y)) in lanes or disc(x, y, groves.ROCK_R + 1) & solid0:
            continue
        if any(math.dist((x, y), n["pos"]) < n["radius"] + 6 for n in m["nodes"]) or any(math.dist((x, y), r["pos"]) < 6 for r in m.get("ruins", [])):
            continue
        loose_rocks += 1
        m["nodes"].append({"id": f"quarry_loose_{loose_rocks}", "kind": "quarry", "pos": [round(x, 1), round(y, 1)],
                           "radius": groves.ROCK_R, "amount": groves.ROCK_STONE, "purity": 1.0})

    # 1. What stays clear.
    keep = disc(fire[0], fire[1], FIRE_CLEAR)
    for r in m["rifts"]:
        keep |= disc(r["pos"][0], r["pos"][1], RIFT_CLEAR)
    keep |= grow(roads(m, t), ROAD_HALF)
    seen = t.flood(fire, "summer")
    targets = [tuple(n["pos"]) for n in m["nodes"] if n["kind"] != "woods"]
    groups = {}
    for n in m["nodes"]:
        if n["kind"] == "woods":
            groups.setdefault(n["id"].rsplit("_", 1)[0] if n["id"][-1].isdigit() else n["id"], []).append(tuple(n["pos"]))
    targets += [pts[0] for pts in groups.values()]
    targets += [tuple(r["pos"]) for r in m.get("ruins", [])] + [tuple(p) for p in extra_targets]
    walk = set()
    for p in targets:
        walk |= set(t.path(seen, p))
    keep |= grow(walk, PATH_HALF)
    for n in m["nodes"]:
        keep |= disc(n["pos"][0], n["pos"][1], n["radius"] + NODE_RING)
    for p in [r["pos"] for r in m.get("ruins", [])] + [list(p) for p in extra_targets]:
        keep |= disc(p[0], p[1], 3 + NODE_RING)
    for (x, y, r) in avoid:
        keep |= disc(x, y, r)
    solid = t.rock | t.water | set(t.plateau_of)

    trees = Bucket()
    covered = set(t.trees)
    for n in m["nodes"]:
        if n["kind"] == "woods":
            trees.add(*n["pos"])

    def fits(x, y, spacing):
        if abs(x) > hw - 2 or abs(y) > hh - 2:
            return False
        if trees.near(x, y, spacing - 0.01):
            return False
        foot = terrain.tree_points(x, y, 1.0, hw, hh) | disc(x, y, 1.0)
        return not (foot & keep or foot & solid)

    def plant(gid, pts):
        m["nodes"].extend(tree_nodes(gid, pts))
        for (x, y) in pts:
            trees.add(x, y)
            covered.update(disc(x, y, 1.0))

    # 2. Dense clusters until the share is reached.
    want = share * len(ground)
    spots = [(x + rng.uniform(-3, 3), y + rng.uniform(-3, 3)) for x in range(int(-hw), int(hw) + 1, 7) for y in range(int(-hh), int(hh) + 1, 7)]
    rng.shuffle(spots)
    k = 0
    for rounds in range(3):
        for (cx, cy) in spots:
            if len(covered & ground) >= want:
                break
            pts = honeycomb(rng, cx, cy, rng.randint(6, 30), stretch=rng.uniform(1, 2.5), angle=rng.uniform(0, math.pi))
            keepers = []
            for (x, y) in pts:
                if fits(x, y, DENSE) and all(math.hypot(x - a, y - b) >= DENSE - 0.01 for a, b in keepers):
                    keepers.append((x, y))
            if len(keepers) >= 4:
                k += 1
                plant(f"woods_wood_{k}", keepers)
    dense = k

    # 3. Loose groves until every open point has a tree within NEAR metres.
    loose = 0
    for _ in range(10):
        gaps = far_from_trees(m, t)
        if not gaps:
            break
        rng.shuffle(gaps)
        for (gx, gy) in gaps:
            if trees.near(gx, gy, NEAR):
                continue
            for _try in range(30):
                cx, cy = gx + rng.uniform(-8, 8), gy + rng.uniform(-8, 8)
                pts = [p for p in groves.spots(cx, cy, rng.randint(3, 6), turn=rng.uniform(0, 2 * math.pi)) if fits(p[0], p[1], 3.0)]
                if not pts and fits(gx, gy, 3.0):
                    pts = [(gx, gy)]  # a single tree where no grove fits
                if pts and any(math.hypot(px - gx, py - gy) <= NEAR for px, py in pts):
                    loose += 1
                    plant(f"woods_loose_{loose}", pts)
                    break
    left = len(far_from_trees(m, t))
    n_trees = sum(1 for n in m["nodes"] if n["kind"] == "woods")
    return (f"{loose_rocks} loose boulders, {n_trees} trees, woods over {100 * len(covered & ground) / len(ground):.0f}% of the open ground "
            f"({dense} dense clusters, {loose} loose groves), {left} open points with no tree within {NEAR:g} m")
