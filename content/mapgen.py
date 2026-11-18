"""Make a Hollowtide map from a seed: content/maps/gen-<seed>.json plus its picture docs/map/gen-<seed>.png.

Usage: python3 -I -B mapgen.py <seed> [<seed> ...] [knobs]

Knobs (all optional; leave them out and a seed gives the same map it always gave):
  --barrier NEAR FAR        how far out the two barriers stand, tiles (default 21 26, allowed 20 to 30)
  --forest-share S          share of barrier stretches that are dense forest rather than rock, 0 to 1 (default about a third)
  --plateaus FEWEST MOST    how many plateaus (default 1 2, allowed 0 to 3)
  --plateau-size SMALL BIG  plateau radius, tiles (default 3.5 4.75, allowed 2.5 to 6)
  --lake any|east|west      which rift's side the lake sits on (default any)
  --trees SHARE             share of the open ground under trees, 0 to 0.6 (default 0.33; content/clusters.py)
  --name STEM               file name, {seed} replaced (default gen-{seed}); give knobbed maps their own name
Example: python3 -I -B mapgen.py 7 8 --forest-share 1 --plateaus 3 3 --lake west --name forest-{seed}

The same seed always gives the same map. How a map is built:
1. Two rifts on opposite sides of the keep (the Hearthfire at the centre), far apart.
2. Between the keep and each rift, a barrier runs from map edge to map edge: stretches of mountain (solid rock) and dense
   forest (a solid wall of trees, not the cuttable "woods" nodes), with one gap. The gap faces its rift, at least 15 tiles
   from the keep. So each rift's road to the keep goes through exactly one gap: two lanes to defend, not a circle.
3. One or two plateaus (high ground) in the middle: a cliff all round except at their ramps. A rich node sits on top.
4. One lake between the keep and one of the rifts. It freezes in winter, so that rift gets a shortcut over the ice.
5. Nodes: wood comes as odd shaped clusters of 7 to 9 touching trees, one node per tree on its own tile, with a camp spot on the edge facing the fire (content/groves.py). The start light (10 tiles) holds four woods (the last two added after everything else), stone, iron, coal and copper; more of each a little further out; rich (2x)
   nodes near the gaps and on the plateaus; copper and silver far away. Two ruins.

Every length here is in tiles and every map says "lengthsIn": "tiles". Nodes, rifts and ruins stand on tile centres.
Every map is proved before it is written, with a walk tile by tile (content/terrain.py): each rift reaches the keep in
summer and in winter, plugging a rift's gap cuts that rift off, every node and ruin can be reached on foot, and nothing
sits inside rock, forest, water or a cliff. A seed that fails is retried with the next try of the same seed; the try
number is printed.
"""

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
W, H = 100, 70
KEEP = (0.0, 0.0)
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def load_module(path, name):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


terrain = load_module(os.path.join(HERE, "terrain.py"), "terrain")
groves = load_module(os.path.join(HERE, "groves.py"), "groves")
clusters = load_module(os.path.join(HERE, "clusters.py"), "clusters")
tree_kinds = load_module(os.path.join(HERE, "tree_kinds.py"), "tree_kinds")
KEPT_TRIES = {2: 12, 3: 25, 4: 13, 5: 2}  # where these seeds landed before the clusters, so each keeps its terrain
FILLER = ("_wood_", "_loose_")  # ids of the woods clusters.py adds to fill the map


def r2(v):
    return round(v, 2)


def blob(rng, cx, cy, radius, n):
    """An irregular round polygon."""
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n + rng.uniform(-0.15, 0.15)
        r = radius * rng.uniform(0.8, 1.12)
        pts.append([r2(cx + r * math.cos(a)), r2(cy + r * math.sin(a))])
    return pts


ORE_LASTS = 1.5   # every ore node holds this much more than its listed amount (DESIGN.md "Raw and refined")
DEFAULT_KNOBS = {"barrier": (21, 26), "forest_share": None, "plateaus": (1, 2), "plateau_size": (3.5, 4.75), "lake": "any", "trees": 0.33}


class Fail(Exception):
    pass


