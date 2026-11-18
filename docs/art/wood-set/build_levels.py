"""The four towers at three levels (Yassine, 17 Nov). Level 1: all wood (build_towers.py and build_ballista.py as approved).
Level 2: wood and stone: the body, base and deck are stone (walls, piers, a stone platform), the mechanism stays wood.
Level 3: iron for the most part and stone for the turret: stone body with iron bands and caps, an iron mechanism; wood only
where it belongs (bow limbs, arrow and bolt shafts, rope, the catapult's throwing arm).
Each level shows its trick: arrow tower a second bow (2) then a marksman's sight (3); volley tower a bigger rack (2) then a
double rack (3); ballista a capstan winch (2) then a heavy bolt (3); catapult three cups (2) then a basket of five (3).

Part names stay the same at every level. Parts that exist only from a level up: arrow_tower_b_limb_l/_r, _b_cord_l/_r,
_b_nock, _b_bolt (the second bow, level 2 and 3). Files (world finds them by name): <kind>.glb (level 1), <kind>_stone.glb (level 2), <kind>_iron.glb (level 3), and
ballista_bolt_heavy.glb (level 3's bolt in flight).

Run in Blender after build_wood_set.py and build_towers.py are loaded (NO_BUILD = True).
"""
import math
import os
import random

import bpy
from mathutils import Vector

IRON = {"frame": "iron_dark", "table": "iron", "peg": "iron_dark", "plank": "iron", "seam": "iron_dark"}
BAL = {}   # build_ballista.py's own namespace, loaded once
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/build_ballista.py").read()
     .replace('if __name__ == "__main__" and not globals().get("NO_BUILD"):\n    build()', ''), BAL)


def recolour(s, mapping):
    s.colour = [mapping.get(c, c) for c in s.colour]
    return s


def copy_shape(s, name):
    c = Shape(name)
    c.v, c.f, c.colour, c.smooth = list(s.v), list(s.f), list(s.colour), list(s.smooth)
    return c


def iron_bands(t, half, heights, colour="iron_dark"):
    for h in heights:
        for sgn in (-1.0, 1.0):
            t.box((0.0, h, sgn * (half + 0.012)), (2 * half + 0.05, 0.06, 0.03), colour, chamfer=0.0)
            t.box((sgn * (half + 0.012), h, 0.0), (0.03, 0.06, 2 * half + 0.05), colour, chamfer=0.0)


def merlons(t, half, y, high=0.24, open_south=False, cap=False, n=3):
    for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):
        if open_south and side == (0, -1):
            continue
        for k in range(n):
            u = -half + 0.13 + k * (2 * half - 0.26) / (n - 1)
            c = (u, y + high / 2, side[1] * (half - 0.07)) if side[1] else (side[0] * (half - 0.07), y + high / 2, u)
            sz = (0.26, high, 0.14) if side[1] else (0.14, high, 0.26)
            t.box(c, sz, "cut_stone", chamfer=0.015)
            if cap:
                t.box((c[0], y + high + 0.015, c[2]), (sz[0] + 0.02, 0.03, sz[2] + 0.02), "iron_dark", chamfer=0.0)


def stone_platform(t, half, y, thick=0.14, n=3):
    t.box((0.0, y - thick / 2, 0.0), (2 * half, thick, 2 * half), "cut_stone_dark", chamfer=0.02)
    oak.flagstones(t, 0.0, 0.0, 2 * half - 0.06, 2 * half - 0.06, y + 0.01, 0.02, n, n)


# ---------------------------------------------------------------- arrow tower

