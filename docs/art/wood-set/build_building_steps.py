"""The plank, stone and iron looks of the buildings (Yassine, 25 Nov, after the towers: "How about the buildings?"). The towers'
family, so a step is known on sight: wood is open logs, plank pale sawn boards, stone grey blocks, iron stone with dark metal.

The plain model and its moving parts are content's (build_oak.py), untouched: same part names, same joints. What changes is what
the thing stands on and in (floor, corner posts, low walls, belt mouths, shelter) and the shade of the working parts.
Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py, build_arrow_tower.py and
build_plank.py (NO_BUILD = True; their helpers are used here: recolour, slab, BOARDS, SAWN, boarded_body, board_parapet, deck_skirt).
Boards are thinner than 4 cm on purpose: soft_glow.py bevels thicker boxes.
"""
import random

STEPS = ("wood", "plank", "stone", "iron")
SAWN_PARTS = {"frame": "table", "table": "slat"}         # the working parts of the plank step
METAL = {"frame": "iron_dark", "table": "iron_dark", "peg": "iron", "slat": "iron", "seam": "iron_dark"}


# ---------------------------------------------------------------- the kit: one call per thing, the step says what it is made of

def step_floor(s, half, top, step, deep=None):
    """The floor, its top at `top`: half wide along x, deep along z (half when left out)."""
    deep = deep or half
    if step == "plank":
        s.box((0.0, top / 2 - 0.006, 0.0), (2 * half, top - 0.012, 2 * deep), "seam", chamfer=0.0)
        n = round(2 * half / 0.24)
        w = 2 * half / n
        for k in range(n):
            s.box((-half + (k + 0.5) * w, top - 0.01, 0.0), (w - 0.022, 0.02, 2 * deep - 0.02), BOARDS[k % 2], chamfer=0.0)
        return
    oak.flagstones(s, 0.0, 0.0, 2 * half, 2 * deep, top, top, round(2 * half / 0.7), round(2 * deep / 0.7))
    if step == "iron":      # a dark metal edge all round
        for sign in (-1.0, 1.0):
            s.box((0.0, top / 2 + 0.006, sign * (deep - 0.05)), (2 * half, top + 0.012, 0.1), "iron_dark", chamfer=0.0)
            s.box((sign * (half - 0.05), top / 2 + 0.006, 0.0), (0.1, top + 0.012, 2 * deep), "iron_dark", chamfer=0.0)


def step_post(s, x, z, high, step, wide=0.26):
    """A corner post."""
    if step == "plank":
        s.box((x, high / 2, z), (wide * 0.72, high, wide * 0.72), "table", chamfer=0.012)
        s.box((x, high + 0.02, z), (wide * 0.9, 0.039, wide * 0.9), "plank", chamfer=0.0)
        return
    oak.masonry(s, x, z, wide, wide, 0.0, high - 0.05, course=0.2, block=wide)
    s.box((x, high - 0.02, z), (wide + 0.04, 0.07, wide + 0.04), "cut_stone" if step == "stone" else "iron_dark", chamfer=0.015)


def step_wall(s, a, b, high, step, thick=0.16, course=0.2, block=0.42):
    """A low wall from a to b, (x, z), along x or z."""
    along_x = abs(b[0] - a[0]) > abs(b[1] - a[1])
    cx, cz = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
    long = abs(b[0] - a[0]) if along_x else abs(b[1] - a[1])
    size = lambda l, h, d: (l, h, d) if along_x else (d, h, l)
    if step == "plank":     # two or three boards lying on edge, a paler cap
        rows = max(2, round(high / 0.15))
        h = high / rows
        for k in range(rows):
            s.box((cx, (k + 0.5) * h, cz), size(long, h - 0.016, 0.039), BOARDS[k % 2], chamfer=0.0)
        s.box((cx, high + 0.012, cz), size(long, 0.03, 0.09), "table", chamfer=0.0)
        return
    wide, deep = (long, thick) if along_x else (thick, long)
    s.box((cx, high / 2 - 0.02, cz), (wide - 0.03, high - 0.05, deep - 0.03), "mortar", chamfer=0.0)
    rows = max(1, round(high / course))
    h = high / rows
    for r in range(rows):
        n = max(1, round(long / block)) + r % 2
        w = long / n
        for k in range(n):
            u = -long / 2 + (k + 0.5) * w
            p = (cx + u, (r + 0.5) * h, cz) if along_x else (cx, (r + 0.5) * h, cz + u)
            s.box(p, size(w - 0.025, h - 0.025, thick), "cut_stone_dark" if (k + 2 * r) % 3 == 1 else "cut_stone", chamfer=0.015)
    if step == "iron":
        s.box((cx, high + 0.02, cz), size(long, 0.045, thick + 0.04), "iron_dark", chamfer=0.01)
        n = max(2, round(long / 0.3))
        for k in range(n):
            u = -long / 2 + (k + 0.5) * long / n
            p = (cx + u, high + 0.048, cz) if along_x else (cx, high + 0.048, cz + u)
            s.box(p, (0.035, 0.02, 0.035), "iron", chamfer=0.0)