def make(seed, attempt, knobs=None):
    k_ = knobs or DEFAULT_KNOBS
    rng = random.Random(f"{seed}:{attempt}")
    hw, hh = W / 2, H / 2

    # 1. Rifts: one west-ish, one east-ish, each a little off the middle line.
    a0 = math.radians(rng.uniform(-28, 28))
    a1 = math.pi + a0 + math.radians(rng.uniform(-22, 22))
    rifts = []
    for k, a in enumerate((a0, a1)):
        ux, uy = math.cos(a), math.sin(a)
        t = min((hw - 5) / abs(ux) if ux else 1e9, (hh - 5) / abs(uy) if uy else 1e9)
        rifts.append({"id": "rift_east" if ux > 0 else "rift_west",
                      "pos": list(terrain.on_tile(ux * t, uy * t)), "u": (ux, uy), "dist": t})

    # 2. Barriers.
    mountains, forest, gaps, barrier_lines = [], [], [], []
    for k, rift in enumerate(rifts):
        ux, uy = rift["u"]
        vx, vy = -uy, ux
        d = rng.uniform(*k_["barrier"])
        if rift["dist"] < d + 9:
            raise Fail("rift too close to its barrier")
        phase, amp, wl = rng.uniform(0, 6.3), rng.uniform(0.75, 1.75), rng.uniform(12.5, 22.5)

        def centre(t, ux=ux, uy=uy, vx=vx, vy=vy, d=d, amp=amp, phase=phase, wl=wl):
            off = d + amp * math.sin(phase + 2 * math.pi * t / wl)
            return KEEP[0] + off * ux + t * vx, KEEP[1] + off * uy + t * vy

        # Range of t that stays on the map (plus 2 tiles past the edge, so nothing walks round the ends).
        ts = [t / 2 for t in range(-260, 261) if abs(centre(t / 2)[0]) <= hw + 2 and abs(centre(t / 2)[1]) <= hh + 2]
        t_lo, t_hi = min(ts), max(ts)
        tg = rng.uniform(-5, 5)
        gw = rng.uniform(4.5, 6.5)
        gx, gy = centre(tg)
        if math.hypot(gx, gy) < 15:
            raise Fail("gap too close")
        gaps.append({"rift": rift["id"], "pos": (gx, gy), "width": gw, "u": (ux, uy), "t": tg, "centre": centre})
        barrier_lines.append((ux, uy, d, amp))
        for lo, hi in ((t_lo, tg - gw / 2), (tg + gw / 2, t_hi)):
            # Split each side into 1 to 3 stretches, each mountain or forest.
            n = rng.randint(1, 3)
            cuts = sorted(rng.uniform(lo, hi) for _ in range(n - 1))
            edges = [lo] + cuts + [hi]
            for s in range(n):
                a, b = edges[s], edges[s + 1]
                if k_["forest_share"] is None:  # the default, about a third forest (kept as it was so old seeds give the same map)
                    kind = rng.choice(["mountain", "mountain", "forest"])
                else:
                    kind = "forest" if rng.random() < k_["forest_share"] else "mountain"
                half = 1.75 if kind == "mountain" else 2.5
                # Overlap the next stretch by 1 tile so no crack opens between them; never into the gap.
                a2 = a - (1 if s > 0 else 0)
                b2 = b + (1 if s < n - 1 else 0)
                steps = max(2, int((b2 - a2) / 2.5) + 1)
                line = [a2 + (b2 - a2) * i / steps for i in range(steps + 1)]
                left = [centre(t) for t in line]
                poly = [[r2(x + half * ux + rng.uniform(-0.4, 0.4) * ux), r2(y + half * uy + rng.uniform(-0.4, 0.4) * uy)] for x, y in left]
                poly += [[r2(x - half * ux), r2(y - half * uy)] for x, y in reversed(left)]
                entry = {"id": f"{kind}_{k}_{len(mountains) + len(forest)}", "polygon": poly}
                if kind == "mountain":
                    entry["passable"] = False
                    mountains.append(entry)
                else:
                    forest.append(entry)

    def region(p):
        """middle, or outer_<k> beyond barrier k, or edge when close to a barrier."""
        for k, (ux, uy, d, amp) in enumerate(barrier_lines):
            s = p[0] * ux + p[1] * uy
            if s > d + amp + 4:
                return f"outer_{k}"
            if s > d - amp - 4.5:
                return "edge"
        return "middle"

    solid = [m["polygon"] for m in mountains] + [f["polygon"] for f in forest]

    # 3. Plateaus, to the sides (away from the rift lines).
    plateaus = []
    placed = []  # (x, y, radius) of everything round placed so far, to keep things apart

    def free(x, y, r, gap=1.5):
        if abs(x) > hw - r - 1 or abs(y) > hh - r - 1:
            return False
        for (px, py, pr) in placed:
            if math.hypot(x - px, y - py) < r + pr + gap:
                return False
        return True

    for i in range(rng.randint(*k_["plateaus"])):
        for _ in range(200):
            side = rng.choice([1, -1])
            ux, uy = rifts[0]["u"]
            ang = math.atan2(uy, ux) + side * math.radians(90 + rng.uniform(-35, 35))
            dist = rng.uniform(13.5, 20)
            x, y = dist * math.cos(ang), dist * math.sin(ang)
            r = rng.uniform(*k_["plateau_size"])
            if region((x, y)) == "middle" and free(x, y, r + 0.5) and math.hypot(x, y) - r > 10.5:
                break
        else:
            raise Fail("no room for a plateau")
        poly = blob(rng, x, y, r, 8)
        # Ramps: the middle 2.25 tiles of an edge; the first on the edge nearest the keep, maybe a second far round.
        edges = [(poly[j], poly[(j + 1) % len(poly)]) for j in range(len(poly))]
        edges = [e for e in edges if math.dist(e[0], e[1]) >= 2.75]
        if not edges:
            raise Fail("plateau edges too short")
        edges.sort(key=lambda e: math.hypot((e[0][0] + e[1][0]) / 2, (e[0][1] + e[1][1]) / 2))
        chosen = [edges[0]] + ([edges[-1]] if rng.random() < 0.5 and len(edges) > 2 else [])
        ramps = []
        for a, b in chosen:
            L = math.dist(a, b)
            mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
            dx, dy = (b[0] - a[0]) / L, (b[1] - a[1]) / L
            ramps.append([[r2(mx - 1.125 * dx), r2(my - 1.125 * dy)], [r2(mx + 1.125 * dx), r2(my + 1.125 * dy)]])
        plateaus.append({"id": f"plateau_{i}", "polygon": poly, "ramps": ramps, "centre": (x, y), "r": r})
        placed.append((x, y, r + 0.5))

    # 4. The lake, between the keep and one rift, off the straight line so the summer road bends round it.
    lake_rift = rng.randrange(2)  # always drawn, so a fixed side leaves the rest of the map as it was
    if k_["lake"] != "any":
        lake_rift = [r["id"] for r in rifts].index("rift_" + k_["lake"])
    ux, uy = rifts[lake_rift]["u"]
    for _ in range(200):
        along = rng.uniform(14, 17)
        if k_["barrier"] != DEFAULT_KNOBS["barrier"]:  # keep the lake in step with a nearer or further barrier
            along *= sum(k_["barrier"]) / sum(DEFAULT_KNOBS["barrier"])
        side = rng.uniform(2.5, 5) * rng.choice([1, -1])
        x, y = along * ux - side * uy, along * uy + side * ux
        r = rng.uniform(3, 4.5)
        lake = blob(rng, x, y, r, 11)
        # The whole lake stays in the middle, clear of the barrier and its gap.
        if all(region(p) == "middle" for p in lake) and free(x, y, r) and math.hypot(x, y) - r > 10:
            break
    else:
        raise Fail("no room for the lake")
    water = [{"id": "lake", "freezes": True, "polygon": lake}]
    placed.append((x, y, r))

    # The monsters' roads, summer and winter, worked out now (nodes do not block walkers), so the near and mid nodes
    # can be kept off them while they are placed.
    shape = {"width": W, "height": H, "mountains": mountains, "forest": forest, "water": water,
             "plateaus": [{"id": p["id"], "polygon": p["polygon"], "ramps": p["ramps"]} for p in plateaus]}
    walk = terrain.Terrain(shape)
    road_cells = []
    for season in ("summer", "winter"):
        seen = walk.flood((0, 0), season)
        for rift in rifts:
            if not walk.reaches(seen, rift["pos"]):
                raise Fail(f"{rift['id']} cannot reach the keep in {season}")
            road_cells += [c for c in walk.path(seen, rift["pos"]) if math.hypot(c[0], c[1]) >= 3]

    def on_road(x, y, radius):
        return any((c[0] - x) ** 2 + (c[1] - y) ** 2 < (radius + 2) ** 2 for c in road_cells)

    # 5. Nodes.
    nodes = []
    counter = {}

    def cluster(gid, x, y, n, purity, g):
        """A grove growing away from the fire, or the nearest way round that keeps its trees off rock, water and the roads."""
        fan = groves.away(x, y, (0, 0)) + g.uniform(-0.6, 0.6)
        shapes = [groves.nodes(gid, x, y, n, groves.TREE_WOOD, purity, turn=fan + a) for a in (0, 0.8, -0.8, 1.6, -1.6, 2.4, -2.4, 3.14)]
        for trees in shapes:
            if not any(on_road(*t["pos"], 0.5) or any(terrain.inside(p, *t["pos"]) for p in solid) for t in trees):
                return trees
        return shapes[0]

    def add_node(kind, x, y, radius, amount, purity, tag):
        if kind != "woods":
            amount = int(math.ceil(amount * ORE_LASTS))   # stone and ore last 1.5 times longer (8 Nov night)
        counter[kind] = counter.get(kind, 0) + 1
        if kind == "woods":
            # A cluster of 7 to 9 touching trees (Yassine, 6 Nov, build 8), with a camp spot on its edge facing the fire. Each
            # tree holds a full 40 wood that grows back. Its own random stream, so a grove never moves anything placed after it.
            g = random.Random(f"{seed}:{attempt}:grove:{tag}:{counter[kind]}")
            nodes.extend(cluster(f"woods_{tag}_{counter[kind]}", x, y, g.randint(7, groves.CAMP_TREES), purity, g))
            placed.append((x, y, groves.GROVE_R))
            return
        if kind == "quarry":
            # A rock group (Yassine, 2026-11-04): one boulder in the middle for the mine, 3 on a ring, each a full
            # 60 stone that grows back; its own random stream for the turn, like the groves.
            g = random.Random(f"{seed}:{attempt}:rocks:{tag}:{counter[kind]}")
            nodes.extend(groves.rock_nodes(f"quarry_{tag}_{counter[kind]}", x, y, groves.ROCK_STONE, purity,
                                           turn=g.uniform(0, 2 * math.pi)))
            placed.append((x, y, groves.ROCK_GROUP_R))
            return
        nodes.append({"id": f"{kind}_{tag}_{counter[kind]}", "kind": kind, "pos": list(terrain.on_tile(x, y)), "radius": radius,
                      "amount": amount, "purity": purity})
        placed.append((x, y, radius))

    def place(kind, radius, amount, purity, tag, dmin, dmax, want="middle", near=None, near_r=None, stream=None, gap=1.5):
        stream = stream or rng
        if kind == "woods":
            radius = groves.GROVE_R
        if kind == "quarry":
            radius = groves.ROCK_GROUP_R
        for _ in range(600):
            if near is not None:
                a = stream.uniform(0, 2 * math.pi)
                rr = stream.uniform(near_r[0], near_r[1])
                x, y = near[0] + rr * math.cos(a), near[1] + rr * math.sin(a)
            else:
                a = stream.uniform(0, 2 * math.pi)
                rr = stream.uniform(dmin, dmax)
                x, y = rr * math.cos(a), rr * math.sin(a)
            if not dmin <= math.hypot(x, y) <= dmax:
                continue
            if want is not None and region((x, y)) != want:
                continue
            if want is None and region((x, y)) == "edge":
                continue
            if not free(x, y, radius, gap):
                continue
            if tag in ("near", "mid") and on_road(x, y, radius):
                continue
            if any(terrain.inside(p, x, y) for p in solid):
                continue
            if any(terrain.inside(p["polygon"], x, y) or math.hypot(x - p["centre"][0], y - p["centre"][1]) < p["r"] + radius + 1 for p in plateaus):
                continue
            add_node(kind, x, y, radius, amount, purity, tag)
            return
        raise Fail(f"no room for {kind} ({tag})")

    placed.append((0, 0, 2))  # the keep itself
    # Start light: everything ends inside the 10 tile light.
    place("woods", 1.75, 450, 1.0, "near", 4.5, 7.75)
    place("woods", 1.75, 450, 1.0, "near", 4.5, 7.75)
    place("quarry", 1.25, 400, 1.0, "near", 4, 8.5)
    place("iron", 1.25, 400, 1.0, "near", 4, 8.5)
    place("coal", 1.25, 400, 1.0, "near", 4, 8.5)
    place("copper", 1.25, 300, 1.0, "near", 4, 8.5)   # lapis until 17 Nov, when the frost tower went: copper feeds the lightning tower
    # A little further.
    place("woods", 1.75, 300, 0.5, "mid", 10, 16)
    place("woods", 2.0, 450, 1.0, "mid", 11, 18)
    place("quarry", 1.25, 300, 0.5, "mid", 10, 17)
    place("iron", 1.25, 500, 1.0, "mid", 12, 19)
    # Rich nodes: one near each gap (on the keep side of one, just outside the other), one on each plateau.
    kinds = rng.sample(["coal", "iron", "quarry", "woods"], 2)
    outside = rng.randrange(2)
    for k, gap in enumerate(gaps):
        gx, gy = gap["pos"]
        ux, uy = gap["u"]
        sgn = 1 if k == outside else -1
        cx, cy = gx + sgn * 5.5 * ux, gy + sgn * 5.5 * uy
        kind = kinds[k]
        radius = 2.0 if kind == "woods" else groves.ROCK_GROUP_R if kind == "quarry" else 1.5
        want = f"outer_{k}" if k == outside else "middle"
        place(kind, radius, 600 if kind != "iron" else 800, 2.0, "pass", 15, 60, want=want, near=(cx, cy), near_r=(0, 2.5))
    for p in plateaus:
        kind = rng.choice(["copper", "quarry", "iron", "woods", "coal"])
        radius = groves.GROVE_R if kind == "woods" else groves.ROCK_GROUP_R if kind == "quarry" else 1.25
        cx, cy = p["centre"]
        # On the plateau: drop the plateau's own spacing for this one.
        placed.remove((cx, cy, p["r"] + 0.5))
        for _ in range(300):
            a = rng.uniform(0, 2 * math.pi)
            rr = rng.uniform(0, p["r"] * 0.35)
            x, y = cx + rr * math.cos(a), cy + rr * math.sin(a)
            if terrain.inside(p["polygon"], x, y) and free(x, y, radius, gap=0.5):
                break
        else:
            raise Fail("no room on the plateau")
        add_node(kind, x, y, radius, 600, 2.0, "high")
        placed.append((cx, cy, p["r"] + 0.5))
    # Far: copper and silver.
    place("copper", 1.25, 500, 1.0, "far", 22.5, 37.5)
    place("copper", 1.25, 400, 0.5, "far", 22.5, 37.5, want=None)
    place("silver", 1.25, 300, 2.0, "far", 24, 40, want=None)
    place("silver", 1.25, 300, 1.0, "far", 24, 40)
    # A last woods out by the edge of the middle, for the push outward.
    place("woods", 2.25, 600, 2.0, "far", 20, 30)

    # Nodes that landed in the outer strips must not sit on the rift's doorstep.
    for n in nodes:
        for rift in rifts:
            if math.dist(n["pos"], rift["pos"]) < 7.5:
                raise Fail("node on a rift")

    # Ruins.
    ruins = []
    rewards = [{"wood": 50}, {"stone": 30, "wood": 10}]  # wood, not arrows: arrow towers eat wood (2026-11-04)
    for i in range(2):
        for _ in range(400):
            a = rng.uniform(0, 2 * math.pi)
            rr = rng.uniform(19, 29)
            x, y = rr * math.cos(a), rr * math.sin(a)
            if region((x, y)) == "middle" and free(x, y, 1.5) and not any(terrain.inside(p, x, y) for p in solid):
                break
        else:
            raise Fail("no room for a ruin")
        ruins.append({"id": f"ruin_{i}", "pos": list(terrain.on_tile(x, y)), "reward": rewards[i]})
        placed.append((x, y, 1.5))

    m = {
        "lengthsIn": "tiles",
        "name": f"Generated {seed}",
        "width": W, "height": H, "origin": "centre",
        "hearthfire": {"pos": [0, 0]},
        "startRevealRadius": 10,
        "startPile": {"wood": 40},
        "riftsAlwaysVisible": False,
        "nodes": nodes,
        "water": water,
        "mountains": mountains,
        "forest": forest,
        "plateaus": [{"id": p["id"], "polygon": p["polygon"], "ramps": p["ramps"]} for p in plateaus],
        "rifts": [{"id": r["id"], "pos": r["pos"]} for r in rifts],
        "ruins": ruins,
    }
    # A wooded map (2026-11-04): dense clusters over a share of the open ground, loose groves so a tree is always near,
    # clearings round the fire, the rifts, the roads and the way to every resource (content/clusters.py).
    # Their own random stream, so everything above stays as it was for a seed.
    m["trees_summary"] = clusters.add(m, random.Random(f"{seed}:{attempt}:trees"), terrain, groves, share=k_["trees"], say=lambda s: None)
    far = clusters.far_from_trees(m, terrain.Terrain(m))
    if far:
        raise Fail(f"{len(far)} open tiles with no tree within {clusters.NEAR:g} tiles")

    roads = prove(m, gaps)

    def more_wood(stream):
        """A grove in the start light: the near band first, then out to the light's edge; 9 trees first, then 7. False if none fits."""
        for dmax, size in ((7.75, groves.CAMP_TREES), (9.5, groves.CAMP_TREES), (7.75, 7), (9.5, 7)):
            for _ in range(400):
                a, rr = stream.uniform(0, 2 * math.pi), stream.uniform(4.5, dmax)
                x, y = rr * math.cos(a), rr * math.sin(a)
                if region((x, y)) != "middle" or on_road(x, y, groves.GROVE_R) or any(terrain.inside(p, x, y) for p in solid):
                    continue
                trees = cluster(f"woods_near_{counter['woods'] + 1}", x, y, size, 1.0, stream)
                if groves.stands_clear(trees, nodes):
                    counter["woods"] += 1
                    nodes.extend(trees)
                    return True
        return False

    # Two more woods in the start light (Yassine, 6 Nov, build 7). After everything else and on their own random stream, and
    # never the cause of a new try, so a seed's map stays as it was with two groves added.
    light = random.Random(f"{seed}:{attempt}:light")
    settled = len(nodes)
    for _ in range(20):
        del nodes[settled:]
        if more_wood(light) and more_wood(light):
            try:
                return m, prove(m, gaps)
            except Fail:
                pass
    print(f"seed {seed}: try {attempt} found room for no more wood in the start light")
    del nodes[settled:]
    return m, roads


