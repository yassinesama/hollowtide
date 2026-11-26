# The open storehouse rack's four steps (card FTT-094), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/storehouse_headless.py
# Writes storehouse_open.glb and storehouse_open_<plank|stone|iron>.glb into Art/Feel/wood-set, then the pictures: the four steps
# side by side (play camera, low, night), empty and with stand-in logs on every shelf, and each step from four sides.
# STORE_PICS_ONLY=1 skips the export.
import os
import random
import subprocess
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
OUT_DIR = ROOT + "unity/Assets/Hollowtide/Art/Feel/wood-set/"
PICS_DIR = ROOT + "docs/playtest/2026-11-26-storehouse-open/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py", "build_storehouse_open.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="store_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
FILES = {"wood": NAME, "plank": NAME + "_plank", "stone": NAME + "_stone", "iron": NAME + "_iron"}


def make(step):
    shapes, spots = build_storehouse_open(step)
    obs = assemble(shapes, bpy.data.materials["oak"], {k: v[0] for k, v in spots.items()}, {}, empties=list(spots))
    for ob in obs:
        if ob.name in spots:
            sx, sy, sz = spots[ob.name][1]
            ob.scale = (sx, sz, sy)          # game (x, y, z) to Blender (x, -z, y); the export turns it back
    print("STEP", step, "tris", tris(obs), sorted(o.name for o in obs))
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


if not os.environ.get("STORE_PICS_ONLY"):
    for step, file in FILES.items():
        obs = make(step)
        oak.export(OUT_DIR + file + ".glb", obs)
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())
WOOD = oak.build_wood("stand_in")[0]


def stand(step, gx, full):
    """One step at gx; full lays stand-in log bundles on every shelf (pictures only: the game draws the real stock)."""
    obs = make(step)
    goods = Shape("goods_" + step)
    if full:
        rng = random.Random(3)
        for ob in obs:
            if ob.type == "EMPTY" and "_shelf_" in ob.name:
                _, y, _ = build_storehouse_open(step)[1][ob.name][0]
                for x in (-0.5, 0.0, 0.5):
                    for z in (-0.25, 0.25):
                        goods.merge(WOOD, (x + rng.uniform(-0.04, 0.04), y, z))
        obs += assemble([goods], bpy.data.materials["oak"], {}, {})
    for o in obs:
        if o.parent is None:
            o.location.x += gx
        o.name = step + "_" + o.name
        if o.data is not None:
            o.data.name = step + "_" + o.data.name


os.makedirs(PICS_DIR, exist_ok=True)
steps = list(FILES)
gap = 2.6
xs = [((len(steps) - 1) / 2 - i) * gap for i in range(len(steps))]
for full in (False, True):
    clear()
    for step, gx in zip(steps, xs):
        stand(step, gx, full)
    for name, pitch, night in (("play", PITCH_46, False), ("low", 22.0, False), ("night", PITCH_46, True)):
        mood(night)
        sc.render.resolution_x, sc.render.resolution_y = 1900, 800
        camera(gap * 3.4, 1.0, pitch)
        p = PICS_DIR + "steps_%s_%s.png" % ("full" if full else "empty", name)
        shoot(p)
        label(p, [(s if s != "wood" else "plain", (gx, 1.1, 0.0)) for s, gx in zip(steps, xs)])
    mood(False)
for step in steps:
    for full in (False, True):
        clear()
        stand(step, 0.0, full)
        sc.render.resolution_x, sc.render.resolution_y = 640, 560
        sides = []
        for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
            camera(5.4, 1.0, 22.0, yaw)
            p = PICS_DIR + "%s_%s.png" % (step, side)
            shoot(p)
            subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "525", "%s@320" % side], check=True)
            sides.append(p)
        subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "%s_%s_sides.png" % (step, "full" if full else "empty")] + sides, check=True)
        for p in sides:
            os.remove(p)
