"""The belt elevator (card FTT-383, his words 27 Nov: "a vertical elevator (just a plate that goes up and down, many plates
going up non stop like an escalator but vertical or slightly oblique), so that we can carry things up or down a cliff").
Design: card FTT-380, docs/design/belt-elevator/elevator.png.

It stands on two tiles of one straight belt line, the tile at the foot of a cliff and the tile on top. A wooden tower stands
against the cliff face; two chains run round a wheel at the foot and a wheel at the head, and flat plates hang level between
the chains, one thing on each plate. The tower is stacked by world from parts, so one set of files serves every cliff height:

  elevator_foot     the foot tile: the belt deck coming in, the tower's base and the foot wheel. Parts: <file>_frame,
                    <file>_tread (the scrolling band, the belt's own material), <file>_wheel (turns about x)
  elevator_middle   one tile of rise (1 m) of the tower, repeated. Part: <file>_frame
  elevator_head     the tile on top: the top of the tower, the head wheel and the belt deck going out. Parts: <file>_frame,
                    <file>_tread, <file>_wheel (turns about x)
  elevator_plate    one plate; world moves many of them round the chain loop. Part: <file> (one mesh)

Each file comes in the belt's four steps, named as the belt pieces are (Looks.json beltSteps): elevator_foot.glb (wood, the
start), elevator_foot_plank.glb, elevator_foot_stone.glb, elevator_foot_iron.glb, and so on; a step's parts carry the file
name (elevator_foot_stone_frame). The colours per step are belt_steps.py's FRAME maps and bands.

All parts are drawn in ONE frame, the elevator's: origin = the middle of the foot tile at the foot's ground, +z = along the
belt line toward the cliff (the way things go when it climbs), the cliff face at z = +0.5, the top tile's middle at
(0, H, 1). World places, for a cliff H tiles tall (1 to 4):
  foot at (0, 0, 0); middle k at (0, 0.5 + k, 0) for k = 0 .. H-2 (none when H = 1); head at (0, H, 0).
The tower is upright (his "vertical or slightly oblique": a lean would change with H and break the stacking).

The plate path (the plate's origin is the middle of its top face; a thing sits on it as on a belt deck, at the plate's
origin plus its usual lift, level all the way: the plate never tips):
  take   (0, TOP, ZU)            the foot: a thing slides off the incoming deck (it ends at z = DECK_END) onto the plate
  up     straight up to (0, H + TOP - R, ZU)
  over   half a circle round the head wheel's axle (0, H + TOP - R, ZC), over its top
  give   (0, H + TOP, ZC)        the top of that half circle: the thing slides off along +z onto the head deck (it starts
                                 at z = HEAD_DECK, at H + TOP, the belt's height)
  down   straight down at z = ZD to (0, TOP, ZD)
  under  half a circle under the foot wheel's axle (0, TOP, ZC) back to take
  loop length = 2 (H - R) + 2 pi R. Going down a cliff: the same loop backwards, take at give and give at take.
Both wheels turn so that their chain moves with the plates: angle speed = plate speed / R.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/build_elevator.py
Env: ELEVATOR_EXPORT = a folder for the glbs; ELEVATOR_PICS = the folder for the pictures (default
docs/playtest/2026-11-27-elevator); ELEVATOR_SHOTS = "sides" (a 3 tile elevator from four sides) and/or "steps" (the
steps side by side), default both.
"""
import math
import os

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"
_keep = {k: os.environ.pop(k, None) for k in ("STEPS_EXPORT", "STEPS_SHOTS")}
os.environ["STEPS_SHOTS"] = "none"                     # belt_steps.py only lends its tools: palette maps, bands, camera, items
exec(open(W + "belts/belt_steps.py").read(), globals())
for k, v in _keep.items():
    os.environ.pop(k, None)
    if v is not None:
        os.environ[k] = v

