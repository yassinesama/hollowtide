#!/usr/bin/env python3
"""The abbey's decoration (16 Nov, design's brief from docs/map/jam-sketches/4-free-choice): props for content/maps/abbey.json.

Everything stands on the cliff tops round the play space, never on ground he can build on, a road or a rift: the map's impassable
"cliffs" polygon is the outer frame with the play space cut out of it, and every piece goes inside it, a few metres from its inner
edge so it is seen from play height. The pieces are KayKit models (CC0) the game keeps in Resources/Decor, drawn by World's prop layer
as "decor_<file>" kinds (one instanced batch per mesh, nothing created in play):
  - north, behind the clearing: a ruined cathedral front, arched walls and pillars facing the fire, a halloween gate in the middle;
  - all round: autumn red and orange pines with a few dead trees, thicker towards the corners.
The existing props stay as they are; the new kinds are appended to props.kinds, so the old items keep their kind numbers.

Usage: python3 -I unity/tools/abbey_decor.py <abbey.json> <out.json> [seed] [--decor]
Writes <out.json>: the whole map with the new props, or with --decor content's own decoration file (content/decor/abbey.json:
{"kinds": [...], "items": [...]}, kind numbers from 0, which hand_maps.py appends after the generated props on every build).
"""
import json
import math
import random
import sys

DECOR = ["decor_tree_pine_orange_large", "decor_tree_pine_orange_medium", "decor_tree_pine_orange_small", "decor_tree_dead_large",
         "decor_wall_arched", "decor_wall_archedwindow_open", "decor_pillar", "decor_arch_gate", "decor_saint",
         "decor_bone_arrow_tower", "decor_bone_catapult", "decor_bone_flame_tower"]


def inside(p, poly):
    x, y = p
    c = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            c = not c
        j = i
    return c


def seg_dist(p, a, b):
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    t = 0 if dx == dy == 0 else max(0, min(1, ((p[0] - ax) * dx + (p[1] - ay) * dy) / (dx * dx + dy * dy)))
    return math.hypot(p[0] - ax - t * dx, p[1] - ay - t * dy)