def arrow_level(level):
    if level == 1:
        return arrow_parts(), A_PIVOTS, A_CHILDREN, [A + "_nock"]
    d = oak.DECK_Y
    shapes = [s for s in arrow_parts() if not s.name.endswith("_frame")]
    t = Shape(A + "_frame")
    oak.stone_body(t, d - 0.14, wide=1.56, door=True)
    stone_platform(t, 0.85, d)
    merlons(t, 0.85, d, cap=(level == 3))
    if level == 3:
        iron_bands(t, 0.79, (0.6, d - 0.3))
    by = {s.name: s for s in shapes}
    bow = by[A + "_bow"]
    # the second bow over the first: a stock on two posts on the turntable, and its own rig (level 2 and 3)
    up = 0.3
    for z in (-0.28, 0.32):
        bow.box((0.0, 0.5, z), (0.06, 0.26, 0.06), "frame", chamfer=0.0)
    bow.box((0.0, 0.37 + up, 0.08), (0.14, 0.09, 0.9), "frame", chamfer=0.015)
    bow.box((0.0, oak.BOW_Y + up, oak.BOW_FRONT - 0.02), (0.1, 0.12, 0.08), "peg", chamfer=0.01)
    extra = [copy_shape(by[A + n], A + "_b" + n) for n in ("_limb_l", "_limb_r", "_cord_l", "_cord_r", "_bolt")]
    if level == 3:              # the marksman's sight on a tall post at the stock's tail, iron fittings everywhere
        bow.box((0.0, 0.95, -0.34), (0.03, 0.4, 0.03), "iron_dark", chamfer=0.0)
        bow.lathe((0.0, 1.17, -0.37), (0.0, 1.17, -0.31), [(0, 0.06), (1, 0.06)], "iron", sides=8, smooth=False)
        bow.box((0.0, 0.8, 0.5), (0.02, 0.1, 0.02), "iron", chamfer=0.0)
        recolour(bow, IRON)
        recolour(by[A + "_quiver"], {"frame": "iron_dark"})
    piv = dict(A_PIVOTS)
    for n in ("_limb_l", "_limb_r", "_cord_l", "_cord_r", "_nock", "_bolt"):
        x, y, z = A_PIVOTS[A + n]
        piv[A + "_b" + n] = (x, y + up, z)
    ch = dict(A_CHILDREN)
    ch.update({A + "_b_limb_l": A + "_bow", A + "_b_limb_r": A + "_bow", A + "_b_cord_l": A + "_b_limb_l",
               A + "_b_cord_r": A + "_b_limb_r", A + "_b_nock": A + "_bow", A + "_b_bolt": A + "_b_nock"})
    return [t] + shapes + extra, piv, ch, [A + "_nock", A + "_b_nock"]


# ---------------------------------------------------------------- volley tower