def step_roof(s, x0, x1, hi, lo, step):
    """A lean-to roof from x0 to x1, its high edge hi = (y, z) to its low edge lo: boards, slates, or metal sheets."""
    if step == "plank":
        n = round((x1 - x0) / 0.24)
        w = (x1 - x0) / n
        for k in range(n):
            x = x0 + (k + 0.5) * w
            slab(s, (x, hi[0], hi[1]), (x, lo[0], lo[1]), w - 0.018, 0.035, BOARDS[k % 2])
        return
    rows, n = 3, round((x1 - x0) / 0.36)
    if step == "iron":
        rows, n = 1, round((x1 - x0) / 0.3)
    for r in range(rows):
        f, g = r / rows, min(1.0, (r + 1.1) / rows)
        at = lambda u, lift: (hi[0] + (lo[0] - hi[0]) * u + lift, hi[1] + (lo[1] - hi[1]) * u)
        m = n + (r % 2 if step == "stone" else 0)
        w = (x1 - x0) / m
        for k in range(m):
            x = x0 + (k + 0.5) * w
            a, b = at(f, 0.0), at(g, 0.03 if step == "stone" else 0.0)
            colour = ("stone_dark" if (k + r) % 2 else "stone") if step == "stone" else "iron_dark"
            slab(s, (x, a[0], a[1]), (x, b[0], b[1]), w - (0.015 if step == "stone" else 0.0), 0.035, colour)
            if step == "iron" and k:      # the raised seam between two sheets
                slab(s, (x - w / 2, a[0] + 0.03, a[1]), (x - w / 2, b[0] + 0.03, b[1]), 0.035, 0.03, "iron")


def step_maker_deck(step):
    """Content's maker_deck (the 3 by 3 floor of every maker) as this step has it: same size, same belt mouths, same height."""
    def deck(s, stone=False):
        edge = oak.MAKER / 2
        step_floor(s, edge - 0.03, 0.071, step)
        c, lane, h = edge - 0.15, 0.56, 0.3
        for sx in (-1.0, 1.0):
            step_wall(s, (sx * c, -c + 0.12), (sx * c, c - 0.12), h, step)
            for sz in (-1.0, 1.0):
                step_post(s, sx * c, sz * c, 0.46, step)
                step_wall(s, (sx * lane, sz * c), (sx * (c - 0.12), sz * c), h, step)
        mouth = Shape("x")
        for d in (oak.JUNCTION_SIDES["n"], oak.JUNCTION_SIDES["s"]):
            path = oak.mouth_path(d)
            oak.rails(mouth, path, 1)
            (x, _, z), _ = path(0.5)
            mouth.box((x, oak.TOP - 0.02, z), (oak.WIDTH - 2 * oak.RAIL, 0.02, 0.5), "slat", chamfer=0.0)
        recolour(mouth, {"plank": SAWN_PARTS, "stone": {}, "iron": METAL}[step])
        s.merge(mouth, (0.0, 0.0, 0.0))
    return deck


# ---------------------------------------------------------------- the buildings

def maker(build):
    """A maker on its 3 by 3 deck: content's builder with the step's deck under it, its wooden parts in the step's shade."""
    def made(name, step):
        was, oak.maker_deck = oak.maker_deck, lambda s, stone=False: None
        try:
            shapes = build(name, False)
        finally:
            oak.maker_deck = was
        for s in shapes:
            recolour(s, {"plank": SAWN_PARTS, "stone": {}, "iron": METAL}[step])
        step_maker_deck(step)(shapes[0])
        return shapes
    return made



def shelter(s, step, c=0.84):
    """A 2 by 2 yard's back half: posts, a low wall on the back and the sides, a lean-to roof (the towers' arrow roof in this
    step's stuff). Everything in front of it stays open."""
    spar = "iron_dark" if step == "iron" else "frame"
    for x in (-c, c):
        step_post(s, x, c, 1.02 if step == "plank" else 1.06, step, wide=0.22)
        step_wall(s, (x, -0.05), (x, c - 0.1), 0.36, step, thick=0.13)
        step_post(s, x, -0.14, 0.44, step, wide=0.2)
        s.beam((x, 1.06, c), (x, 0.97, 0.53), 0.05, spar)
        s.beam((x, 0.62, c), (x, 0.98, 0.54), 0.04, spar)
    step_wall(s, (-c + 0.1, c), (c - 0.1, c), 0.62, step, thick=0.13)
    s.beam((-0.94, 0.97, 0.53), (0.94, 0.97, 0.53), 0.05, spar)
    step_roof(s, -0.96, 0.96, (1.18, 0.98), (1.0, 0.5), step)


