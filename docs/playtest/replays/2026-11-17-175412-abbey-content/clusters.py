"""A wooded map (Yassine, 2026-11-04): trees almost everywhere, mostly in dense clusters that block, with clearings
kept round the fire, the rifts, the monster roads and the hero's way to every resource. Used by mapgen.py (knob
--trees) and by the one-off pass on the hand-made maps.

Everything is in tiles, and a tile is known by its centre (content/terrain.py). A tree fills its tile and blocks it
(terrain.py). A dense cluster is trees on touching tiles, so nobody walks through it until it is cut down; a loose
grove (groves.py) leaves free tiles the hero walks through.

The rules ("open ground" is every tile in the map that is not rock, forest, water or high ground):
1. Kept clear, so the map still plays: FIRE_CLEAR tiles round the fire, RIFT_CLEAR round each rift, ROAD_HALF tiles
   either side of every summer and winter monster road (so check-maps still finds the roads), PATH_HALF either side of
   the hero's walk from the fire to every resource and ruin (so each can still be reached on foot), and a ring round
   every node and ruin.
2. Dense clusters (woods_wood_k_i) are grown at random spots until trees cover `share` of the open ground (default a
   third): mostly small ones of 3 to 8 trees, some real woods of 20 to 70, so the same trees leave wide clearings to build in.
   A cluster's trees that would break rule 1 are dropped one by one, so the woods hug the roads and paths: that narrows
   the lanes to about 2 x ROAD_HALF tiles without closing them.
3. Small clusters (woods_loose_k_i, 3 to 6 touching trees in an odd shape) fill what is left, until every open tile outside
   the fire and rift clearings and the lanes has a tree within NEAR tiles: wherever the player stands, wood is in sight.
4. A few lone trees between them (woods_loose_k_1), so the woods do not end in a hard line.

The hero's way to every resource is also the belt's way (Yassine, 6 Nov, build 8): nothing stands within a tile of it, so
that lane is always 3 tiles wide.
"""
import math

TREE_AMOUNT = 40    # wood in one cluster or loose tree: a full tree (groves.TREE_WOOD)
FIRE_CLEAR = 11.0   # the fire's clearing (the start light and the first build area)
RIFT_CLEAR = 7.5
ROAD_HALF = 1.75    # a monster road keeps this much open ground either side
PATH_HALF = 1.25    # the hero's way to a resource or ruin keeps this much either side
NODE_RING = 1.0     # open ground round every node and ruin
NEAR = 6.0          # from any open tile, a tree within this many tiles
LONE_TREES_PER_THOUSAND_TILES = 4.0  # lone trees between the clusters: 28 on a 100 by 70 tile map
LOOSE_ROCKS_PER_THOUSAND_TILES = 1.6  # loose boulders: 11 on a 100 by 70 tile map


def blob(rng, cx, cy, n, stretch=1.0, angle=0.0):
    """n touching tiles grown outward from the tile at (cx, cy), a round blob, or a band when stretch > 1."""
    ca, sa = math.cos(angle), math.sin(angle)
    start = (math.floor(cx) + 0.5, math.floor(cy) + 0.5)

    def cost(c):
        dx, dy = c[0] - start[0], c[1] - start[1]
        return math.hypot((dx * ca + dy * sa) / stretch, -dx * sa + dy * ca) + rng.uniform(0, 1.5)

    nbrs = ((1, 0), (-1, 0), (0, 1), (0, -1))
    chosen, frontier = {start}, {(start[0] + d[0], start[1] + d[1]) for d in nbrs}
    while len(chosen) < n:
        best = min(sorted(frontier), key=cost)
        frontier.discard(best)
        chosen.add(best)
        frontier |= {(best[0] + d[0], best[1] + d[1]) for d in nbrs} - chosen
    return sorted(chosen)


def pieces(pts):
    """Tiles split into the pieces that touch, diagonals included."""
    left, out = set(pts), []
    while left:
        start = min(left)
        left.discard(start)
        piece, todo = [start], [start]
        while todo:
            x, y = todo.pop()
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    p = (x + dx, y + dy)
                    if p in left:
                        left.discard(p)
                        piece.append(p)
                        todo.append(p)
        out.append(sorted(piece))
    return out


