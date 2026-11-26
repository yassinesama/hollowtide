"""The unloader as a small gatehouse of the fire hall, 2 by 2 tiles, in its four steps (card FTT-111, his words 26 Nov: "the
unloader to be redesigned to fit with our new main base nicely ... and to also have upgrade so it unload faster and is more
resistant"). It borrows the hall's own pieces (docs/art/main-base/build_main_base.py): the warm boards, the arched doorway with
its dark alcove, the corner posts proud of the top with caps, the timber belt, lit windows, lanterns, the plank rail, the
stone parapet with merlons, the pinnacles. So it reads as part of the base, not a crate beside it.

What it does, as a picture: a crate on the roof tips its goods into a hopper, they drop inside, and leave on a short belt out
of the arched door in the south face (the output side at rotation 0). The sign board stands on a post at the back of the
roof, leaning back like today's (35 degrees), so the picked thing shows over the roof.

The steps, each sturdier, the same footprint and the same foot height so a step only swaps the file:
  plain  rough boards on log posts standing on field stones, a bare plank roof, the sign on a pole
  plank  the hall's level 1: sawn boards, square posts with caps, the timber belt, a plank rail, lanterns, lit windows
  stone  the hall's level 2: pale stone panels in a timber frame, a stone ring round the arch, a parapet with merlons
  iron   the hall's level 3: the stone step strapped in iron, iron bands on the posts, two pinnacles with pennants

Parts (the same names in every step):
  unloader_hall_frame   everything that stands still
  unloader_hall_crate   the crate on the roof; OakMotion rocks a "_crate" part about its local x. Its pivot is its south
                        low edge, on the hopper's lip.
  unloader_hall_tread   the short belt's moving band in the doorway; items run south, out
  unloader_hall_sign    empty: the middle of the sign board's face. The board leans back 35 degrees about x (the game's
                        Quaternion.Euler(-35, 0, 0)); scale = the board's size (x wide, y along the board).

Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py, build_arrow_tower.py,
build_plank.py, build_building_steps.py, belts/build_belts.py and main-base/build_main_base.py (NO_BUILD = True; their kit is
used). unloader_headless.py runs it and writes the four files and the pictures.
"""

UNL = "unloader_hall"
UNL_FILES = {"wood": UNL, "plank": UNL + "_plank", "stone": UNL + "_stone", "iron": UNL + "_iron"}
UNL_LEVEL = {"wood": 0, "plank": 1, "stone": 2, "iron": 3}     # which of the hall's levels a step dresses like
UH = 0.8                    # the body's half width; the posts stand just outside it
UG = 1.3                    # the foot's height, the same in every step
UWALL = 0.2                 # the front wall's thickness
UOPEN_W, UOPEN_H = 0.86, 1.02   # the doorway: a belt is 0.9 wide; the arch's top 1 m over the ground
UARCH_R = UOPEN_W / 2
USPRING = UOPEN_H - UARCH_R
UBACK = 0.2                 # the alcove's back wall, measured from the middle toward the front
UDECK = UG + 0.12           # the roof's top
UHOP_Z = 0.22               # the hopper's middle, toward the front (south) over the alcove
UCRATE = (0.0, UDECK + 0.2, UHOP_Z - 0.3)   # the crate's pivot: the hopper's north lip, drawn before the turn to the south
USIGN_SIZE = (0.72, 0.56)
USIGN_TILT = 35.0