def lumber_camp_step(name, step):
    """A floor and the shelter; the block, the axe and the log pile stay where they are, held by stakes."""
    shapes = oak.build_lumber_camp(name, False)
    s = shapes[0]
    s.v = [(x, y + 0.03, z) for x, y, z in s.v]      # on the floor
    step_floor(s, 0.96, 0.05, step)
    shelter(s, step)
    colour, w = {"plank": ("table", 0.07), "stone": ("cut_stone_dark", 0.12), "iron": ("iron_dark", 0.06)}[step]
    for x in (-0.06, 0.94):
        for z in (-0.62, -0.28):
            s.box((x, 0.24, z), (w, 0.38, w), colour, chamfer=0.0)
    return shapes


def without(owner, name, build, *args):
    """What `build` makes with one of its helpers left out (that part is drawn by the step instead)."""
    was = getattr(owner, name)
    setattr(owner, name, lambda *a, **k: None)
    try:
        return build(*args)
    finally:
        setattr(owner, name, was)


def mine_step(name, step):
    """The shaft gets a square curb instead of its ring of rocks, the windlass stays, the spoil lies at the front left."""
    shapes = without(Shape, "lump", oak.build_mine, name, False)
    s = shapes[0]
    for sh in shapes:
        recolour(sh, {"plank": SAWN_PARTS, "stone": {}, "iron": METAL}[step])
    step_floor(s, 0.96, 0.05, step)
    shelter(s, step)
    for sign in (-1.0, 1.0):
        step_wall(s, (-0.5, sign * 0.45), (0.5, sign * 0.45), 0.26, step, thick=0.12)
        step_wall(s, (sign * 0.45, -0.39), (sign * 0.45, 0.39), 0.26, step, thick=0.12)
    rng = random.Random(17)
    for k, (x, z, r) in enumerate(((-0.7, -0.72, 0.19), (-0.4, -0.78, 0.14), (-0.76, -0.42, 0.13), (-0.6, -0.62, 0.15))):
        s.lump((x, 0.12 + (0.16 if k == 3 else 0.0), z), r, (1.0, 0.85, 1.0), "stone" if k % 2 else "stone_dark", rng)
    return shapes


def storehouse_step(name, step):
    """The rack on a floor, its corner posts in the step's stuff, its two ends closed in; the goods and shelves stay open
    to the south, the north and the sky, so what is stored still shows."""
    r, goods = oak.build_rack(name, False)
    recolour(r, {"plank": SAWN_PARTS, "stone": {}, "iron": METAL}[step])
    step_floor(r, 1.95, 0.06, step, deep=1.7)
    for x in (-1.78, 1.78):
        for z in (-1.48, 1.48):
            step_post(r, x, z, 2.16, step, wide=0.32)
        step_wall(r, (x, -1.32), (x, 1.32), 1.5, step, thick=0.14, course=0.3, block=0.66)
    return [r, goods]


def outpost_step(name, step):
    """The deck, its corner posts and a low wall on the back and the west; in stone and iron the canvas becomes a hut."""
    shapes = without(oak, "flagstones", oak.build_outpost, name, True)
    s = shapes[0]
    recolour(s, {"plank": SAWN_PARTS, "stone": {"plank": "stone"}, "iron": dict(METAL, plank="iron_dark")}[step])
    step_floor(s, 0.95, 0.07, step)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            step_post(s, sx * 0.83, sz * 0.83, 0.5, step, wide=0.27 if step != "plank" else 0.3)
    step_wall(s, (-0.72, 0.85), (0.72, 0.85), 0.36, step, thick=0.13)
    step_wall(s, (0.85, 0.05), (0.85, 0.72), 0.36, step, thick=0.13)
    step_wall(s, (-0.85, -0.72), (-0.85, 0.72), 0.36, step, thick=0.13)
    return shapes


def tesla_step(name, step):
    """Plank: tesla_plank; iron: tesla_iron."""
    return (tesla_iron if step == "iron" else tesla_plank)(name, step)


def tesla_plank(name, step):
    """The stone tower's shape with the boarded body of the plank towers under the coil."""
    shapes = without(oak, "stone_body", oak.build_tesla_tower, name, True)
    recolour(shapes[0], SAWN_PARTS)
    boarded_body(shapes[0], 0.7, 0.64, 1.36, 0.1)
    shapes[0].box((0.0, 1.35, 0.0), (1.5, 0.05, 1.5), "table", chamfer=0.01)
    return shapes


