"""The open storehouse rack, 2 by 2 tiles, in its four steps (Yassine, 25 Nov night, card FTT-094; docs/briefs/BRIEF-storehouse.md):
"when we upgrade it, it changes the skin but also add one or two shelves". One shelf holds about 60 things, so the steps read
as shelves: plain 1 shelf, plank 2 shelves and a plank roof, stone 3 shelves on stone posts, iron 4 shelves in an iron frame.

The model holds no goods. It carries named empty spots the drawing code fills (card FTT-095), all facing south (-z, the camera):
  storehouse_open_shelf_1 .. _4  one per shelf, bottom first: the middle of the shelf's top. Its scale is the free box on that
                                 shelf in metres (x wide, y clear height, z deep), so the drawer lays the stock inside it.
  storehouse_open_sign           the middle of the sign's blank face, on its front; scale = the picture's size (x wide, y high).
Every step has the same one part (storehouse_open_frame) and the same spot names, so a step only swaps the file.

Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py, build_arrow_tower.py,
build_plank.py and build_building_steps.py (NO_BUILD = True; their kit is used: step_floor, step_post, step_wall, step_roof, slab,
BOARDS). storehouse_headless.py runs it and writes the four files and the pictures.
"""

NAME = "storehouse_open"
SHELVES = {"wood": 1, "plank": 2, "stone": 3, "iron": 4}
PX, PZ = 0.8, 0.56          # corner posts; the shelves run between them, open to the south and the north
SHELF_Y0, SHELF_GAP = 0.18, 0.5     # the top of the bottom shelf, then one shelf every half metre
CLEAR = 0.42                # the free height on a shelf
FREE = (1.5, CLEAR, 1.0)    # the free box on a shelf (x, y, z)
SIGN_AT, SIGN_SIZE = (0.0, None, -0.7), (0.5, 0.3)      # the sign stands on the front rail, over the top shelf, under the roof


def shelf_top(k):
    return SHELF_Y0 + k * SHELF_GAP


def open_shelf(s, y, step):
    """One shelf, its top at y: poles, boards, thick boards or a plate, on two rails along x."""
    for z in (-PZ, PZ):
        if step == "wood":
            s.cyl((-PX, y - 0.05, z), (PX, y - 0.05, z), 0.045, "frame", sides=8, chamfer=0.0)
        elif step == "iron":
            s.box((0.0, y - 0.04, z), (2 * PX, 0.07, 0.06), "iron_dark", chamfer=0.006)
        else:
            s.box((0.0, y - 0.045, z), (2 * PX + 0.04, 0.08, 0.07), "table", chamfer=0.01)
    deep = 2 * PZ + 0.08
    if step == "wood":          # rough poles laid across the rails
        n = 9
        for k in range(n):
            x = -PX + 0.08 + k * (2 * PX - 0.16) / (n - 1)
            s.cyl((x, y - 0.02, -deep / 2), (x, y - 0.02, deep / 2), 0.04, "bark" if k % 3 == 1 else "frame", sides=7, chamfer=0.0)
    elif step == "iron":        # a dark plate with a bright lip at the front and the back
        s.box((0.0, y - 0.012, 0.0), (2 * PX - 0.04, 0.024, deep), "iron_dark", chamfer=0.0)
        for z in (-deep / 2, deep / 2):
            s.box((0.0, y + 0.01, z), (2 * PX - 0.04, 0.03, 0.03), "iron", chamfer=0.0)
    else:                       # sawn boards along x, two shades in turn (stone's are the same boards, thicker)
        n, thick = (6, 0.03) if step == "plank" else (5, 0.045)
        w = deep / n
        for k in range(n):
            s.box((0.0, y - thick / 2, -deep / 2 + (k + 0.5) * w), (2 * PX - 0.02, thick, w - 0.02), BOARDS[k % 2], chamfer=0.0)