RISE = 1.0                      # one middle section: one tile of rise
ZU, ZD = -0.05, 0.29            # the chain's up run (away from the cliff) and down run (beside the cliff)
ZC, R = (ZU + ZD) / 2, (ZD - ZU) / 2    # the wheels' axle line and the chain's radius round them
PX = 0.40                       # the chains, either side of the plates
POST_X, POST_F, POST_B = 0.47, -0.22, 0.45   # the tower's corner posts
FOOT_TOP = 0.5                  # where the foot's tower ends and the first middle starts (the head's starts 0.5 under the top)
DECK_END = -0.2                 # the incoming deck ends here, clear of the plates going round the foot wheel
HEAD_DECK = 0.43                # the outgoing deck starts here, clear of the plates going down the back
FOOT_WHEEL = (0.0, TOP, ZC)
HEAD_WHEEL = (0.0, TOP - R, ZC)        # in the head's frame (its origin at the top of the cliff)
PLATE = (0.66, 0.24)            # a plate across and along


# ---------------------------------------------------------------- the plate path, for world and for the pictures

def loop_point(h, s):
    """The plate's origin at distance s along the loop from take, for a cliff h tall (elevator frame)."""
    up = h - R
    s %= 2 * up + 2 * math.pi * R
    if s < up:
        return (0.0, TOP + s, ZU)
    s -= up
    if s < math.pi * R:
        a = math.pi - s / R
        return (0.0, h + TOP - R + R * math.sin(a), ZC + R * math.cos(a))
    s -= math.pi * R
    if s < up:
        return (0.0, h + TOP - R - s, ZD)
    s -= up
    a = -s / R
    return (0.0, TOP + R * math.sin(a), ZC + R * math.cos(a))


# ---------------------------------------------------------------- the parts

def tower(s, y0, y1, ties=True, chain=None):
    """A stretch of the tower from y0 to y1: four corner posts, a cross brace on each side, the chain guides and the
    chains, a tie across the back, and iron pins into the cliff face. chain: the stretch the straight chain runs (round a
    wheel the chain is the wheel's own)."""
    mid, tall = (y0 + y1) / 2, y1 - y0
    c0, c1 = chain or (y0, y1)
    for sx in (-1.0, 1.0):
        for z in (POST_F, POST_B):
            s.box((sx * POST_X, mid, z), (0.07, tall, 0.07), "frame", chamfer=0.012)
        x = sx * (POST_X + 0.045)
        if tall > 0.4:
            s.cyl((x, y0 + 0.06, POST_F), (x, y1 - 0.06, POST_B), 0.02, "bark", sides=6, chamfer=0.0)
            s.cyl((x, y0 + 0.06, POST_B), (x, y1 - 0.06, POST_F), 0.02, "bark", sides=6, chamfer=0.0)
        for z in (ZU, ZD):
            s.box((sx * (PX + 0.04), (c0 + c1) / 2, z), (0.018, c1 - c0, 0.05), "iron_dark", chamfer=0.0)   # the guide the chain runs in
            n = max(1, int(round((c1 - c0) / 0.08)))
            for k in range(n):
                s.box((sx * PX, c0 + (k + 0.5) * (c1 - c0) / n, z), (0.016, 0.05, 0.028), "iron", chamfer=0.0)   # chain links
        for y in ((mid,) if tall > 0.4 else ()):
            s.box((sx * (PX + 0.075), y, (POST_F + POST_B) / 2), (0.05, 0.05, POST_B - POST_F), "frame", chamfer=0.01)   # holds the guides
            s.box((sx * POST_X, y + 0.2, (POST_B + 0.5) / 2 + 0.01), (0.04, 0.04, 0.5 - POST_B + 0.04), "iron_dark", chamfer=0.0)   # pinned to the cliff
    if ties:
        s.box((0.0, mid, POST_B), (2 * POST_X, 0.06, 0.05), "frame", chamfer=0.01)


def bearings(s, centre):
    """The beam each side that carries a wheel's axle, with an iron cap on the axle's end."""
    _, y, z = centre
    for sx in (-1.0, 1.0):
        s.box((sx * POST_X, y, (POST_F + POST_B) / 2), (0.06, 0.08, POST_B - POST_F), "frame", chamfer=0.012)
        s.cyl((sx * (POST_X + 0.03), y, z), (sx * (POST_X + 0.06), y, z), 0.045, "iron_dark", sides=8, chamfer=0.0)


