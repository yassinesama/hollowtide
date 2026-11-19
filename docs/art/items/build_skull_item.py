"""The skull on a belt (feel, 19 Nov, design for Yassine's Bone Clogger: "throws skulls onto belts as useless cargo ... the
skull chatters its jaw when it blocks an item"). A belt item like the others (build_belt_items.py): oak palette, lying on y 0,
about belt item size (0.4 m long), facing +z, the belt's way.

Two parts so world can chatter it:
- item_skull: the cranium, the eye holes, the nose hole, the upper teeth (the item's root, its origin on the ground under it)
- item_skull_jaw: the lower jaw, a child of item_skull, its joint at the hinge under the ears; rx opens it (positive drops the
  front), about 25 degrees open, snapped shut, a few times a second while it blocks an item

Headless:
  /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/items/build_skull_item.py
ITEMS_EXPORT=1 writes Art/Feel/items/item_skull.glb (never while unity/.build-lock exists). Always writes a picture of the
skull among planks on a straight plank belt, jaw shut and jaw open, into docs/playtest/2026-11-19-bone-clogger/.
"""
import math
import os
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
ITEM_OUT = REPO + "unity/Assets/Hollowtide/Art/Feel/items"
CONTENT = REPO + "unity/Assets/Hollowtide/Art/Models/oak/"
PICS = REPO + "docs/playtest/2026-11-19-bone-clogger/"

bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_missiles.py", "belts/build_belts.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="skull_item_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)

HINGE = (0.0, 0.07, -0.02)   # the jaw's joint, under the ears (before GROW)
GROW = 1.7                   # about 0.5 m long and 0.45 m high on the belt, the size of a plank stack


def oak_rng(seed):
    import random
    return random.Random(seed)


def skull_parts(name="item_skull"):
    s = Shape(name)
    s.lump((0.0, 0.15, -0.02), 0.13, (1.0, 0.95, 1.12), "bone_prop", oak_rng(1))          # the cranium
    s.box((0.0, 0.1, 0.1), (0.17, 0.09, 0.1), "bone_prop", chamfer=0.02)                   # the face under the brow
    s.box((0.0, 0.2, 0.09), (0.2, 0.035, 0.06), "bone_prop", chamfer=0.01)                 # the brow
    for sx in (-1.0, 1.0):
        s.lump((sx * 0.048, 0.15, 0.125), 0.035, (1.0, 1.0, 0.6), "coal", oak_rng(2))        # the eye holes
        s.lump((sx * 0.085, 0.09, 0.07), 0.03, (0.7, 1.0, 1.0), "bone_prop", oak_rng(3))     # cheek bones
    s.lathe((0.0, 0.11, 0.145), (0.0, 0.085, 0.152), [(0, 0.012), (1, 0.022)], "coal", sides=3, smooth=False)   # the nose hole
    for k in range(5):                                                                       # upper teeth
        x = (k - 2) * 0.024
        s.box((x, 0.055, 0.13 - abs(k - 2) * 0.008), (0.019, 0.028, 0.018), "petal_white", chamfer=0.003)
    j = Shape(name + "_jaw")                                                                 # in its own frame, from the hinge
    j.box((0.0, -0.02, 0.09), (0.15, 0.035, 0.09), "bone_prop", chamfer=0.012)
    for sx in (-1.0, 1.0):
        j.box((sx * 0.07, 0.0, 0.03), (0.025, 0.05, 0.08), "bone_prop", chamfer=0.006)       # the jaw's back arms up to the hinge
    for k in range(4):                                                                       # lower teeth
        x = (k - 1.5) * 0.026
        j.box((x, 0.012, 0.128 - abs(k - 1.5) * 0.008), (0.019, 0.024, 0.016), "petal_white", chamfer=0.003)
    for sh in (s, j):   # drawn at a real skull's size, then grown so it blocks the belt like a plank stack does
        sh.v = [tuple(c * GROW for c in v) for v in sh.v]
    piv = {name: (0.0, 0.0, 0.0), name + "_jaw": tuple(c * GROW for c in HINGE)}
    return [s, j], piv, {name + "_jaw": name}


