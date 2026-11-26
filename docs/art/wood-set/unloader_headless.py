# The unloader gatehouse's four steps (card FTT-111), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/unloader_headless.py
# Writes unloader_hall.glb and unloader_hall_<plank|stone|iron>.glb into Art/Feel/wood-set, then the pictures: the four steps
# side by side next to the fire hall (play camera, low, night), and each step from four sides.
# UNL_PICS_ONLY=1 skips the export.
import os
import subprocess
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
OUT_DIR = ROOT + "unity/Assets/Hollowtide/Art/Feel/wood-set/"
PICS_DIR = ROOT + "docs/playtest/2026-11-26-unloader-hall/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_towers.py", "wood-set/build_levels.py",
          "wood-set/build_missiles.py", "wood-set/build_arrow_tower.py", "wood-set/build_plank.py", "wood-set/build_building_steps.py",
          "belts/build_belts.py", "main-base/build_main_base.py", "wood-set/build_unloader_hall.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="unl_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def make(step):
    shapes, pivots, scales = build_unloader_hall(step)
    empties = [UNL + "_sign"]
    obs = assemble(shapes, bpy.data.materials["oak"], pivots, {}, empties=empties)
    for ob in obs:
        if ob.name in scales:
            sx, sy, sz = scales[ob.name]
            ob.scale = (sx, sz, sy)          # game (x, y, z) to Blender (x, -z, y); the export turns it back
    print("STEP", step, "tris", tris(obs), sorted(o.name for o in obs))
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


if not os.environ.get("UNL_PICS_ONLY"):
    for step, file in UNL_FILES.items():
        obs = make(step)
        oak.export(OUT_DIR + file + ".glb", obs)
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def place(obs, prefix, gx, gz=0.0):
    for o in obs:
        if o.parent is None:
            o.location.x += gx
            o.location.y -= gz               # game z is Blender -y
        o.name = prefix + "_" + o.name
        if o.data is not None:
            o.data.name = prefix + "_" + o.data.name


os.makedirs(PICS_DIR, exist_ok=True)
steps = list(UNL_FILES)
gap = 2.8
xs = [((len(steps) - 1) / 2 - i) * gap for i in range(len(steps))]
for level in (1, 2, 3):                      # the four steps in front of the fire hall, one sheet per hall level
    clear()
    place(build_main_base(level)[0], "hall%d" % level, 0.0, 6.0)
    for step, gx in zip(steps, xs):
        place(make(step), step, gx)
    for name, pitch, night in (("play", PITCH_46, False), ("low", 22.0, False), ("night", PITCH_46, True)):
        if level != 2 and name != "play":
            continue
        mood(night)
        sc.render.resolution_x, sc.render.resolution_y = 1900, 1000
        camera(gap * 4.2, 1.6, pitch)
        p = PICS_DIR + "steps_hall%d_%s.png" % (level, name)
        shoot(p)
        label(p, [(s if s != "wood" else "plain", (gx, 1.0, 0.0)) for s, gx in zip(steps, xs)])
    mood(False)
for step in steps:
    clear()
    place(make(step), step, 0.0)
    sc.render.resolution_x, sc.render.resolution_y = 640, 560
    sides = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(5.6, 1.1, 24.0, yaw)
        p = PICS_DIR + "%s_%s.png" % (step, side)
        shoot(p)
        subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "525", "%s@320" % side], check=True)
        sides.append(p)
    subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "%s_sides.png" % step] + sides, check=True)
    for p in sides:
        os.remove(p)
