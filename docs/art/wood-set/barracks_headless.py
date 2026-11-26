# The barracks' two steps (card step-models), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/barracks_headless.py
# Writes barracks.glb and barracks_stone.glb into Art/Feel/wood-set, then the pictures: the old KayKit model beside the two new
# steps (play camera, low, night), and the old model and each new step from four sides. BARRACKS_PICS_ONLY=1 skips the export.
import os
import subprocess
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
OUT_DIR = ROOT + "unity/Assets/Hollowtide/Art/Feel/wood-set/"
PICS_DIR = ROOT + "docs/playtest/2026-11-26-step-models/"
OLD = ROOT + "unity/Assets/Hollowtide/Art/Models/kaykit-hexagon/building_barracks_blue.gltf"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py", "build_barracks.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="barracks_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
FILES = {"wood": NAME, "stone": NAME + "_stone"}


def make(step):
    obs = assemble(build_barracks(step), bpy.data.materials["oak"], {}, {})
    print("STEP", step, "tris", tris(obs), sorted(o.name for o in obs))
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


if not os.environ.get("BARRACKS_PICS_ONLY"):
    for step, file in FILES.items():
        oak.export(OUT_DIR + file + ".glb", make(step))
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def old_model(gx):
    """The KayKit barracks the game draws today, fitted to the 3 m footprint."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=OLD)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in new if o.type == "MESH" for v in o.data.vertices]
    wide = max(max(p.x for p in pts) - min(p.x for p in pts), max(p.y for p in pts) - min(p.y for p in pts))
    k = 3.0 / wide
    for o in new:
        if o.parent is None:
            o.scale = tuple(c * k for c in o.scale)
            o.location = (o.location.x * k + gx, o.location.y * k, o.location.z * k - min(p.z for p in pts) * k)


def stand(step, gx):
    if step == "today":
        old_model(gx)
        return
    for o in make(step):
        if o.parent is None:
            o.location.x += gx
        o.name = step + "_" + o.name
        if o.data is not None:
            o.data.name = step + "_" + o.data.name


os.makedirs(PICS_DIR, exist_ok=True)
cols = ["today", "wood", "stone"]
gap = 3.8
xs = [((len(cols) - 1) / 2 - i) * gap for i in range(len(cols))]
clear()
for step, gx in zip(cols, xs):
    stand(step, gx)
for name, pitch, night in (("play", PITCH_46, False), ("low", 22.0, False), ("night", PITCH_46, True)):
    mood(night)
    sc.render.resolution_x, sc.render.resolution_y = 1900, 800
    camera(gap * 3.0, 0.9, pitch)
    p = PICS_DIR + "barracks_%s.png" % name
    shoot(p)
    label(p, [({"today": "today (KayKit)", "wood": "new level 1", "stone": "new stone"}[s], (gx, 1.7, 0.0)) for s, gx in zip(cols, xs)])
mood(False)
for step in cols:
    clear()
    stand(step, 0.0)
    sc.render.resolution_x, sc.render.resolution_y = 640, 560
    sides = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(7.0, 0.9, 22.0, yaw)
        p = PICS_DIR + "barracks_%s_%s.png" % (step, side)
        shoot(p)
        subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "525", "%s@320" % side], check=True)
        sides.append(p)
    subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "barracks_%s_sides.png" % step] + sides, check=True)
    for p in sides:
        os.remove(p)
