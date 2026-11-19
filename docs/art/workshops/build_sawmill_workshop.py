"""The sawmill as a closed little workshop (feel, 19 Nov, Yassine through design): the refining buildings get one family look in
the main base's language, so a belt can join any side and the player still sees the right material go in and come out.
Pictures only for now (he judges first); nothing is exported.

Same 3 by 3 footprint as today's saw table. Board walls like the main base's level 1 foot, corner posts with stone feet standing
proud of the eaves, a timber belt round the wall tops, a plank hip roof with an open loft in the middle, railed on three sides.
The saw stands on a high bench in the middle so its blade turns up into the loft, where the camera sees it from any side.

One hatch in the middle of each side, a small arched plank door like the base's doors, sliding straight DOWN into a slot under its
sill to open. World opens only the hatches where a belt joins, in or out; the rest stay shut.

Part names (sawmill_workshop.glb when it is exported):
- sawmill_frame: walls, posts, roof, loft, the bench, everything that never moves
- sawmill_hatch_n, _e, _s, _w: the four hatches; pivot the bottom middle of the opening; closed 0, open y -HATCH_OPEN
- sawmill_blade: the saw, its face toward the camera (south); pivot its axle; spin about local z
- sawmill_vane: the little turning vent on the loft's tall north east post; pivot its foot; spin about local y
- sawmill_light: the warm window glass and the lanterns inside; show it while the saw runs, hide it when idle (dark glass behind)
- sawmill_dust: a puff of sawdust over the loft; show it while running (or put particles at sawmill_dust_at)
- sawmill_light_at, sawmill_dust_at (empties): where a point light and a dust emitter go

Run after build_wood_set.py, soft_glow.py and main-base/build_main_base.py are loaded (the headless shooter does that).
"""
import math

WS_F = 1.42                 # the walls' outer face, half width (the footprint is 3 by 3, the posts stand just past this)
WS_T = 0.14                 # wall thickness
WS_H = 1.25                 # wall height
HATCH_W, HATCH_H = 0.92, 0.8
HATCH_R = HATCH_W / 2
HATCH_SPRING = HATCH_H - HATCH_R
HATCH_OPEN = -(HATCH_H + 0.02)
HATCH_SLOT = WS_F - WS_T / 2
EAVE, LOFT = 1.66, 0.74     # the roof's half width at the eaves and at the loft opening
ROOF_Y0 = WS_H + 0.12
ROOF_Y1 = ROOF_Y0 + 0.62
LOFT_POST = 0.36            # the loft's corner posts over the curb; the NE one runs on up to carry the vane
BLADE_RW = 0.6
BLADE_AT = (0.0, ROOF_Y1 + 0.4 - BLADE_RW, 0.0)   # its top turns well up in the open loft
BENCH_Y = BLADE_AT[1] - 0.12
VANE_AT = (LOFT - 0.02, ROOF_Y1 + 1.0, LOFT - 0.02)
WS_SIDES = (("n", 0.0), ("e", 90.0), ("s", 180.0), ("w", 270.0))


def ws_wall(s):
    """One side's wall on the north face (+z): boards with seams, an arched hatch opening in the middle with a ring of trim
    blocks and a stone sill, a dark window frame either side, and the timber belt on top."""
    f, b = WS_F, WS_F - WS_T
    side_w = WS_F - HATCH_W / 2
    for sx in (-1.0, 1.0):
        s.box((sx * (HATCH_W / 2 + side_w / 2), WS_H / 2, f - WS_T / 2), (side_w, WS_H, WS_T), WOOD, chamfer=0.0)
        arc = [(sx * HATCH_R * math.cos(math.pi / 2 * i / 6), HATCH_SPRING + HATCH_R * math.sin(math.pi / 2 * i / 6)) for i in range(7)]
        pts = [(sx * (HATCH_R + 0.001), HATCH_SPRING)] + arc + [(sx * (HATCH_R + 0.001), HATCH_H + 0.01)]
        if sx > 0:
            pts = list(reversed(pts))
        s.prism(pts, b, f, WOOD)
    s.box((0.0, (HATCH_H + WS_H) / 2, f - WS_T / 2), (HATCH_W + 0.02, WS_H - HATCH_H, WS_T), WOOD, chamfer=0.0)
    for x in (-1.2, -0.95, -0.7, 0.7, 0.95, 1.2):          # board seams
        s.box((x, WS_H / 2, f + 0.003), (0.02, WS_H - 0.05, 0.01), "peg", chamfer=0.0)
    for i in range(7):                                      # the arch's ring of blocks
        a = math.pi * (i + 0.5) / 7
        c, n = math.cos(a), math.sin(a)
        s.beam((HATCH_R * c, HATCH_SPRING + HATCH_R * n, f + 0.02), ((HATCH_R + 0.11) * c, HATCH_SPRING + (HATCH_R + 0.11) * n, f + 0.02), 0.1, "frame")
    for sx in (-1.0, 1.0):
        s.box((sx * (HATCH_R + 0.055), HATCH_SPRING / 2, f + 0.02), (0.1, HATCH_SPRING, 0.05), "frame", chamfer=0.0)
    s.box((0.0, 0.015, f - WS_T / 2 + 0.04), (HATCH_W + 0.1, 0.03, WS_T + 0.08 + 0.08), "cut_stone_dark", chamfer=0.0)
    for x in (-0.9, 0.9):                                   # window frames with dark glass (the light part sits in front when lit)
        y, w, h = 0.78, 0.26, 0.32
        s.box((x, y, f + 0.004), (w, h, 0.02), "coal", chamfer=0.0)
        for sx in (-1.0, 1.0):
            s.box((x + sx * (w / 2 + 0.03), y, f + 0.025), (0.06, h + 0.06, 0.05), "frame", chamfer=0.0)
        s.box((x, y + h / 2 + 0.04, f + 0.03), (w + 0.16, 0.08, 0.06), "frame", chamfer=0.0)
        s.box((x, y - h / 2 - 0.04, f + 0.045), (w + 0.12, 0.06, 0.09), "cut_stone_dark", chamfer=0.0)
        s.box((x, y, f + 0.03), (0.035, h, 0.03), "frame", chamfer=0.0)
    s.box((0.0, WS_H + 0.06, f - WS_T / 2 + 0.03), (2 * f + 0.1, 0.12, WS_T + 0.1), "frame", chamfer=0.0)   # the timber belt