def unl_front(s, step):
    """The front, drawn on the north face (+z) like the hall's sides, turned to the south after: the jambs, the arch with
    its corners, the wall over it, the arch's ring of blocks, the dark alcove behind, lanterns from the plank step on."""
    stone = UNL_LEVEL[step] >= 2
    mat = "sand_cream" if stone else WOOD
    trim = "cut_stone" if stone else "frame"
    face = UH
    r = UARCH_R
    jamb = UH - UOPEN_W / 2
    for sx in (-1.0, 1.0):
        x = sx * (UOPEN_W / 2 + jamb / 2)
        s.box((x, UG / 2, (face + UBACK) / 2), (jamb, UG, face - UBACK), mat, chamfer=0.0)   # the jamb runs back to the alcove's end
        arc = [(sx * r * math.cos(math.pi / 2 * i / 6), USPRING + r * math.sin(math.pi / 2 * i / 6)) for i in range(7)]
        pts = [(sx * r, USPRING)] + arc + [(sx * r, UOPEN_H + 0.01)]
        if sx > 0:
            pts = list(reversed(pts))
        s.prism(pts, face - UWALL, face, mat)
        if stone:
            stones(s, x - jamb / 2, x + jamb / 2, 0.1, UG - 0.15, face + 0.003, 17 + int(sx) + UNL_LEVEL[step], 2)
        else:
            for j in (-0.09, 0.09):
                s.box((x + j, UG / 2, face + 0.003), (0.02, UG - 0.06, 0.01), "peg", chamfer=0.0)
    s.box((0.0, (UOPEN_H + UG) / 2, face - UWALL / 2), (UOPEN_W, UG - UOPEN_H, UWALL), mat, chamfer=0.0)
    for i in range(7):                             # the arch's ring of blocks on the face
        a = math.pi * (i + 0.5) / 7
        c, n = math.cos(a), math.sin(a)
        s.beam((r * c, USPRING + r * n, face + 0.02), ((r + 0.11) * c, USPRING + (r + 0.11) * n, face + 0.02), 0.1, trim)
    for sx in (-1.0, 1.0):                         # the jamb trims down to the ground
        s.box((sx * (r + 0.055), USPRING / 2, face + 0.02), (0.1, USPRING, 0.05), trim, chamfer=0.0)
        if stone:
            s.box((sx * (r + 0.055), 0.14, face + 0.035), (0.14, 0.28, 0.08), "cut_stone_dark", chamfer=0.01)
    deep, mid = face - UWALL - UBACK, (face - UWALL + UBACK) / 2
    s.box((0.0, 0.012, (face + UBACK) / 2), (UOPEN_W - 0.02, 0.02, face - UBACK), "coal", chamfer=0.0)
    for sx in (-1.0, 1.0):
        s.box((sx * (UOPEN_W / 2 - 0.01), UOPEN_H / 2, mid), (0.02, UOPEN_H, deep + 0.02), "coal_light", chamfer=0.0)
    s.box((0.0, UOPEN_H / 2, UBACK - 0.03), (UOPEN_W, UOPEN_H, 0.06), "coal", chamfer=0.0)
    s.box((0.0, UOPEN_H + 0.03, mid), (UOPEN_W, 0.06, deep + 0.02), "coal_light", chamfer=0.0)
    s.box((0.0, UOPEN_H + 0.1, face + 0.025), (2 * UH, 0.14, 0.06), "frame", chamfer=0.0)     # the beam over the door
    if step == "iron":
        s.box((0.0, UOPEN_H + 0.1, face + 0.06), (2 * UH, 0.04, 0.012), "iron_dark", chamfer=0.0)
        for i in range(5):
            s.lump((-UH + 0.15 + i * (2 * UH - 0.3) / 4, UOPEN_H + 0.1, face + 0.07), 0.02, (1.0, 1.0, 0.6), "iron", oak_rng(i))
    if step != "wood" and "lantern" in globals():
        for sx in (-1.0, 1.0):
            lantern(s, (sx * (UOPEN_W / 2 + jamb / 2), 0.82, face + 0.2), arm=(0.0, -0.18), size=0.95)


def unl_side(s, step, deg, where):
    """A side or the back, drawn on the north face (+z): the body's wall skin, boards or panels, a lit window from the plank
    step on (not on the back, where the sign stands), iron bands on the iron step."""
    stone = UNL_LEVEL[step] >= 2
    face = UH
    if stone:
        stones(s, -UH, UH, 0.12, UG - 0.12, face, int(deg) + UNL_LEVEL[step], 4)
        for x in (-UH * 0.55, UH * 0.55):          # the timber frame the panels sit in
            s.box((x, UG / 2, face + 0.02), (0.08, UG, 0.04), "frame", chamfer=0.0)
        s.box((0.0, 0.14, face + 0.02), (2 * UH, 0.08, 0.04), "frame", chamfer=0.0)
    else:
        for j in range(1, 7):
            s.box((-UH + j * 2 * UH / 7, UG / 2, face + 0.003), (0.02, UG - 0.06, 0.01), "peg", chamfer=0.0)
    if step == "wood":                             # a cross brace, the shed's only trim
        s.beam((-UH * 0.85, 0.12, face + 0.02), (UH * 0.85, UG - 0.1, face + 0.02), 0.06, "frame")
    elif where != "back":
        lit_window(s, 0.0, UG * 0.55, face + 0.01, 0.24, 0.36)
    if step == "iron":
        for y in (0.42, UG - 0.22):
            s.box((0.0, y, face + 0.03), (2 * UH + 0.04, 0.07, 0.03), "iron_dark", chamfer=0.0)
            for i in range(4):
                s.lump((-UH + 0.2 + i * (2 * UH - 0.4) / 3, y, face + 0.05), 0.02, (1.0, 1.0, 0.6), "iron", oak_rng(i + 9))
    if step == "stone" and where == "east":        # a red banner on one side, the hall's own
        banner(s, UH * 0.62, UG - 0.08, face, long=0.62, wide=0.26)