def wheel(name):
    """Two chain wheels on one axle, built about the axle's middle; it turns about x. Dark spokes on the outer faces show it turn."""
    s = Shape(name)
    s.cyl((-POST_X - 0.03, 0.0, 0.0), (POST_X + 0.03, 0.0, 0.0), 0.03, "iron_dark", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        s.cyl((sx * (PX - 0.02), 0.0, 0.0), (sx * (PX + 0.02), 0.0, 0.0), R - 0.02, "frame", sides=14, chamfer=0.006, cap_colour="cut")
        s.cyl((sx * (PX - 0.035), 0.0, 0.0), (sx * (PX + 0.035), 0.0, 0.0), 0.05, "iron_dark", sides=8, chamfer=0.0)
        for k in range(10):
            a = 2 * math.pi * k / 10
            c, n = math.cos(a), math.sin(a)
            s.cyl((sx * PX, n * (R - 0.04), c * (R - 0.04)), (sx * PX, n * (R + 0.012), c * (R + 0.012)), 0.013, "iron", sides=5, chamfer=0.0)
        for k in range(0, 16, 2):                         # the chain round it, turning with it
            a0, a1 = 2 * math.pi * k / 16, 2 * math.pi * (k + 1) / 16
            s.cyl((sx * PX, math.sin(a0) * R, math.cos(a0) * R), (sx * PX, math.sin(a1) * R, math.cos(a1) * R), 0.012, "iron", sides=5, chamfer=0.0)
        for k in range(3):
            a = 2 * math.pi * k / 3 + 0.3
            x = sx * (PX + 0.024)
            s.cyl((x, 0.0, 0.0), (x, math.sin(a) * (R - 0.04), math.cos(a) * (R - 0.04)), 0.014, "iron_dark", sides=5, chamfer=0.0)
    return s


def build_foot(name):
    frame = Shape(name + "_frame")
    path = oak.straight(-HALF, DECK_END)
    side_beams(frame, path, 1)
    sleeper(frame, path, 0.35)
    for sx in (-1.0, 1.0):                                # the sills the tower stands on, stone pads under the posts
        frame.box((sx * POST_X, 0.035, (POST_F + POST_B) / 2), (0.09, 0.07, POST_B - POST_F + 0.12), "bark", chamfer=0.015)
        for z in (POST_F, POST_B):
            frame.box((sx * POST_X, 0.02, z), (0.14, 0.04, 0.12), "stone", chamfer=0.012)
    frame.box((0.0, 0.035, POST_B), (2 * POST_X, 0.07, 0.08), "bark", chamfer=0.015)
    frame.box((0.0, 0.025, ZC), (0.7, 0.03, 0.46), "peg", chamfer=0.006)          # the tray under the plates' turn
    tower(frame, 0.07, FOOT_TOP, chain=(TOP, FOOT_TOP))
    bearings(frame, FOOT_WHEEL)
    tread = deck_tread(name + "_tread", path, 1, 0.0, DECK_END + HALF)
    return [frame, tread, wheel(name + "_wheel")], {name + "_wheel": FOOT_WHEEL}


def build_middle(name):
    frame = Shape(name + "_frame")
    tower(frame, 0.0, RISE)
    return [frame], {}


def build_head(name):
    frame = Shape(name + "_frame")
    top = TOP + 0.22
    tower(frame, -FOOT_TOP, top, ties=False, chain=(-FOOT_TOP, TOP - R))
    frame.box((0.0, -FOOT_TOP + 0.25, POST_B), (2 * POST_X, 0.06, 0.05), "frame", chamfer=0.01)   # a back tie under the deck
    for sx in (-1.0, 1.0):
        frame.box((sx * POST_X, top + 0.03, (POST_F + POST_B) / 2), (0.09, 0.06, POST_B - POST_F + 0.1), "frame", chamfer=0.015)
        for z in (POST_F, POST_B):
            frame.box((sx * POST_X, top + 0.07, z), (0.09, 0.025, 0.09), "iron_dark", chamfer=0.004)
        frame.box((sx * POST_X, 0.03, (POST_B + 0.85) / 2), (0.08, 0.06, 0.85 - POST_B), "frame", chamfer=0.015)   # lies on the cliff top
        frame.box((sx * POST_X, 0.02, 0.82), (0.14, 0.04, 0.12), "stone", chamfer=0.012)
    bearings(frame, HEAD_WHEEL)
    path = oak.straight(HEAD_DECK, 1.0 + HALF)
    side_beams(frame, path, 1)
    for u in (0.35, 0.82):
        sleeper(frame, path, u)
    tread = deck_tread(name + "_tread", path, 1, HEAD_DECK - HALF, 1.0)
    return [frame, tread, wheel(name + "_wheel")], {name + "_wheel": HEAD_WHEEL}


def build_plate(name):
    """One plate: a plank board, a low lip each side, cleats under it, iron hangers out to the chains. Origin: its top face."""
    s = Shape(name)
    w, d = PLATE
    s.box((0.0, -0.016, 0.0), (w, 0.032, d), "cut", chamfer=0.008)
    for z in (-0.07, 0.07):
        s.box((0.0, -0.042, z), (w - 0.06, 0.02, 0.035), "frame", chamfer=0.004)
    for sx in (-1.0, 1.0):
        s.box((sx * (w / 2 - 0.01), 0.012, 0.0), (0.02, 0.026, d), "frame", chamfer=0.004)
        s.box((sx * (PX - 0.03), -0.016, 0.0), (0.07, 0.022, 0.05), "iron_dark", chamfer=0.0)
        s.cyl((sx * (PX - 0.01), -0.016, 0.0), (sx * (PX + 0.012), -0.016, 0.0), 0.02, "iron", sides=6, chamfer=0.0)
    return [s], {}


PARTS = (("elevator_foot", build_foot), ("elevator_middle", build_middle), ("elevator_head", build_head), ("elevator_plate", build_plate))
SUFFIX = {"wood": "", "plank": "_plank", "stone": "_stone", "iron": "_iron"}


def step_band(step):
    """Point the belt's tread material (oak_tread, the name world scrolls) at this step's band picture."""
    tex = next(n for n in bpy.data.materials["oak_tread"].node_tree.nodes if n.type == "TEX_IMAGE")
    tex.image = next(n for n in TREADS[step].node_tree.nodes if n.type == "TEX_IMAGE").image


def export(folder):
    os.makedirs(folder, exist_ok=True)
    tex = next(n for n in bpy.data.materials["oak_tread"].node_tree.nodes if n.type == "TEX_IMAGE")
    wood = tex.image
    for step in STEPS:
        step_band(step)
        for base, build in PARTS:
            name = base + SUFFIX[step]
            shapes, piv = build(name)
            obs = assemble(recolour(shapes, step), MAT, piv, {})
            oak.export(os.path.join(folder, name + ".glb"), obs)
            print(name, "tris", tris(obs), "parts", " ".join(sorted(o.name for o in obs)))
            for o in obs:
                bpy.data.objects.remove(o)
    tex.image = wood


# ---------------------------------------------------------------- the pictures

def place(build, step, at, yaw=0.0):
    """A fresh copy of a part (build returns shapes and pivots) in the step's colours with its origin at game point at."""
    count[0] += 1
    shapes, piv = build()
    obs = assemble(recolour(shapes, step), MAT, piv, {})
    holder = bpy.data.objects.new("p%d" % count[0], None)
    bpy.context.scene.collection.objects.link(holder)
    holder.location = Vector(game_to_blender(at))
    holder.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    for o in obs:
        o.name = "p%d_%s" % (count[0], o.name)
        if o.data is not None:
            o.data.name = o.name
            if o.data.materials and o.data.materials[0].name == "oak_tread":
                o.data.materials[0] = TREADS[step]
        if o.parent is None:
            o.parent = holder
    return obs


def thing(kind, at):
    """A thing standing level on a plate or a deck whose top is at game point at."""
    x, y, z = at
    p = Vector(game_to_blender((x, y + 0.075, z)))
    if kind == "log":
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.07, depth=0.32, location=p)
        o = bpy.context.object
        o.rotation_euler = (0.0, math.radians(90), 0.0)
        o.data.materials.append(item_material("log", C["bark"]))
    elif kind == "block":
        bpy.ops.mesh.primitive_cube_add(size=0.17, location=p + Vector((0, 0, 0.01)))
        o = bpy.context.object
        o.data.materials.append(item_material("block", C["block"]))
    else:
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=p)
        o = bpy.context.object
        o.scale = (0.26, 0.09, 0.07)
        o.data.materials.append(item_material("bar", C["copper"]))
    return o