def tree_nodes(gid, pts, amount=TREE_AMOUNT, purity=1.0, radius=0.5):
    return [{"id": f"{gid}_{i + 1}", "kind": "woods", "pos": [x, y], "radius": radius,
             "amount": amount, "purity": purity} for i, (x, y) in enumerate(pts)]


def disc(x, y, r):
    """Tiles whose centre is within r of (x, y)."""
    return {(i + 0.5, j + 0.5) for i in range(int(math.floor(x - r)) - 1, int(math.ceil(x + r)) + 1)
            for j in range(int(math.floor(y - r)) - 1, int(math.ceil(y + r)) + 1) if math.hypot(i + 0.5 - x, j + 0.5 - y) <= r}


def grow(cells, r):
    out = set()
    offs = [(dx, dy) for dx in range(-int(math.ceil(r)), int(math.ceil(r)) + 1)
            for dy in range(-int(math.ceil(r)), int(math.ceil(r)) + 1) if math.hypot(dx, dy) <= r]
    for (x, y) in cells:
        for dx, dy in offs:
            out.add((x + dx, y + dy))
    return out


class Bucket:
    """Tree centres in buckets 2 tiles across, for 'is a tree within d' questions."""

    def __init__(self):
        self.b = {}

    def add(self, x, y):
        self.b.setdefault((int(math.floor(x / 2)), int(math.floor(y / 2))), []).append((x, y))

    def near(self, x, y, d):
        k = int(math.ceil(d / 2))
        bx, by = int(math.floor(x / 2)), int(math.floor(y / 2))
        for i in range(bx - k, bx + k + 1):
            for j in range(by - k, by + k + 1):
                for (px, py) in self.b.get((i, j), ()):
                    if (px - x) ** 2 + (py - y) ** 2 <= d * d:
                        return True
        return False


def high_solid(t, m):
    """Plateau tiles that take no tree. A small plateau is a bare hilltop; a map whose high ground is most of the land
    ("woodedPlateaus", the valley, 10 Nov) grows woods up there too, only its ramps kept bare."""
    return set(t.ramp_tiles) if m.get("woodedPlateaus") else set(t.plateau_of)


def _inside(poly, x, y):
    """Is (x, y) inside the polygon (even-odd rule)?"""
    hit = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            hit = not hit
    return hit


def belt_only(m, _unused=None):
    """Tiles inside the map's "beltOnly" zones (the valley floors, 10 Nov): no woods there, and the near rule leaves
    them alone, so the enemy road and the belts across stay open."""
    k = 2 if m.get("tileMetres") == 1 else 1
    hw, hh = int(m["width"] / 2), int(m["height"] / 2)
    out = set()
    for z in m.get("beltOnly", []):
        xs = [p[0] for p in z["polygon"]]
        ys = [p[1] for p in z["polygon"]]
        for x in range(max(-hw, int(min(xs)) - 1), min(hw, int(max(xs)) + 1)):
            for y in range(max(-hh, int(min(ys)) - 1), min(hh, int(max(ys)) + 1)):
                if _inside(z["polygon"], x + 0.5, y + 0.5):
                    out.add((x + 0.5, y + 0.5))
    return out


def open_ground(t, m):
    hw, hh = int(m["width"] / 2), int(m["height"] / 2)
    solid = t.rock | t.water | high_solid(t, m)
    return {(x + 0.5, y + 0.5) for x in range(-hw, hw) for y in range(-hh, hh)} - solid - belt_only(m)


def exempt_from_near(m, p, k=1):
    """Open tiles the near rule leaves alone: the fire's and the rifts' clearings. k is tiles per old two metre tile."""
    fire = m["hearthfire"]["pos"]
    # 16 Nov: ground a map keeps clear on purpose ("clearGround": the abbey's plateau path and pad) is left alone too.
    if any(_inside(poly, p[0], p[1]) for poly in m.get("clearGround", [])):
        return True
    return math.dist(p, fire) < FIRE_CLEAR * k or any(math.dist(p, r["pos"]) < RIFT_CLEAR * k for r in m["rifts"])