def unl_posts(t, step):
    """The four corner posts: logs on field stones (plain) or the hall's own corner posts, proud of the top with a cap."""
    at = UH + 0.04
    if step == "wood":
        for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            t.cyl((cx * at, 0.0, cz * at), (cx * at, UDECK + 0.18, cz * at), 0.09, "frame", sides=9, chamfer=0.02)
            t.lump((cx * at, 0.04, cz * at), 0.15, (1.0, 0.45, 1.0), "stone", oak_rng(cx * 3 + cz))
        return
    corner_posts(t, at, 0.0, UG, UNL_LEVEL[step], feet=True, size=0.2)


def unl_roof(t, step):
    """The roof: a plank deck (plain and plank), flagstones (stone, iron); a rail, a parapet, pinnacles."""
    if step in ("wood", "plank"):
        t.box((0.0, UG + 0.06, 0.0), (2 * UH + 0.16, 0.12, 2 * UH + 0.16), "table", chamfer=0.0)
        for j in range(-3, 4):
            t.box((j * UH / 3.5, UDECK + 0.004, 0.0), (0.02, 0.01, 2 * UH + 0.1), "seam", chamfer=0.0)
    else:
        t.box((0.0, UG + 0.06, 0.0), (2 * UH + 0.2, 0.12, 2 * UH + 0.2), "cut_stone_dark", chamfer=0.0)
        oak.flagstones(t, 0.0, 0.0, 2 * UH - 0.1, 2 * UH - 0.1, UDECK, 0.03, 3, 3)
    if step != "wood":                              # the timber belt round the top of the foot
        t.box((0.0, UG - 0.04, 0.0), (2 * UH + 0.2, 0.16, 2 * UH + 0.2), "frame", chamfer=0.0)
    if step == "iron":
        def band(s):
            s.box((0.0, UG - 0.04, UH + 0.105), (2 * UH + 0.2, 0.05, 0.012), "iron_dark", chamfer=0.0)
        all_sides(t, band)
    if step == "plank":
        square_rail(t, UH + 0.02, UDECK, high=0.3, gap=0.55)
    elif step in ("stone", "iron"):
        battlements(t, UH + 0.06, UDECK - 0.02, 3)
    if step == "iron":
        for cx in (-1, 1):
            pinnacle(t, cx * (UH - 0.04), -(UH - 0.04), UDECK + 0.2, k=0.62)   # the back corners


def unl_crate(step):
    """The crate, hinged on its south low edge (its pivot), lying north of it (-z before the turn), tipped a little toward
    the hopper."""
    c = Shape(UNL + "_crate")
    colour = "frame" if step in ("wood", "plank") else "table"
    c.crate(0.0, 0.0, -0.3, 0.56, 0.6, 0.34, colour)
    if UNL_LEVEL[step] >= 2:                         # corner bands
        for sz in (-0.02, -0.58):
            c.box((0.0, 0.17, sz), (0.6, 0.05, 0.04), "iron_dark", chamfer=0.0)
    if step == "iron":
        for sx in (-0.29, 0.29):
            c.box((sx, 0.17, -0.3), (0.03, 0.36, 0.64), "iron_dark", chamfer=0.0)
    c.tip(14.0)                                      # the north end up: it leans into the hopper at rest
    return c


def unl_cradle(t, step):
    """What the crate rests on at its north end: a trestle of two short legs and a bar."""
    z = UCRATE[2] - 0.5
    y = UDECK + 0.2 + 0.5 * math.sin(math.radians(14.0)) - 0.02
    colour = "iron_dark" if step == "iron" else "frame"
    for sx in (-0.24, 0.24):
        t.box((sx, (UDECK + y) / 2, z), (0.06, y - UDECK, 0.06), colour, chamfer=0.0)
    t.box((0.0, y - 0.02, z), (0.56, 0.05, 0.07), colour, chamfer=0.0)
    t.box((0.0, UDECK + 0.2 - 0.03, UCRATE[2]), (0.5, 0.05, 0.06), "frame", chamfer=0.0)   # the hinge bar on the lip