def prove(m, gaps):
    """Walk the map; raise Fail on any broken rule. Returns the summer and winter roads for the picture."""
    t = terrain.Terrain(m)
    roads = {}
    for season in ("summer", "winter"):
        seen = t.flood((0, 0), season)
        for r in m["rifts"]:
            if not t.reaches(seen, r["pos"]):
                raise Fail(f"{r['id']} cannot reach the keep in {season}")
            cells = t.path(seen, r["pos"])
            roads[(r["id"], season)] = terrain.simplify(cells[::-1])
            # Fairness: the near and mid nodes (the ones a player builds on first) stay off the monsters' road, with room
            # for a belt beside them. A woods on the road puts the first wood belt along the lane: seen on gen-3 and gen-5
            # (old layout), where the bot lost ring 0 every seed. The rich pass nodes are on the road on purpose.
            for n in m["nodes"]:
                if "_near_" not in n["id"] and "_mid_" not in n["id"]:
                    continue
                for c in cells:
                    if math.hypot(c[0], c[1]) < 3:
                        continue
                    if math.dist(c, n["pos"]) < n["radius"] + 2:
                        raise Fail(f"node {n['id']} sits on the {season} road from {r['id']}")
        if season == "summer":
            # A tree inside a dense cluster counts as reached when any tree of its cluster is (cut in from the edge).
            reached = {n["id"] for n in m["nodes"] if t.reaches(seen, n["pos"], slack=n["radius"] + 0.75)}
            group_ok = {re.sub(r"_\d+$", "", i) for i in reached}
            for n in m["nodes"]:
                if n["kind"] == "woods" and any(k in n["id"] for k in FILLER):
                    continue  # the woods that fill the map may stand behind other woods: cut your way in
                if n["id"] not in reached and not (n["kind"] == "woods" and re.sub(r"_\d+$", "", n["id"]) in group_ok):
                    raise Fail(f"node {n['id']} cannot be reached")
            for r in m["ruins"]:
                if not t.reaches(seen, r["pos"]):
                    raise Fail(f"ruin {r['id']} cannot be reached")
    # Plug each gap: that rift is cut off, the other still comes.
    for gap in gaps:
        cx = gap["centre"]
        ux, uy = gap["u"]
        vx, vy = -uy, ux
        a, b = gap["t"] - gap["width"] / 2 - 1.25, gap["t"] + gap["width"] / 2 + 1.25
        (ax, ay), (bx, by) = cx(a), cx(b)
        plug = [[ax - 3 * ux, ay - 3 * uy], [bx - 3 * ux, by - 3 * uy], [bx + 3 * ux, by + 3 * uy], [ax + 3 * ux, ay + 3 * uy]]
        cells = terrain.cells_in(plug, t.hw, t.hh)
        for season in ("summer", "winter"):
            seen = t.flood((0, 0), season, extra=cells)
            for r in m["rifts"]:
                got = t.reaches(seen, r["pos"])
                if r["id"] == gap["rift"] and got:
                    raise Fail(f"{r['id']} has a second way in ({season})")
                if r["id"] != gap["rift"] and not got:
                    raise Fail(f"plugging {gap['rift']}'s gap also cut off {r['id']}")
    for gap in gaps:
        if math.hypot(*gap["pos"]) < 15:
            raise Fail("gap closer than 15 tiles")
    return roads