def tesla_iron(name, step):
    """The stone tower strapped in iron (the iron towers' family): iron bands round the stone body, the frame and its
    braces in dark metal, an iron cap on each post and a lightning rod with a copper tip rising from each top corner.
    The coil and the sparks are the stone model's, untouched."""
    shapes = oak.build_tesla_tower(name, True)
    t = recolour(shapes[0], METAL)
    iron_bands(t, 0.7, (0.45, 1.0))
    p, top = 0.6, oak.TESLA_TOP
    for x, z in ((-p, -p), (p, -p), (p, p), (-p, p)):
        t.lathe((x, top - 0.02, z), (x, top + 0.08, z), [(0, 0.12), (1, 0.1)], "iron_dark", sides=10, smooth=False)
        t.cyl((x, top + 0.08, z), (x * 1.08, top + 0.62, z * 1.08), 0.022, "iron", sides=6, chamfer=0.0)
        t.lathe((x * 1.08, top + 0.6, z * 1.08), (x * 1.09, top + 0.74, z * 1.09), [(0, 0.045), (1, 0.0)], "copper", sides=6, smooth=False)
    return shapes


def catapult_plank(name, step):
    """The wood catapult with its four feet boxed in boards (a belt still passes under each side's middle), a board
    parapet and the machine's timbers a shade paler."""
    shapes, _, _, _ = LEVELS[name](1)
    by = {s.name: s for s in shapes}
    f = by[name + "_frame"]
    for part in ("_frame", "_turn", "_arm", "_winch"):
        recolour(by[name + part], SAWN_PARTS)
    p, h = 1.12, 0.31
    for cx in (-p, p):
        for cz in (-p, p):
            for d in (-h, h):
                step_wall(f, (cx - h, cz + d), (cx + h, cz + d), C_DECK - 0.18, "plank")
                step_wall(f, (cx + d, cz - h), (cx + d, cz + h), C_DECK - 0.18, "plank")
    deck_skirt(f, 1.36, C_DECK)
    board_parapet(f, 1.32, C_DECK, 0.3, open_south=False, n=9)
    return shapes


STEP_BUILDS = {"lumber_camp": lumber_camp_step, "saw_table": maker(oak.build_saw_table), "mine": mine_step, "mason": maker(oak.build_mason),
               "forge": maker(oak.build_forge), "combiner": maker(oak.build_combiner), "storehouse_rack": storehouse_step,
               "outpost": outpost_step, "tesla_tower": tesla_step, "catapult": catapult_plank}
DECKED = ("saw_table", "mason", "forge", "combiner")
WIDE = {"storehouse_rack": 4.0, "catapult": 3.0, **{k: 3.0 for k in DECKED}}      # metres; the rest are 2
PLAIN = {"lumber_camp": oak.build_lumber_camp, "saw_table": oak.build_saw_table, "mine": oak.build_mine, "mason": oak.build_mason,
         "forge": oak.build_forge, "combiner": oak.build_combiner, "storehouse_rack": oak.build_rack, "outpost": oak.build_outpost,
         "tesla_tower": oak.build_tesla_tower}
DRAWN = {"tesla_tower": ("plank", "iron"), "catapult": ("plank",)}          # the steps drawn here; every other kind: plank, stone and iron
COLUMNS = {}                                                       # a kind drawn with fewer steps than STEPS


def building_step(kind, step):
    """(shapes, pivots, children) of a kind at a step; "wood" and "stone today" are the models the game has now."""
    ours = step in DRAWN.get(kind, STEPS[1:])
    if ours:
        shapes = STEP_BUILDS[kind](kind, step)
    elif kind == "catapult":
        shapes = LEVELS[kind](STEPS.index(step) if step != "wood" else 1)[0]
    else:
        shapes = PLAIN[kind](kind, step != "wood")
    if kind == "lumber_camp":
        lantern(shapes[0], (-0.78, 0.8, -0.72), size=1.4)
    elif kind == "saw_table":
        c, y = (1.35, 0.66) if ours else (1.4, 0.62)
        lantern(shapes[0], (c, y, -c), size=1.4, post=False)
    elif kind == "catapult":
        low = [p for p in shapes[0].v if p[1] < 0.35]
        lantern(shapes[0], (min(p[0] for p in low) + 0.02, 0.78, min(p[2] for p in low) + 0.02), size=1.4)
    if kind == "catapult":
        return shapes, C_PIVOTS, C_CHILDREN
    return (shapes, {k: v for k, v in oak.PIVOTS.items() if k.startswith(kind + "_")},
            {k: v for k, v in oak.CHILDREN.items() if k.startswith(kind + "_")})