def cliff(x0, x1, h, z1=6.0):
    """The high ground: a block from the cliff face (z = 0.5) back to z1, h tall, rock face, grass on top."""
    for name, y0, y1, colour in (("rock", 0.0, h - 0.04, (0.46, 0.40, 0.34)), ("grass_top", h - 0.04, h, (0.30, 0.45, 0.20))):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=game_to_blender(((x0 + x1) / 2, (y0 + y1) / 2, (0.5 + z1) / 2)))
        o = bpy.context.object
        o.scale = (x1 - x0, z1 - 0.5, y1 - y0)
        o.data.materials.append(item_material(name, colour))


def elevator(step, x, h, kinds):
    """One elevator h tall at x, its plates round the loop, a thing on every plate going up, belts in and out."""
    s = SUFFIX[step]
    place(lambda: build_foot("elevator_foot" + s), step, (x, 0.0, 0.0))
    for k in range(h - 1):
        place(lambda: build_middle("elevator_middle" + s), step, (x, FOOT_TOP + k, 0.0))
    place(lambda: build_head("elevator_head" + s), step, (x, float(h), 0.0))
    loop = 2 * (h - R) + 2 * math.pi * R
    n = int(loop / 0.55)
    for i in range(n):
        d = (i + 0.3) * loop / n
        p = loop_point(h, d)
        place(lambda: build_plate("elevator_plate" + s), step, (x + p[0], p[1], p[2]))
        if d < h - R:                                    # on the way up
            thing(kinds[i % len(kinds)], (x, p[1], p[2]))
    for z in (-1.0, -2.0):
        place(lambda: (build_straight("belt_straight"), {}), step, (x, 0.0, z))
    for z in (2.0, 3.0):
        place(lambda: (build_straight("belt_straight"), {}), step, (x, float(h), z))
    thing(kinds[0], (x, TOP, -1.3))
    thing(kinds[-1], (x, TOP, -0.35))
    thing(kinds[0], (x, h + TOP, 0.9))
    thing(kinds[-1], (x, h + TOP, 2.4))