def roads(m, t):
    """The tiles of every summer and winter monster road, rift to fire."""
    fire = tuple(m["hearthfire"]["pos"])
    out = set()
    for season in ("summer", "winter"):
        seen = t.flood(fire, season)
        for r in m["rifts"]:
            out |= set(t.path(seen, r["pos"]))
    return out


def far_from_trees(m, t):
    """Open tiles with no tree within NEAR tiles, outside the fire's and rifts' clearings and the lanes (ROAD_HALF
    either side of a monster road). check.py uses this too."""
    trees = Bucket()
    for n in m["nodes"]:
        if n["kind"] == "woods" and n.get("amount", 1) > 0:
            trees.add(*n["pos"])
    # A map in one metre tiles (8 Nov): the old tile distances double. The small tiles' middles sit half a tile off the
    # old ones, so the near rule gets that one small tile of slack.
    k = 2 if m.get("tileMetres") == 1 else 1
    lanes = grow(roads(m, t), ROAD_HALF * k)
    return [p for p in sorted(open_ground(t, m) - lanes) if not exempt_from_near(m, p, k) and not trees.near(p[0], p[1], NEAR * k + (k - 1))]


def add(m, rng, terrain, groves, share=1 / 3, extra_targets=(), avoid=(), say=print):
    """Grow woods on map m (its "nodes" list grows). extra_targets: more (x, y) points the hero must reach (ruins a
    ring adds). avoid: (x, y, r) circles kept clear (prebuilt pieces). Returns a one-line summary."""
    fire = tuple(m["hearthfire"]["pos"])
    hw, hh = m["width"] / 2, m["height"] / 2
    t = terrain.Terrain(m)
    ground = open_ground(t, m)

    # 0. Loose boulders (Yassine, 2026-11-04: "plus loose ones about"): single quarry nodes in the open, beyond the fire's
    # clearing, off the roads, apart from every other node. Placed first, so the woods below keep a ring and a path.
    lanes = grow(roads(m, t), ROAD_HALF + 1)
    solid0 = t.rock | t.water | high_solid(t, m) | t.trees | belt_only(m, terrain)
    want_rocks = max(4, round(LOOSE_ROCKS_PER_THOUSAND_TILES * m["width"] * m["height"] / 1000))
    loose_rocks = 0
    for _ in range(4000):
        if loose_rocks >= want_rocks:
            break
        x, y = terrain.on_tile(rng.uniform(-hw + 2, hw - 2), rng.uniform(-hh + 2, hh - 2))
        if math.dist((x, y), fire) < FIRE_CLEAR + 1.5 or any(math.dist((x, y), r["pos"]) < RIFT_CLEAR + 1.5 for r in m["rifts"]):
            continue
        if (x, y) in lanes or disc(x, y, groves.ROCK_R + 0.5) & solid0:
            continue
        if any(math.dist((x, y), n["pos"]) < n["radius"] + 3 for n in m["nodes"]) or any(math.dist((x, y), r["pos"]) < 3 for r in m.get("ruins", [])):
            continue
        loose_rocks += 1
        m["nodes"].append({"id": f"quarry_loose_{loose_rocks}", "kind": "quarry", "pos": [x, y],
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
    # hard: never a tree, whatever else; keep is that plus the margins.
    core = keep | walk
    hard = core | grow(walk, 1.0)
    keep |= grow(walk, PATH_HALF)
    for n in m["nodes"]:
        keep |= disc(n["pos"][0], n["pos"][1], n["radius"] + NODE_RING)
        hard |= disc(n["pos"][0], n["pos"][1], n["radius"] + 0.5)
        core |= disc(n["pos"][0], n["pos"][1], n["radius"] + 0.5)
    for p in [r["pos"] for r in m.get("ruins", [])] + [list(p) for p in extra_targets]:
        keep |= disc(p[0], p[1], 1.5 + NODE_RING)
    for (x, y, r) in avoid:
        keep |= disc(x, y, r)
        hard |= disc(x, y, r)
    solid = t.rock | t.water | high_solid(t, m) | belt_only(m, terrain)

    trees = Bucket()
    covered = set(t.trees)
    for n in m["nodes"]:
        if n["kind"] == "woods":
            trees.add(*n["pos"])

    def fits(x, y, spacing, tight=False):
        if abs(x) > hw - 1 or abs(y) > hh - 1:
            return False
        if trees.near(x, y, spacing - 0.01):
            return False
        return (x, y) not in (hard if tight else keep) and (x, y) not in solid

    def plant(gid, pts):
        m["nodes"].extend(tree_nodes(gid, pts))
        for (x, y) in pts:
            trees.add(x, y)
            covered.add((x, y))

    # 2. Dense clusters until the share is reached.
    want = share * len(ground)
    k = 0
    for _ in range(len(ground)):
        if len(covered & ground) >= want:
            break
        size = rng.randint(20, 70) if rng.random() < 0.4 else rng.randint(3, 8)
        cx, cy = rng.uniform(-hw, hw), rng.uniform(-hh, hh)
        if trees.near(cx, cy, 3.0):
            continue  # a clearing stays a clearing: a new cluster starts away from the others
        pts = blob(rng, cx, cy, size, stretch=rng.uniform(1, 2.5), angle=rng.uniform(0, math.pi))
        keepers = [p for p in pts if fits(p[0], p[1], 1.0)]
        if len(keepers) >= 3:
            for piece in pieces(keepers):  # a grove is one connected piece: dropped trees can split a cluster
                k += 1
                plant(f"woods_wood_{k}", piece)
    dense = k

    # 3. Loose groves until every open tile has a tree within NEAR tiles.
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
                cx, cy = gx + rng.uniform(-4, 4), gy + rng.uniform(-4, 4)
                pts = [p for p in blob(rng, cx, cy, rng.randint(3, 6), stretch=rng.uniform(1, 2), angle=rng.uniform(0, math.pi)) if fits(p[0], p[1], 1.0)]
                if not pts and fits(gx, gy, 1.5):
                    pts = [(gx, gy)]  # a single tree where no grove fits
                if pts and any(math.hypot(px - gx, py - gy) <= NEAR for px, py in pts):
                    for piece in pieces(pts):
                        loose += 1
                        plant(f"woods_loose_{loose}", piece)
                    break
            else:
                # Tight spot between lanes and paths: one tree on the nearest free tile, on the margin of a path if it must.
                near = sorted(disc(gx, gy, NEAR), key=lambda c: math.dist(c, (gx, gy)))
                pick = next((c for c in near if fits(c[0], c[1], 1.0, tight=True)), None)
                if not pick:  # the rare pocket shut in by lanes: one tree beside the way itself, so the near rule still holds
                    pick = next((c for c in near if c not in core and c not in solid and not trees.near(c[0], c[1], 0.99)), None)
                if pick:
                    loose += 1
                    plant(f"woods_loose_{loose}", [pick])
    # 4. A few lone trees in the open, well clear of the woods.
    lone = 0
    want_lone = round(LONE_TREES_PER_THOUSAND_TILES * m["width"] * m["height"] / 1000)
    open_tiles = sorted(ground - keep)
    rng.shuffle(open_tiles)
    for (x, y) in open_tiles:
        if lone >= want_lone:
            break
        if fits(x, y, 3.0):
            loose += 1
            lone += 1
            plant(f"woods_loose_{loose}", [(x, y)])
    left = len(far_from_trees(m, t))
    n_trees = sum(1 for n in m["nodes"] if n["kind"] == "woods")
    return (f"{loose_rocks} loose boulders, {n_trees} trees, woods over {100 * len(covered & ground) / len(ground):.0f}% of the open ground "
            f"({dense} dense clusters, {loose - lone} small clusters, {lone} lone trees), {left} open tiles with no tree within {NEAR:g} tiles")