def ws_light_side(s):
    for x in (-0.9, 0.9):
        s.box((x, 0.78, WS_F + 0.012), (0.26, 0.32, 0.02), "flame_light", chamfer=0.0)


def ws_roof_side(s):
    """One slope of the hip roof (north) from the eaves up to the loft's curb, with plank lines across it."""
    e, l, y0, y1 = EAVE, LOFT, ROOF_Y0, ROOF_Y1
    th = 0.07
    s.add([(-e, y0, e), (e, y0, e), (l, y1, l), (-l, y1, l), (-e, y0 - th, e), (e, y0 - th, e), (l, y1 - th, l), (-l, y1 - th, l)],
          [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1)], "table")
    for k in range(1, 5):                                   # plank lines along the slope
        u = k / 5
        hw, y, z = e + (l - e) * u, y0 + (y1 - y0) * u + 0.006, e + (l - e) * u
        s.beam((-hw + 0.04, y, z), (hw - 0.04, y, z), 0.022, "seam")
    s.beam((e, y0 + 0.02, e), (l, y1 + 0.02, l), 0.09, "frame")          # the hip beam at one corner
    s.box((0.0, y1 + 0.04, l + 0.04), (2 * l + 0.16, 0.1, 0.1), "frame", chamfer=0.0)   # the loft's curb
    s.box((0.0, y0 - 0.02, e - 0.02), (2 * e, 0.06, 0.06), "frame", chamfer=0.0)       # the eave board


def ws_turned(build, deg):
    s = Shape("tmp")
    build(s)
    return turn_shape(s, deg)


def build_frame():
    t = Shape("sawmill_frame")
    for _, deg in WS_SIDES:
        add_shape(t, ws_turned(ws_wall, deg))
        add_shape(t, ws_turned(ws_roof_side, deg))
    t.box((0.0, 0.03, 0.0), (2 * (WS_F - WS_T) + 0.02, 0.05, 2 * (WS_F - WS_T) + 0.02), "frame", chamfer=0.0)   # the floor
    corner_posts(t, WS_F + 0.04, 0.0, WS_H, 1, feet=True, size=0.2)
    # the loft: open to the sky so the saw shows from any side; short posts at its corners, a low rail on three sides
    # (none at the front, toward the camera), the north east post running on up to carry the turning vent
    l = LOFT - 0.02
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        high = (VANE_AT[1] - 0.1 - ROOF_Y1) if (cx, cz) == (1, 1) else LOFT_POST
        t.box((cx * l, ROOF_Y1 + high / 2, cz * l), (0.12, high, 0.12), "peg", chamfer=0.015)
        t.box((cx * l, ROOF_Y1 + high + 0.03, cz * l), (0.17, 0.05, 0.17), "frame", chamfer=0.0)
    for a, b in (((-l, l), (l, l)), ((-l, -l), (-l, l)), ((l, -l), (l, l))):
        t.beam((a[0], ROOF_Y1 + LOFT_POST - 0.05, a[1]), (b[0], ROOF_Y1 + LOFT_POST - 0.05, b[1]), 0.06, "table")
    # the saw bench under the loft: a heavy table along x with a slot for the blade, legs to the floor
    top = BENCH_Y
    for sx in (-1.0, 1.0):
        t.box((0.0, top - 0.04, sx * 0.22), (1.9, 0.08, 0.36), "table", chamfer=0.01)
        for x in (-0.8, 0.8):
            t.box((x, (top - 0.08) / 2, sx * 0.3), (0.1, top - 0.08, 0.1), "frame", chamfer=0.01)
    t.box((0.0, top * 0.35, 0.0), (1.7, 0.07, 0.7), "frame", chamfer=0.0)
    for x, z in ((0.55, 0.6), (-0.6, -0.5), (0.45, -0.7)):     # sawdust heaps on the floor
        t.lathe((x, 0.05, z), (x, 0.14, z), [(0, 0.2), (1, 0.05)], "plank", sides=7, smooth=False)
    return t