def shots(pics, which):
    sc = bpy.context.scene
    ground(SUMMER)
    if "sides" in which:
        cliff(-3.0, 3.0, 3)
        elevator("wood", 0.0, 3, ("log", "block", "bar"))
        target = game_to_blender((0.0, 1.5, 0.4))
        for side, yaw in (("south", 0.0), ("east", 90.0), ("north", 180.0), ("west", 270.0)):
            game_camera(target, 9.0, yaw)
            shoot(pics + "elevator_%s.png" % side)
        for part, y in (("foot", 0.3), ("head", 3.0)):                 # close, from the east: the plates round each wheel
            game_camera(game_to_blender((0.0, y, 0.2)), 3.2, 90.0)
            shoot(pics + "elevator_%s_close.png" % part)
        clear()
    if "steps" in which:
        cliff(-5.0, 5.0, 3)
        for i, step in enumerate(STEPS):
            x = -3.3 + 2.2 * i
            elevator(step, x, 3, ("log", "block", "bar"))
            label(step, x + 0.7, -2.8)
        game_camera(game_to_blender((0.0, 1.5, 0.2)), 15.0, 0.0)
        shoot(pics + "elevator_steps.png")
        game_camera(game_to_blender((0.0, 1.5, 0.2)), 15.0, 35.0)
        shoot(pics + "elevator_steps_turned.png")
        clear()


if os.environ.get("ELEVATOR_EXPORT"):
    export(os.environ["ELEVATOR_EXPORT"])
_which = os.environ.get("ELEVATOR_SHOTS", "sides steps").split()
if _which and _which != ["none"]:
    _pics = os.environ.get("ELEVATOR_PICS", REPO + "/docs/playtest/2026-11-27-elevator") + "/"
    os.makedirs(_pics, exist_ok=True)
    shots(_pics, _which)