def unl_sign(t, step):
    """A board leaning back on a post at the back of the roof. Returns its face's middle, after the turn to the south."""
    w, h = USIGN_SIZE
    z, y = -(UH - 0.3), UDECK + 0.95                # drawn before the turn: the back is -z, the front +z
    post = {"wood": "bark", "plank": "frame", "stone": "frame", "iron": "iron_dark"}[step]
    rim = {"wood": "frame", "plank": "frame", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]
    if step == "wood":
        t.cyl((0.0, UDECK, z - 0.12), (0.0, y - 0.1, z - 0.12), 0.05, post, sides=7, chamfer=0.0)
    else:
        t.box((0.0, (UDECK + y) / 2, z - 0.12), (0.09, y - UDECK, 0.09), post, chamfer=0.01)
        t.beam((0.0, UDECK + 0.02, z - 0.42), (0.0, y - 0.3, z - 0.14), 0.05, post)    # a strut behind it
    b = Shape("tmp")
    b.box((0.0, -0.02, 0.0), (w + 0.08, 0.04, h + 0.08), rim, chamfer=0.008)
    b.box((0.0, 0.004, 0.0), (w, 0.02, h), "plank", chamfer=0.0)
    if step == "iron":
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                b.box((sx * (w / 2 + 0.01), 0.008, sz * (h / 2 + 0.01)), (0.05, 0.02, 0.05), "iron", chamfer=0.0)
    b.tip(USIGN_TILT)                                # leans back: its top edge toward the back of the roof (before the turn)
    add_shape(t, b, (0.0, y, z))
    return (0.0, y + 0.015, -z)                     # after the turn: the back is +z


def build_unloader_hall(step):
    """(shapes, pivots, empties with their scales) of one step. Drawn with the front on +z (like the hall's sides), then the
    whole of it turned to face south."""
    t = Shape(UNL + "_frame")
    t.box((0.0, UG / 2, (UBACK - UH) / 2), (2 * UH, UG, UH + UBACK), WOOD if UNL_LEVEL[step] < 2 else "sand_cream", chamfer=0.0)
    f = Shape("tmp")
    unl_front(f, step)
    add_shape(t, f)
    for deg, where in ((90.0, "west"), (180.0, "back"), (270.0, "east")):     # where it ends after the turn to the south
        s = Shape("tmp")
        unl_side(s, step, deg, where)
        add_shape(t, turn_shape(s, deg))
    unl_posts(t, step)
    unl_roof(t, step)
    frustum_at(t, step)
    unl_cradle(t, step)
    sign_face = unl_sign(t, step)
    tread = oak.tread(UNL + "_tread", oak.straight(-0.4, 0.4), 1, 0.0, 0.8)
    tread.v = [(p[0], p[1], p[2] + UH - 0.2) for p in tread.v]   # items run +z here, so south after the turn: out
    if "frame_along" in globals():
        g = Shape("tmp")
        frame_along(g, oak.straight(-0.4, 0.4), 1, ends=(False, True), hubs=())
        add_shape(t, g, (0.0, 0.0, UH - 0.2))
    crate = unl_crate(step)
    for sh in (t, tread, crate):
        turn_shape(sh, 180.0)
    pivots = {UNL + "_frame": (0.0, 0.0, 0.0), UNL + "_tread": (0.0, 0.0, 0.0),
              UNL + "_crate": roty(UCRATE, 180.0), UNL + "_sign": sign_face}
    scales = {UNL + "_sign": (USIGN_SIZE[0], USIGN_SIZE[1], 1.0)}
    return [t, tread, crate], pivots, scales


def frustum_at(t, step):
    """The hopper (frustum is centred on the y axis, so it is drawn on a scratch shape and moved over the alcove)."""
    h = Shape("tmp")
    rim = "iron_dark" if UNL_LEVEL[step] >= 2 else "frame"
    frustum(h, 0.17, UDECK, 0.3, UDECK + 0.2, "iron_dark" if step == "iron" else "table")
    frustum(h, 0.31, UDECK + 0.17, 0.33, UDECK + 0.22, rim)
    h.box((0.0, UDECK + 0.05, 0.0), (0.3, 0.01, 0.3), "coal", chamfer=0.0)      # the dark throat
    add_shape(t, h, (0.0, 0.0, UHOP_Z))