def build(name="item_skull"):
    shapes, piv, kids = skull_parts(name)
    return assemble(shapes, bpy.data.materials["oak"], piv, kids), piv, kids


obs, PIV, KIDS = build()
print("item_skull tris", tris(obs), [o.name for o in obs])
if os.environ.get("ITEMS_EXPORT"):
    if os.path.exists(REPO + "unity/.build-lock"):
        raise SystemExit("unity/.build-lock is held: not exporting item_skull")
    os.makedirs(ITEM_OUT, exist_ok=True)
    oak.export(os.path.join(ITEM_OUT, "item_skull.glb"), obs)
    print("exported", os.path.join(ITEM_OUT, "item_skull.glb"))
    raise SystemExit(0)
for o in obs:
    bpy.data.objects.remove(o)

# ---------------------------------------------------------------- the picture: planks and skulls on a straight plank belt
exec(open(W + "ballista/stage.py").read(), globals())
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
deck = BEAM_TOP - 0.045 if "BEAM_TOP" in globals() else oak.TOP
ORDER = ["plank", "plank", "skull", "plank", "skull_open", "plank", "plank"]
N = len(ORDER)


def lay(obs_, gx):
    pts = [o.matrix_world @ Vector(c) for o in obs_ if o.type == "MESH" for c in o.bound_box]
    low = min(p.z for p in pts)
    for o in obs_:
        if o.parent is None:
            o.rotation_euler.z += math.radians(90.0)
            o.location.x -= gx
            o.location.z += deck - low


for j in range(N):
    frame, tread_ = build_straight("pic_belt_%d" % j)
    for sh in (frame, tread_):
        turned = [(-p[2], p[1], p[0]) for p in sh.v]
        sh.v = [(q[0] + j - (N - 1) / 2, q[1], q[2]) for q in turned]
    assemble([frame, tread_], bpy.data.materials["oak"], {}, {})
for j, name in enumerate(ORDER):
    gx = j - (N - 1) / 2
    if name.startswith("skull"):
        nm = "pic_skull_%d" % j
        o2, piv2, kids2 = build(nm)
        if name == "skull_open":
            pose(piv2, kids2, {nm + "_jaw": [("rx", 25.0)]})
    else:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=CONTENT + "item_%s.glb" % name)
        o2 = [o for o in bpy.data.objects if o not in before]
        for o in o2:
            o.name = "pic_%d_%s" % (j, o.name)
            if o.type == "MESH":
                for i in range(len(o.data.materials)):
                    o.data.materials[i] = bpy.data.materials["oak"]
    lay(o2, gx)

cam = sc.camera
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(40.0)
os.makedirs(PICS, exist_ok=True)
from bpy_extras.object_utils import world_to_camera_view
for tag, dist, res in (("close", 5.0, (1600, 700)), ("play", 46.0, (1920, 1080))):
    sc.render.resolution_x, sc.render.resolution_y = res
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    target = Vector(game_to_blender((0.0, 0.3, 0.0)))
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    pic = PICS + "skull_on_belt_%s.png" % tag
    sc.render.filepath = pic
    bpy.ops.render.render(write_still=True)
    if tag == "close":
        labels = []
        for j, name in enumerate(ORDER):
            if name.startswith("skull"):
                v = world_to_camera_view(sc, cam, Vector(game_to_blender((j - (N - 1) / 2, 0.3, 0.0))))
                labels.append("%s@%d" % ("skull, jaw shut" if name == "skull" else "jaw open (chatter)", int(v.x * sc.render.resolution_x)))
        subprocess.run(["python3", W + "wood-set/label_picture.py", pic, pic, "16"] + labels)
    print("wrote", pic)