def draw(m, roads, stem):
    dm = load_module(os.path.join(REPO, "docs", "map", "draw_map.py"), "draw_map")
    svg = os.path.join(REPO, "docs", "map", f"{stem}.svg")
    png = os.path.join(REPO, "docs", "map", f"{stem}.png")
    with open(svg, "w") as f:
        f.write(dm.draw(m, roads=roads))
    per_tile = dm.SCALE / (2 if m.get("tileMetres") == 1 else 1)  # draw_map halves it for a map in one metre tiles
    width = int(m["width"] * per_tile + dm.LEGEND_W)
    height = int(m["height"] * per_tile)
    subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--window-size={width},{height}",
                    f"--screenshot={png}", "file://" + svg], check=True, capture_output=True)
    return png


def parse(argv):
    import argparse
    ap = argparse.ArgumentParser(description="Make Hollowtide maps from seeds. With no options, the default knobs below.")
    ap.add_argument("seeds", nargs="+", type=int, help="one map per seed")
    ap.add_argument("--barrier", nargs=2, type=float, metavar=("NEAR", "FAR"), default=[21, 26],
                    help="how far from the keep each barrier stands, in tiles, picked between NEAR and FAR (default 21 26; 20 to 30 allowed)")
    ap.add_argument("--forest-share", type=float, default=None,
                    help="share of the barrier stretches that are dense forest instead of rock, 0 to 1 (default about a third)")
    ap.add_argument("--plateaus", nargs=2, type=int, metavar=("FEWEST", "MOST"), default=[1, 2],
                    help="how many plateaus, between FEWEST and MOST (default 1 2; 0 to 3 allowed)")
    ap.add_argument("--plateau-size", nargs=2, type=float, metavar=("SMALL", "BIG"), default=[3.5, 4.75],
                    help="plateau radius in tiles, between SMALL and BIG (default 3.5 4.75; 2.5 to 6 allowed)")
    ap.add_argument("--lake", choices=["any", "east", "west"], default="any",
                    help="which rift's side the lake sits on (default any)")
    ap.add_argument("--trees", type=float, default=0.33,
                    help="share of the open ground under trees, 0 to 0.6 (default 0.33); higher is a thicker wood")
    ap.add_argument("--name", default="gen-{seed}",
                    help="file name for the map and its picture, {seed} is replaced (default gen-{seed}); use another name when knobs change, so a picked map is never overwritten")
    a = ap.parse_args(argv)
    if not (20 <= a.barrier[0] <= a.barrier[1] <= 30):
        ap.error("--barrier must be between 20 and 30, NEAR first")
    if a.forest_share is not None and not 0 <= a.forest_share <= 1:
        ap.error("--forest-share must be between 0 and 1")
    if not (0 <= a.plateaus[0] <= a.plateaus[1] <= 3):
        ap.error("--plateaus must be between 0 and 3, FEWEST first")
    if not (2.5 <= a.plateau_size[0] <= a.plateau_size[1] <= 6):
        ap.error("--plateau-size must be between 2.5 and 6, SMALL first")
    if not 0 <= a.trees <= 0.6:
        ap.error("--trees must be between 0 and 0.6")
    knobs = {"barrier": tuple(a.barrier), "forest_share": a.forest_share, "plateaus": tuple(a.plateaus),
             "plateau_size": tuple(a.plateau_size), "lake": a.lake, "trees": a.trees}
    return a.seeds, knobs, a.name


