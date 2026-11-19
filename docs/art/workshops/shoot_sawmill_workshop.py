# Pictures of the closed sawmill workshop (feel, 19 Nov), headless:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/workshops/shoot_sawmill_workshop.py
# 1. sawmill_family.png: the main base level 1, today's saw table and the new workshop running, side by side.
# 2. sawmill_sides.png: the workshop idle and running with belts in from the left (west) and out the front (south), then in from the
#    back (north) and out the right (east).
# 3. sawmill_close.png: the second combination running, closer.
import math
import os
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-19-workshops/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_towers.py", "belts/build_belts.py",
          "main-base/build_main_base.py", "workshops/build_sawmill_workshop.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="workshop_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
exec(open(W + "ballista/stage.py").read(), globals())
try:
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"
bpy.context.scene.view_settings.view_transform = "Standard"
exec(open(W + "main-base/shoot_main_base.py").read(), globals())
os.makedirs(PICS, exist_ok=True)
DEG = dict(WS_SIDES)
SERIAL = [0]


def tag_all(obs, x, z=0.0):
    SERIAL[0] += 1
    n = SERIAL[0]
    for o in obs:
        if o.parent is None:
            o.location.x -= x                      # game x is Blender -x
            o.location.y -= z                      # game z is Blender -y
        if o.data is not None:
            o.data.name = "c%d_%s" % (n, o.data.name)
        o.name = "c%d_%s" % (n, o.name)


def side_belt(side, x, inward, pieces=2):
    for j in range(pieces):
        SERIAL[0] += 1
        frame, tread = build_straight("pic_belt_%d" % SERIAL[0])
        for s in (frame, tread):
            if inward:
                s.v = [roty(p, 180.0) for p in s.v]
            s.v = [(p[0], p[1], p[2] + 2.0 + j) for p in s.v]
            turn_shape(s, DEG[side])
            s.v = [(p[0] + x, p[1], p[2]) for p in s.v]
        assemble([frame, tread], bpy.data.materials["oak"], {}, {})


def item(kind, side, x, at=WS_F):
    """A real item model passing a hatch: half in, half out, lying along the way it travels."""
    SERIAL[0] += 1
    s = (oak.build_wood if kind == "log" else oak.build_plank)("pic_item_%d" % SERIAL[0])[0]
    s.v = [(p[0], p[1] + oak.TOP, p[2] + at) for p in s.v]
    turn_shape(s, DEG[side])
    s.v = [(p[0] + x, p[1], p[2]) for p in s.v]
    assemble([s], bpy.data.materials["oak"], {}, {})


def workshop(x, inside, outside, running):
    shapes, piv, ch, empties = build_workshop()
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    moves = {"sawmill_hatch_" + s: [("move", (0.0, HATCH_OPEN, 0.0))] for s in (inside, outside)}
    if not running:
        moves["sawmill_light"] = [("hide",)]
        moves["sawmill_dust"] = [("hide",)]
    else:
        moves["sawmill_blade"] = [("rz", 10.0)]
    pose(piv, ch, moves)
    if running:
        for o in obs:
            if o.name == "sawmill_light_at":
                l = bpy.data.lights.new("shoplight", "POINT")
                l.energy, l.color, l.shadow_soft_size = 120.0, (1.0, 0.62, 0.3), 0.3
                lo = bpy.data.objects.new("shoplight", l)
                bpy.context.scene.collection.objects.link(lo)
                lo.location = o.matrix_world.translation - Vector((x, 0.0, 0.0))
    tag_all(obs, x)
    side_belt(inside, x, True)
    side_belt(outside, x, False)
    if running:
        item("log", inside, x)
        item("log", inside, x, WS_F + 1.4)
        item("plank", outside, x)
        item("plank", outside, x, WS_F + 1.2)
        SERIAL[0] += 1                             # the log on the bench, being cut
        s = oak.build_wood("pic_bench_%d" % SERIAL[0])[0]
        s.v = [(p[2] + x + 0.45, p[1] + BENCH_Y, -p[0]) for p in s.v]
        assemble([s], bpy.data.materials["oak"], {}, {})
    return obs


def old_saw(x):
    shapes = oak.build_saw_table("saw_table", False)
    c = oak.MAKER / 2 - 0.1
    lantern(shapes[0], (c, 0.62, -c), post=False, size=1.4)
    piv = {k: v for k, v in oak.PIVOTS.items() if k.startswith("saw_table_")}
    tag_all(assemble(shapes, bpy.data.materials["oak"], piv, {}), x)


def labels(path, size, pairs):
    sc = bpy.context.scene
    from bpy_extras.object_utils import world_to_camera_view
    out = []
    for text, gx in pairs:
        v = world_to_camera_view(sc, sc.camera, Vector(game_to_blender((gx, 0.0, 0.0))))
        out.append("%s@%d" % (text, int(v.x * sc.render.resolution_x)))
    subprocess.run(["python3", W + "wood-set/label_picture.py", path, path, str(size)] + out)


_clear = clear


def clear():
    _clear()
    for o in list(bpy.data.objects):
        if o.name.startswith("shoplight"):
            bpy.data.objects.remove(o)


def pitch(dist):
    return 68.0 - 34.0 * (110.0 - dist) / 102.0


def family():
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1920, 900
    place_base(1, {}, -7.0)
    old_saw(-0.5)
    workshop(5.5, "w", "s", True)
    game_camera(game_to_blender((-0.5, 0.8, 0.5)), dist=17.0, pitch=pitch(17.0))
    p = PICS + "sawmill_family.png"
    shoot(p)
    labels(p, 22, (("main base level 1", -7.0), ("today", -0.5), ("new, running", 5.5)))


def sides():
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 2200, 900
    cells = ((-8.25, "w", "s", False), (-2.75, "w", "s", True), (2.75, "n", "e", False), (8.25, "n", "e", True))
    for x, i, o, run in cells:
        workshop(x, i, o, run)
    game_camera(game_to_blender((0.0, 0.8, 0.8)), dist=19.0, pitch=pitch(19.0))
    p = PICS + "sawmill_sides.png"
    shoot(p)
    labels(p, 20, (("idle: left in, front out", -8.25), ("running", -2.75),
                   ("idle: back in, right out", 2.75), ("running", 8.25)))


def close():
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    workshop(0.0, "n", "e", True)
    game_camera(game_to_blender((0.5, 0.8, 0.6)), dist=9.0, pitch=pitch(9.0))
    shoot(PICS + "sawmill_close.png")


jobs = os.environ.get("WS_JOB", "family,sides,close").split(",")
if "family" in jobs:
    family()
if "sides" in jobs:
    sides()
if "close" in jobs:
    close()
for o in list(bpy.data.objects):
    if o.name.startswith("shoplight"):
        bpy.data.objects.remove(o)