def main(src, out, seed=7, decor_file=False):
    m = json.load(open(src))
    if decor_file:
        # The map's own props without any decoration already in it: the kind numbers below then count from 0 in DECOR's order.
        m["props"] = {"kinds": [], "items": []}
    rng = random.Random(seed)
    cliffs = next(mt for mt in m["mountains"] if not mt.get("passable", True))
    poly = cliffs["polygon"]
    # The inner edge: the play space's outline, from the first corner back on the frame's left side (x = -46) round to the start.
    start = next(i for i, p in enumerate(poly) if i > 0 and p[0] == poly[0][0] and p[1] < poly[0][1] and i > 4)
    inner = [(poly[i], poly[(i + 1) % len(poly)]) for i in range(start, len(poly))]
    edge = lambda p: min(seg_dist(p, a, b) for a, b in inner)
    hx, hy = m["hearthfire"]["pos"]
    w, h = m["width"], m["height"]
    kinds = m["props"]["kinds"]
    base = len(kinds)
    for k in DECOR:
        if k not in kinds:
            kinds.append(k)
    K = {k: kinds.index(k) for k in DECOR}
    items = []
    taken = []

    def free(p, r):
        return all(math.hypot(p[0] - q[0], p[1] - q[1]) >= r + qr for q, qr in taken)

    def face(p):
        return math.degrees(math.atan2(hx - p[0], hy - p[1]))

    # The cathedral, north: the inner edge's northernmost stretch, a row of arched walls about 4 m inside it, facing the fire.
    # 16 Nov, design after the first pictures: 2 m nearer the edge than at first (its lower half hid behind the cliff's front rocks)
    # and about 1.4 times bigger, the walls 5.6 m apart to match.
    CATH = 1.4
    # The cliff's edge straight north of the fire, found on the map (shift-content, 16 Nov: a fixed y would drop the cathedral the day
    # the clearing grows north).
    north_edge = next((hy + d * 0.25 for d in range(0, 400) if inside((hx, hy + d * 0.25), poly)), 21.0)
    north = [(xx, north_edge + 2.5) for xx in range(-14, 17, 5)]
    placed_n = 0
    for i, p in enumerate(north):
        if not inside(p, poly) or edge(p) < 1.0:
            continue
        kind = "decor_wall_archedwindow_open" if i % 3 == 1 else "decor_wall_arched"
        items.append([K[kind], round(p[0], 2), round(p[1], 2), round(face(p), 1), CATH])
        taken.append((p, 2.2 * CATH))
        placed_n += 1
        if i % 2 == 0:
            q = (p[0] + 2.5, p[1] + 0.3)
            if inside(q, poly):
                items.append([K["decor_pillar"], round(q[0], 2), round(q[1], 2), 0.0, CATH])
                taken.append((q, 0.6))
    gate = (1.0, north_edge + 6.0)
    if inside(gate, poly):
        items.append([K["decor_arch_gate"], gate[0], gate[1], round(face(gate), 1), 1.6 * CATH])
        taken.append((gate, 2.0))

    # The saint (the sketch's colossal stone saint, south west): the cliff spot nearest (-30, -30) 3 to 7 m in from the edge,
    # facing the fire; the game draws it 9 m tall.
    best, bd = None, 1e9
    for gx in range(-46, 0):
        for gy in range(-50, 0):
            p = (gx + 0.5, gy + 0.5)
            if not inside(p, poly):
                continue
            d = edge(p)
            if d < 3 or d > 7:
                continue
            dist = math.hypot(p[0] + 30, p[1] + 30)
            if dist < bd:
                best, bd = p, dist
    if best:
        items.append([K["decor_saint"], best[0], best[1], round(face(best), 1), 1.0])
        taken.append((best, 3.0))

    # The bone turrets (16 Nov, shift-feel's models, art only for a first look; the enemy's own towers that guard a rift): at each
    # rift the three stand 6 m out in front of its mouth, across the road from each other and a little back, facing the fire.
    turrets = 0
    for rift in m["rifts"]:
        rx, ry = rift["pos"]
        tx, ty = hx - rx, hy - ry
        n = math.hypot(tx, ty) or 1
        fx, fy = tx / n, ty / n          # toward the fire
        sx, sy = -fy, fx                 # across
        for kind, along, side in [("decor_bone_arrow_tower", 6.0, -5.0), ("decor_bone_flame_tower", 6.0, 5.0), ("decor_bone_catapult", 2.5, 8.0)]:
            p = (rx + fx * along + sx * side, ry + fy * along + sy * side)
            items.append([K[kind], round(p[0], 2), round(p[1], 2), round(face(p), 1), 1.0])
            taken.append((p, 1.8))
            turrets += 1

    # The trees: a band 1.5 to 8 m inside the cliffs, all round, a try every few metres, more at the corners.
    trees = 0
    for _ in range(6000):
        p = (rng.uniform(-w / 2 + 1, w / 2 - 1), rng.uniform(-h / 2 + 1, h / 2 - 1))
        if not inside(p, poly):
            continue
        d = edge(p)
        # 16 Nov, design after the second pictures: the first 1 to 4 m from the edge, where the cliff's rocks are lower (deeper in,
        # the 4 to 5 m boulders hid them).
        if d < 1.0 or d > 4:
            continue
        corner = min(math.hypot(p[0] - cx, p[1] - cy) for cx, cy in [(-46, 50), (46, 50), (46, -50), (-46, -50)])
        if rng.random() > (0.45 if corner > 25 else 0.8):   # a narrower band: tried more often to keep about 100
            continue
        r = rng.uniform(1.4, 2.2)
        if not free(p, r):
            continue
        roll = rng.random()
        kind = "decor_tree_dead_large" if roll < 0.12 else "decor_tree_pine_orange_large" if roll < 0.5 else "decor_tree_pine_orange_medium" if roll < 0.82 else "decor_tree_pine_orange_small"
        # 16 Nov, design: the size class of the clearing's pines (the game sizes each kind to 3.6, 2.8 or 2.0 m), some variety.
        items.append([K[kind], round(p[0], 2), round(p[1], 2), round(rng.uniform(0, 360), 1), round(1.3 * rng.uniform(0.85, 1.15), 2)])   # about 1.3 times the clearing size (design)
        taken.append((p, r))
        trees += 1
        if trees >= 140:
            break

    m["props"]["items"].extend(items)
    with open(out, "w") as f:
        if decor_file:
            json.dump({"_about": "World's abbey decoration (unity/tools/abbey_decor.py): decor_<file> kinds drawn from Resources/Decor; the pines are the clearing's pine model, sized and tinted with the season by World.",
                       "kinds": m["props"]["kinds"], "items": m["props"]["items"]}, f, indent=1)
        else:
            json.dump(m, f, indent=1)
    print(f"abbey decor: {turrets} bone turrets, {placed_n} cathedral walls, {sum(1 for it in items if it[0] == K['decor_pillar'])} pillars, gate {'yes' if inside(gate, poly) else 'no'}, "
          f"{trees} trees; kinds {base} to {len(kinds) - 1} added; written {out}")


if __name__ == "__main__":
    rest = [a for a in sys.argv[3:] if a != "--decor"]
    main(sys.argv[1], sys.argv[2], int(rest[0]) if rest else 7, "--decor" in sys.argv)