def main():
    seeds, knobs, name = parse(sys.argv[1:])
    for seed in seeds:
        why = {}
        for attempt in range(KEPT_TRIES.get(seed, 0), 60):
            try:
                m, roads = make(seed, attempt, knobs)
                break
            except Fail as e:
                why[str(e)] = why.get(str(e), 0) + 1
        else:
            sys.exit(f"seed {seed}: no good map in 60 tries: {why}")
        stem = name.replace("{seed}", str(seed))
        trees = m.pop("trees_summary")
        m = load_module(os.path.join(HERE, "halve_grid.py"), "halve_grid").grow(m)  # written in one metre tiles (8 Nov)
        roads = {k: [(x * 2, y * 2) for x, y in v] for k, v in roads.items()}
        trees += "; " + load_module(os.path.join(HERE, "detail.py"), "detail").add(m)   # map detail (10 Nov)
        path = os.path.join(HERE, "maps", f"{stem}.json")
        with open(path, "w") as f:
            f.write(dump(m))
        png = draw(m, roads, stem)
        print(f"seed {seed}: try {attempt}, {len(m['nodes'])} nodes, {len(m['mountains'])} mountain and {len(m['forest'])} forest stretches, "
              f"{len(m['plateaus'])} plateau(s), {trees}; wrote {path} and {png}")


def dump(m):
    """JSON with one line per node, polygon or ruin, so a diff stays readable. Every woods node gets its tree kind first
    (tree_kinds.py, 18 Nov: leafy or pine)."""
    tree_kinds.mark(m)
    out = ["{"]
    keys = list(m)
    for i, k in enumerate(keys):
        v = m[k]
        comma = "," if i < len(keys) - 1 else ""
        if isinstance(v, list) and v and isinstance(v[0], dict):
            out.append(f'  "{k}": [')
            for j, item in enumerate(v):
                out.append("    " + json.dumps(item) + ("," if j < len(v) - 1 else ""))
            out.append("  ]" + comma)
        else:
            out.append(f'  "{k}": {json.dumps(v)}{comma}')
    out.append("}")
    return "\n".join(out) + "\n"


if __name__ == "__main__":
    main()
