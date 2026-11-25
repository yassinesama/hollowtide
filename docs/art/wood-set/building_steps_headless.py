# The looks of each building (wood, plank, stone, iron) side by side, in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/building_steps_headless.py -- [kinds]
# Pictures each kind at the play camera's angle, low and by night, each new step from four sides, and stone today beside the new one.
# STEPS_EXPORT="plank iron" also writes <kind>_<step>.glb for those steps into Art/Feel/wood-set, refused when the parts differ.
import os
import subprocess
import sys
import tempfile

import bpy
from mathutils import Vector

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
OUT_DIR = ROOT + "unity/Assets/Hollowtide/Art/Feel/wood-set/"
PICS_DIR = ROOT + "docs/playtest/2026-11-25-building-steps/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py", "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="steps_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
KINDS = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or list(STEP_BUILDS)


def make(kind, step):
    shapes, piv, ch = building_step(kind, step)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch)
    print("STEP", kind, step, "tris", tris(obs), [o.name for o in obs])
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


for step in os.environ.get("STEPS_EXPORT", "").split():
    for kind in KINDS:
        if step not in DRAWN.get(kind, STEPS[1:]):
            continue
        parts = {o.name: tuple(o.location) for o in make(kind, "wood")}
        clear()
        obs = make(kind, step)
        if {o.name: tuple(o.location) for o in obs} != parts:
            raise SystemExit("%s %s: the parts or joints differ from the wood model's" % (kind, step))
        oak.export(OUT_DIR + "%s_%s.glb" % (kind, step), obs)
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def stand(kind, step, gx):
    for o in make(kind, step):
        if o.parent is None:
            o.location.x += gx
        o.name = step + "_" + o.name
        if o.data is not None:
            o.data.name = step + "_" + o.data.name


os.makedirs(PICS_DIR, exist_ok=True)
for kind in KINDS:
    wide = WIDE.get(kind, 2.0)
    columns = COLUMNS.get(kind, STEPS)
    h = 1.0 if kind in ("tesla_tower", "catapult", "storehouse_rack", "outpost") else 0.4
    clear()
    gap = wide + 0.6
    xs = [((len(columns) - 1) / 2 - i) * gap for i in range(len(columns))]
    for step, gx in zip(columns, xs):
        stand(kind, step, gx)
    far = gap * 3.4
    for name, pitch, night in (("play", PITCH_46, False), ("low", 24.0, False), ("night", PITCH_46, True)):
        mood(night)
        sc.render.resolution_x, sc.render.resolution_y = 1900, 800
        camera(far, h, pitch)
        p = PICS_DIR + "%s_%s.png" % (kind, name)
        shoot(p)
        label(p, [(s, (gx, wide / 2 + 0.1, 0.0)) for s, gx in zip(columns, xs)])
    mood(False)
    if kind in PLAIN and kind not in DRAWN:
        clear()
        xs = [gap / 2, -gap / 2]
        for step, gx in zip(("stone today", "stone"), xs):
            stand(kind, step, gx)
        sc.render.resolution_x, sc.render.resolution_y = 1100, 700
        camera(far * 0.62, h, PITCH_46)
        p = PICS_DIR + "%s_stone_today.png" % kind
        shoot(p)
        label(p, [("today", (xs[0], wide / 2 + 0.1, 0.0)), ("proposed", (xs[1], wide / 2 + 0.1, 0.0))])
    for step in DRAWN.get(kind, STEPS[1:]):
        clear()
        stand(kind, step, 0.0)
        sc.render.resolution_x, sc.render.resolution_y = 640, 560
        sides = []
        for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
            camera(wide * 2.0 + (1.6 if h > 0.5 else 0.0), h, 22.0, yaw)
            p = PICS_DIR + "%s_%s_%s.png" % (kind, step, side)
            shoot(p)
            subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "525", "%s@320" % side], check=True)
            sides.append(p)
        subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "%s_%s_sides.png" % (kind, step)] + sides, check=True)
        for p in sides:
            os.remove(p)