def build_hatch(name):
    """A small arched plank hatch standing on its pivot (the bottom middle of the opening, in the wall's slot)."""
    s = Shape(name)
    w = HATCH_W + 0.06
    s.prism(arch_outline(0.0, w, HATCH_SPRING), -0.03, 0.03, "peg")
    for j in range(1, 4):
        x = -w / 2 + j * w / 4
        top = HATCH_SPRING + math.sqrt(max(0.0, (w / 2) ** 2 - x ** 2)) - 0.03
        for z in (0.031, -0.031):
            s.box((x, top / 2, z), (0.018, top - 0.02, 0.006), "bark", chamfer=0.0)
    for y in (0.16, HATCH_SPRING + 0.05):
        s.box((0.0, y, 0.035), (w - 0.06, 0.05, 0.012), "iron_dark", chamfer=0.0)
    return s


def build_blade():
    b = Shape("sawmill_blade")
    teeth = 16
    ring = []
    step = 2 * math.pi / teeth
    for k in range(teeth):
        a = step * k
        ring += [(a, BLADE_RW), (a + step * 0.12, BLADE_RW * 0.86), (a + step * 0.88, BLADE_RW * 0.86)]
    half_t = 0.025
    verts = [(math.cos(a) * r, math.sin(a) * r, sx * half_t) for sx in (-1.0, 1.0) for a, r in ring]
    m = len(ring)
    faces = [tuple(reversed(range(m))), tuple(range(m, 2 * m))] + [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)]
    b.add(verts, faces, "iron")
    b.cyl((0.0, 0.0, -0.06), (0.0, 0.0, 0.06), 0.14, "peg", sides=10, chamfer=0.012)
    for k in range(4):                                      # spokes painted on, so the turn shows
        a = math.pi / 2 * k
        for zz in (0.028, -0.028):
            b.box((math.cos(a) * 0.32, math.sin(a) * 0.32, zz), (0.3 if k % 2 == 0 else 0.05, 0.05 if k % 2 == 0 else 0.3, 0.006), "iron_dark", chamfer=0.0)
    return b


def build_vane():
    v = Shape("sawmill_vane")
    v.cyl((0.0, -0.1, 0.0), (0.0, 0.18, 0.0), 0.025, "iron_dark", sides=6, chamfer=0.0)
    for k in range(4):
        a = math.pi / 2 * k
        x, z = math.sin(a), math.cos(a)
        v.box((x * 0.16, 0.12, z * 0.16), (0.03 if abs(z) > 0.5 else 0.22, 0.12, 0.22 if abs(z) > 0.5 else 0.03), "table", chamfer=0.0, turn=0.5)
    v.lump((0.0, 0.2, 0.0), 0.04, (1.0, 1.0, 1.0), "iron", oak_rng(5))
    return v


def build_light():
    s = Shape("sawmill_light")
    for _, deg in WS_SIDES:
        add_shape(s, ws_turned(ws_light_side, deg))
    for x in (-1.0, 1.0):                                   # lanterns on the two front loft posts
        lantern(s, (x * (LOFT - 0.02), ROOF_Y1 + LOFT_POST + 0.17, -(LOFT - 0.02)), size=1.1, post=False)
    return s


def build_dust():
    s = Shape("sawmill_dust")
    rng = oak_rng(19)
    for k in range(9):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(0.05, 0.5)
        y = ROOF_Y1 + rng.uniform(0.35, 0.85)
        s.lump((math.sin(a) * r, y, math.cos(a) * r), rng.uniform(0.05, 0.11), (1.0, 0.8, 1.0), "plank" if k % 2 else "sand_cream", rng)
    for k in range(6):                                      # chips flying off the blade
        z = (k - 2.5) * 0.06
        s.lump((z + 0.35, BLADE_AT[1] + BLADE_RW + rng.uniform(-0.05, 0.12), rng.uniform(-0.15, 0.15)), 0.035, (1.0, 1.0, 1.0), "plank", rng)
    return s


def build_workshop():
    """Shapes, pivots, children and empties of the closed sawmill."""
    shapes = [build_frame(), build_blade(), build_vane(), build_light(), build_dust()]
    piv = {"sawmill_frame": (0.0, 0.0, 0.0), "sawmill_blade": BLADE_AT, "sawmill_vane": VANE_AT,
           "sawmill_light": (0.0, 0.0, 0.0), "sawmill_dust": (0.0, 0.0, 0.0),
           "sawmill_light_at": (0.0, ROOF_Y1 - 0.2, 0.0), "sawmill_dust_at": (0.0, ROOF_Y1 + 0.2, 0.0)}
    for side, deg in WS_SIDES:
        h = turn_shape(build_hatch("sawmill_hatch_" + side), deg)
        shapes.append(h)
        piv[h.name] = roty((0.0, 0.0, HATCH_SLOT), deg)
    return shapes, piv, {}, ["sawmill_light_at", "sawmill_dust_at"]