def volley_rack_sized(rows, cols, rack_up):
    """The rack of rows by cols small bows, built facing +z, then leant back; returns shapes and the half sizes."""
    half_x = 0.15 * cols + 0.06 + 0.0
    half_y = 0.15 * len(rows) + 0.03
    r, sd, sl, ar = (Shape(V + n) for n in ("_rack", "_strings_drawn", "_strings_loose", "_arrows"))
    r.cyl((-half_x - 0.2, 0.0, 0.0), (half_x + 0.2, 0.0, 0.0), 0.045, "peg", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        for z in (V_BOW_FRONT, -0.12):
            r.box((sx * half_x, 0.0, z), (0.07, 2 * half_y + 0.04, 0.07), "frame", chamfer=0.0)
        for y in (-half_y, half_y):
            r.box((sx * half_x, y, (V_BOW_FRONT - 0.12) / 2), (0.07, 0.07, V_BOW_FRONT + 0.19), "frame", chamfer=0.0)
    for y in (-half_y, half_y):
        for z in (V_BOW_FRONT, -0.12):
            r.box((0.0, y, z), (2 * half_x + 0.07, 0.07, 0.07), "frame", chamfer=0.0)
    xs = [-(cols - 1) * 0.15 + 0.3 * k for k in range(cols)]
    for y in rows:
        r.box((0.0, y - 0.05, 0.16), (2 * half_x - 0.1, 0.03, 0.42), "table", chamfer=0.0)
        for x in xs:
            pts = bow_arc(x, y, 0.0)
            for a, b in zip(pts, pts[1:]):
                r.beam(a, b, 0.032, "bark")
            l, rt = pts[0], pts[-1]
            nock = (x, y, l[2] - V_DRAW)
            sd.cyl(l, nock, 0.007, "rope", sides=4, chamfer=0.0)
            sd.cyl(rt, nock, 0.007, "rope", sides=4, chamfer=0.0)
            sl.cyl(l, rt, 0.007, "rope", sides=4, chamfer=0.0)
            small_arrow(ar, (x, y + 0.012, nock[2]), V_ARROW, vanes=2)
    rel = Shape(V + "_release")
    for y in rows:
        rel.box((-half_x, y + 0.04 + half_y, 0.0), (2 * half_x - 0.04, 0.03, 0.04), "peg", chamfer=0.0)
    rel.box((0.0, half_y, 0.0), (0.05, 2 * half_y, 0.05), "frame", chamfer=0.0)
    w = Shape(V + "_winch")
    w.cyl((-half_x + 0.14, 0.0, 0.0), (half_x - 0.14, 0.0, 0.0), 0.03, "peg", sides=6, chamfer=0.0)
    w.lathe((-0.3, 0.0, 0.0), (0.3, 0.0, 0.0), [(0, 0.08), (0.1, 0.06), (0.9, 0.06), (1, 0.08)], "frame", sides=8)
    w.cyl((-0.22, 0.0, 0.0), (0.22, 0.0, 0.0), 0.066, "rope", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        for k in range(4):
            a = math.pi / 2 * k + (math.pi / 4 if sx > 0 else 0.0)
            w.beam((sx * (half_x - 0.12), 0.0, 0.0), (sx * (half_x - 0.12), 0.17 * math.sin(a), 0.17 * math.cos(a)), 0.025, "frame")
    for s in (r, sd, sl, ar, rel, w):
        s.tip(V_TILT)
    rel_local, winch_local = (half_x, -half_y, V_NOCK_Z), (0.0, -half_y - 0.14, -0.18)
    rack = (0.0, V_DECK + rack_up, 0.0)
    piv = {V + "_swivel": V_SWIVEL, V + "_rack": rack, V + "_strings_drawn": rack, V + "_strings_loose": rack, V + "_arrows": rack}
    for n, loc in ((V + "_release", rel_local), (V + "_winch", winch_local)):
        t = tipped(loc)
        piv[n] = (rack[0] + t[0], rack[1] + t[1], rack[2] + t[2])
    return [r, sd, sl, ar, rel, w], piv, half_x


def volley_swivel_sized(half_x, rack_up, iron):
    sw = Shape(V + "_swivel")
    sw.lathe((0.0, 0.0, 0.0), (0.0, 0.1, 0.0), [(0, 0.48), (1, 0.44)], "table", sides=12, smooth=False)
    cx = half_x + 0.1
    sw.box((0.0, 0.17, 0.0), (2 * cx + 0.1, 0.1, 0.2), "frame", chamfer=0.0)
    for sx in (-1.0, 1.0):
        sw.box((sx * cx, (0.17 + rack_up + 0.12) / 2, 0.0), (0.09, rack_up - 0.02, 0.2), "frame", chamfer=0.0)
        sw.beam((sx * cx, 0.2, -0.36), (sx * cx, rack_up - 0.22, -0.05), 0.05, "frame")
        sw.beam((sx * cx, 0.2, 0.36), (sx * cx, rack_up - 0.22, 0.05), 0.05, "frame")
    sw.beam((cx + 0.1, 0.3, -0.05), (cx + 0.1, 0.62, -0.25), 0.035, "peg")
    sw.lathe((cx + 0.1, 0.6, -0.25), (cx + 0.1, 0.66, -0.27), [(0, 0.04), (1, 0.04)], "pot_red", sides=6, smooth=False)
    return recolour(sw, IRON) if iron else sw


def volley_ammo(shapes, piv, ch, rows, xs):
    """The arrows on the rack switch with the ammo (Yassine, 18 Nov): volley_tower_arrows becomes an empty slot (world still
    hides it on the loose) holding volley_tower_ammo_volley and _stoneVolley, each the full rack of arrows."""
    tails = [(x, y + 0.012, bow_arc(x, y, 0.0)[0][2] - V_DRAW) for y in rows for x in xs]
    ammo, apiv, ach = loaded_parts(V, piv[V + "_arrows"], V + "_arrows", tails=tails, lite=True)
    for a in ammo:
        a.tip(V_TILT)
    piv, ch = dict(piv), dict(ch)
    piv.update(apiv)
    ch.update(ach)
    return [x for x in shapes if x.name != V + "_arrows"] + ammo, piv, ch, [V + "_arrows"]


def volley_level(level):
    if level == 1:
        shapes = [volley_frame_big(), volley_swivel_big()] + volley_rack_big()
        return volley_ammo(shapes, volley_pivots(), V2_CHILDREN, V_ROWS, V_COLS)
    rows = (-0.3, 0.0, 0.3) if level == 2 else (-0.6, -0.3, 0.0, 0.3, 0.6)
    rack_up = 0.78 if level == 2 else 1.05
    rack, piv, half_x = volley_rack_sized(rows, 5 if level == 2 else 4, rack_up)   # level 3: 5 by 4, kept near 4500 triangles
    if level == 3:
        for s in rack:
            if s.name.endswith(("_rack", "_release", "_winch")):
                recolour(s, IRON)
    t = Shape(V + "_frame")
    oak.stone_body(t, V_DECK - 0.14, wide=1.62, door=True)
    stone_platform(t, 0.88, V_DECK)
    for side in ((1, 0), (-1, 0), (0, 1)):     # a low parapet, clear of the rack's swing
        c = (0.0, V_DECK + 0.07, side[1] * 0.82) if side[1] else (side[0] * 0.82, V_DECK + 0.07, 0.0)
        t.box(c, (1.7, 0.14, 0.12) if side[1] else (0.12, 0.14, 1.7), "cut_stone", chamfer=0.015)
    if level == 3:
        iron_bands(t, 0.82, (0.5, V_DECK - 0.3))
    cols = 5 if level == 2 else 4
    xs = [-(cols - 1) * 0.15 + 0.3 * k for k in range(cols)]
    return volley_ammo([t, volley_swivel_sized(half_x, rack_up, level == 3)] + rack, piv, V2_CHILDREN, rows, xs)


# ---------------------------------------------------------------- catapult

def catapult_cups(a, st, level):
    """Level 2: a cross board with three cups and three stones; level 3: an iron basket with five."""
    z = -C_ARM_LONG - 0.03
    rng = random.Random(61)
    if level == 2:
        a.box((0.0, 0.05, z), (0.62, 0.06, 0.22), "table", chamfer=0.01)
        for x in (-0.22, 0.0, 0.22):
            a.lathe((x, 0.06, z), (x, 0.16, z), [(0, 0.06), (1, 0.11)], "peg", sides=7)
            st.lump((x, 0.2, z), 0.1, (1.0, 0.9, 1.0), "stone", rng)
    else:
        a.lathe((0.0, -0.02, z), (0.0, 0.2, z), [(0, 0.1), (1, 0.27)], "iron_dark", sides=10)
        for k in range(5):
            ang = 2 * math.pi * k / 4
            p = (0.0, 0.26, z) if k == 4 else (0.11 * math.cos(ang), 0.2, z + 0.11 * math.sin(ang))
            st.lump(p, 0.09, (1.0, 0.9, 1.0), "stone" if k % 2 else "stone_dark", rng)


def catapult_level(level):
    if level == 1:
        return [catapult_frame(), catapult_turn()] + catapult_arm(), C_PIVOTS, C_CHILDREN, []
    t = Shape(C + "_frame")
    p = 1.12
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):     # four stone pillars: a belt still passes under each side's middle
        oak.masonry(t, cx * p, cz * p, 0.56, 0.56, 0.0, C_DECK - 0.16, course=0.3, block=0.56)
        if level == 3:
            for h in (0.35, 0.8):
                t.box((cx * p, h, cz * p), (0.62, 0.05, 0.62), "iron_dark", chamfer=0.0)
    for k in (-1, 1):           # stone lintels between them, above belt height
        t.box((0.0, C_DECK - 0.24, k * p), (2.6, 0.16, 0.5), "cut_stone_dark", chamfer=0.02)
        t.box((k * p, C_DECK - 0.24, 0.0), (0.5, 0.16, 2.6), "cut_stone_dark", chamfer=0.02)
    stone_platform(t, 1.42, C_DECK, n=4)
    merlons(t, 1.42, C_DECK, high=0.26, cap=(level == 3), n=4)
    rng = random.Random(41)
    for k in range(6):
        t.lump((0.85 + rng.uniform(-0.2, 0.2), C_DECK + 0.12 + (0.14 if k > 3 else 0.0), 0.85 + rng.uniform(-0.2, 0.2)),
               rng.uniform(0.12, 0.16), (1.0, 0.85, 1.0), "stone" if k % 2 else "stone_dark", rng)
    turn = catapult_turn()
    arm, st, w = catapult_arm()
    st.v, st.f, st.colour, st.smooth = [], [], [], []
    catapult_cups(arm, st, level)
    if level == 3:
        recolour(turn, IRON)
        recolour(w, {"frame": "iron_dark", "peg": "iron_dark"})
        for z in (-0.2, -0.55, -0.9):
            arm.lathe((0.0, 0.0, z - 0.02), (0.0, 0.0, z + 0.02), [(0, 0.1), (1, 0.1)], "iron_dark", sides=6, smooth=False)
    return [t, turn, arm, st, w], C_PIVOTS, C_CHILDREN, []


# ---------------------------------------------------------------- ballista (build_ballista.py's own builders)

def ballista_level(level):
    B = BAL
    n = B["NAME"]
    swivel, cradle = B["build_swivel"](), B["build_cradle"]()
    bow = B["build_bow"]()
    claw, winch, haul, bolt = B["build_parts"]()
    if level == 1:
        frame = B["build_frame"]()
    else:
        frame = Shape(n + "_frame")
        nest = B["NEST"]
        oak.stone_body(frame, nest - 0.12, wide=1.5, door=True)        # a square stone tower to the nest
        frame.lathe((0.0, nest - 0.14, 0.0), (0.0, nest, 0.0), [(0, 0.95), (1, 0.95)], "cut_stone", sides=12, smooth=False)
        frame.lathe((0.0, nest, 0.0), (0.0, nest + 0.012, 0.0), [(0, 0.88), (1, 0.88)], "cut_stone_dark", sides=12, smooth=False)
        for k in range(10):     # a ring of merlons round the nest
            if k == 5:
                continue
            a = 2 * math.pi * k / 10
            frame.box((0.84 * math.sin(a), nest + 0.14, 0.84 * math.cos(a)), (0.26, 0.28, 0.14), "cut_stone", chamfer=0.015, turn=a)
            if level == 3:
                frame.box((0.84 * math.sin(a), nest + 0.295, 0.84 * math.cos(a)), (0.28, 0.03, 0.16), "iron_dark", chamfer=0.0, turn=a)
        for k in range(4):      # corbels under the nest
            a = math.pi / 4 + k * math.pi / 2
            frame.box((0.72 * math.sin(a), nest - 0.3, 0.72 * math.cos(a)), (0.2, 0.3, 0.2), "cut_stone_dark", chamfer=0.02, turn=a)
        if level == 3:
            iron_bands(frame, 0.75, (0.6, 1.4))
        # the better winch (level 2 and 3): two big capstan wheels of six spokes on the same drum (radius kept 0.06)
        winch = Shape(n + "_winch")
        winch.cyl((-0.17, 0.0, 0.0), (0.17, 0.0, 0.0), 0.06, "rope", sides=8, chamfer=0.0)
        for sx in (-1.0, 1.0):
            winch.lathe((sx * 0.2, 0.0, 0.0), (sx * 0.25, 0.0, 0.0), [(0, 0.12), (1, 0.12)], "peg", sides=10, smooth=False)
            for k in range(6):
                a = k * math.pi / 3
                winch.beam((sx * 0.225, 0.0, 0.0), (sx * 0.225, 0.3 * math.sin(a), 0.3 * math.cos(a)), 0.03, "frame")
    if level == 3:
        recolour(swivel, IRON)
        recolour(cradle, {"frame": "iron_dark", "table": "iron", "peg": "iron_dark"})
        recolour(winch, IRON)
        recolour(claw, IRON)
    # The bolt on the rail switches with the ammo (Yassine, 18 Nov): ballista_mast_bolt is now an empty slot under the nock
    # (world still hides it on the shot) holding ballista_mast_ammo_bolt, _stoneBolt and _ironBolt (build_missiles.py).
    piv, ch = dict(B["pivots"]()), dict(B["CHILDREN"])
    ammo, apiv, ach = loaded_parts(n, piv[n + "_bolt"], n + "_bolt")
    piv.update(apiv)
    ch.update(ach)
    shapes = [frame, swivel, cradle] + bow + [claw, winch, haul] + ammo
    return shapes, piv, ch, [n + "_nock", n + "_bolt"]


def heavy_bolt(s, at, back=False):
    long, r = BAL["BOLT_LONG"] + 0.15, 0.058
    x, y, z = at
    z0 = z - long if back else z
    P = lambda f: (x, y, z0 + long * f)
    s.cyl(P(0.0), P(0.82), r, "cut", sides=6, chamfer=0.0)
    s.lathe(P(0.8), P(1.0), [(0, r * 1.6), (0.25, r * 2.1), (1, 0)], "iron", sides=6, smooth=False)
    for f in (0.12, 0.45, 0.78):
        s.lathe(P(f - 0.015), P(f + 0.015), [(0, r * 1.25), (1, r * 1.25)], "iron_dark", sides=6, smooth=False)
    for i in range(3):
        a = math.pi / 2 + 2 * math.pi * i / 3
        d, nn, th = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)), 0.012
        pts = [(x + d[0] * r * 0.8 + nn[0] * th, y + d[1] * r * 0.8 + nn[1] * th), (x + d[0] * r * 3.6 + nn[0] * th, y + d[1] * r * 3.6 + nn[1] * th),
               (x + d[0] * r * 3.6 - nn[0] * th, y + d[1] * r * 3.6 - nn[1] * th), (x + d[0] * r * 0.8 - nn[0] * th, y + d[1] * r * 0.8 - nn[1] * th)]
        s.prism(pts, z0 + long * 0.03, z0 + long * 0.2, "iron")