def rack_posts(s, high, step):
    """The four corner posts and what holds them square."""
    for x in (-PX, PX):
        for z in (-PZ, PZ):
            if step == "wood":
                s.cyl((x, 0.0, z), (x, high, z), 0.065, "frame", sides=9, chamfer=0.02)
                s.lump((x, 0.03, z), 0.1, (1.0, 0.45, 1.0), "stone", random.Random(int(7 + 10 * x + 3 * z)))
            elif step == "plank":
                step_post(s, x, z, high, "plank", wide=0.16)
            elif step == "stone":
                step_post(s, x, z, high, "stone", wide=0.24)
            else:
                s.box((x, high / 2, z), (0.09, high, 0.09), "iron_dark", chamfer=0.008)
                s.box((x, 0.03, z), (0.18, 0.06, 0.18), "iron_dark", chamfer=0.01)
    if step == "iron":          # the frame: rails all round at the top, an X on each end and on the back
        for z in (-PZ, PZ):
            s.box((0.0, high - 0.03, z), (2 * PX, 0.06, 0.06), "iron_dark", chamfer=0.004)
        for x in (-PX, PX):
            s.box((x, high - 0.03, 0.0), (0.06, 0.06, 2 * PZ), "iron_dark", chamfer=0.004)
            for k in range(SHELVES["iron"]):
                y0, y1 = shelf_top(k) - 0.05, shelf_top(k) + SHELF_GAP - 0.08
                s.beam((x, y0, -PZ), (x, y1, PZ), 0.03, "iron")
                s.beam((x, y0, PZ), (x, y1, -PZ), 0.03, "iron")
        for k in range(SHELVES["iron"]):
            y0, y1 = shelf_top(k) - 0.05, shelf_top(k) + SHELF_GAP - 0.08
            s.beam((-PX, y0, PZ), (PX, y1, PZ), 0.025, "iron")
        for x in (-PX, PX):     # rivet heads where the X crosses
            for z in (-PZ, PZ):
                for k in range(SHELVES["iron"]):
                    s.box((x, shelf_top(k) - 0.045, z), (0.11, 0.03, 0.11), "iron", chamfer=0.0)
    elif step == "wood":        # a pole brace on each end
        for x in (-PX, PX):
            s.beam((x, 0.08, -PZ), (x, high - 0.06, PZ), 0.035, "bark")
    elif step == "plank":       # board ends up to the top shelf
        for x in (-PX, PX):
            step_wall(s, (x, -PZ + 0.09), (x, PZ - 0.09), shelf_top(1) - 0.06, "plank")
    else:                       # a stone sill under each end
        for x in (-PX, PX):
            step_wall(s, (x, -PZ + 0.13), (x, PZ - 0.13), 0.14, "stone", thick=0.16, course=0.14, block=0.36)


def sign(s, y, step):
    """A blank board standing on two stubs over the front rail; the stored thing's picture goes on its face."""
    w, h = SIGN_SIZE
    x, _, z = SIGN_AT
    board = {"wood": "plank", "plank": "plank", "stone": "cut", "iron": "plank"}[step]
    rim = {"wood": "frame", "plank": "table", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]
    s.box((x, y, z), (w + 0.08, h + 0.08, 0.04), rim, chamfer=0.008)
    s.box((x, y, z - 0.012), (w, h, 0.03), board, chamfer=0.0)
    for dx in (-w / 2 + 0.06, w / 2 - 0.06):
        s.box((x + dx, y - h / 2 - 0.05, z + 0.08), (0.05, 0.12, 0.2), rim, chamfer=0.0)
    return (x, y, z - 0.03)


def build_storehouse_open(step):
    """(shapes, pivots of the empty spots and their scales) of one step."""
    s = Shape(NAME + "_frame")
    n = SHELVES[step]
    top = shelf_top(n - 1) + CLEAR + 0.08      # the top rail, just over the top shelf's free box
    if step != "wood":
        step_floor(s, 0.97, 0.05, step)
    rack_posts(s, top + (0.0 if step in ("wood", "iron") else 0.04), step)
    for k in range(n):
        open_shelf(s, shelf_top(k), step)
    if step == "wood":          # a front pole across the post tops, the sign stands on it
        s.cyl((-PX - 0.05, top, -PZ), (PX + 0.05, top, -PZ), 0.05, "frame", sides=8, chamfer=0.0)
    elif step == "plank":       # a plank lean-to, high at the front so the shelves stay open to the camera
        step_roof(s, -0.98, 0.98, (top + 0.42, -0.86), (top + 0.16, 0.86), "plank")
        for x in (-PX, PX):
            s.beam((x, top, -PZ), (x, top + 0.38, -0.82), 0.04, "table")
            s.beam((x, top, PZ), (x, top + 0.16, 0.82), 0.04, "table")
    elif step == "stone":       # slates on a timber
        s.box((0.0, top + 0.05, -PZ), (2 * PX + 0.3, 0.1, 0.12), "table", chamfer=0.01)
        step_roof(s, -1.0, 1.0, (top + 0.4, -0.86), (top + 0.14, 0.86), "stone")
        for x in (-PX, PX):         # timbers from the post tops up to the slates, so the roof sits on something
            s.beam((x, top, -PZ), (x, top + 0.36, -0.82), 0.05, "table")
            s.beam((x, top, PZ), (x, top + 0.15, 0.82), 0.05, "table")
    else:                       # metal sheets on the frame
        step_roof(s, -0.98, 0.98, (top + 0.34, -0.84), (top + 0.12, 0.84), "iron")
        for x in (-PX, PX):
            s.beam((x, top, -PZ), (x, top + 0.31, -0.8), 0.03, "iron_dark")
            s.beam((x, top, PZ), (x, top + 0.13, 0.8), 0.03, "iron_dark")
    face = sign(s, top + 0.03 + SIGN_SIZE[1] / 2, step)
    spots = {NAME + "_shelf_%d" % (k + 1): ((0.0, shelf_top(k), 0.0), FREE) for k in range(n)}
    spots[NAME + "_sign"] = (face, (SIGN_SIZE[0], SIGN_SIZE[1], 1.0))
    return [s], spots