# ---------------------------------------------------------------- build all twelve

LEVELS = {A: arrow_level, V: volley_level, "ballista_mast": ballista_level, C: catapult_level}


def build_level(kind, level, export_dir=None):
    shapes, piv, ch, empties = LEVELS[kind](level)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    if export_dir:
        oak.export(os.path.join(export_dir, kind + ("", "", "_stone", "_iron")[level] + ".glb"), obs)
    print(kind, "level", level, "tris", tris(obs))
    return obs, piv, ch


AIMS = {A: {A + "_bow": [("ry", 35.0)]}, V: {V + "_swivel": [("ry", 160.0)], V + "_strings_loose": [("hide",)]},
        "ballista_mast": {"ballista_mast_swivel": [("ry", 35.0)], "ballista_mast_cradle": [("rx", -35.0)]},
        C: {C + "_turn": [("ry", 200.0)]}}
VIEW = {A: (6.5, 1.5), V: (7.0, 1.6), "ballista_mast": (8.0, 1.9), C: (9.5, 1.4)}
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-tower-levels/"


def shoot_levels(kinds=(A, V, "ballista_mast", C)):
    """Each kind at each level, alone at the origin, from the game camera; one picture per level."""
    os.makedirs(PICS, exist_ok=True)
    for kind in kinds:
        for level in (1, 2, 3):
            for o in list(bpy.data.objects):
                if o.type in ("MESH", "EMPTY") and o.name != "ground":
                    bpy.data.objects.remove(o)
            obs, piv, ch = build_level(kind, level)
            pose(piv, ch, AIMS[kind])
            far, high = VIEW[kind]
            aim_camera((0.0, 0.0, high), far, 50.0, 15.0)
            shoot(PICS + "%s_l%d.png" % (kind, level))
