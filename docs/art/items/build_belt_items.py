"""Belt items (feel, 18 Nov, Yassine: arrows on belts stood upward, he wants them lying flat like a packet).

Each item is one file item_<name>.glb with one mesh of the same name, lying flat on y 0, long along z (the belt's way), about
0.6 m long like content's items. Arrows are a small tied bundle of the tower's own arrows (build_missiles.py), one look per
kind so they read apart at play distance:
- item_arrow_bundle (item arrow): five wooden arrows, pale sharpened points, red feathers
- item_stone_arrow_bundle (item stone_arrow): five stone arrows, grey leaf heads, white feathers
- item_iron_arrow_bundle (item iron_arrow): five iron arrows, dark blue bodkin points, teal feathers
- item_arrow_bundle_bundle (item arrow_bundle): a fat sheaf of nine stone arrows, three bands. World looks for
  item_<name>_bundle first, then item_<name>; the arrow packet already holds item_arrow_bundle, hence the double name.
- item_stick: four straight sticks tied together
- item_stone_point: three grey knapped points lying side by side on a scrap of hide
The palette colours are the item's own: world draws these with the plain palette (no item tint), or the kinds blur.

Headless:
  /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/items/build_belt_items.py
ITEMS_EXPORT=1 writes them into Art/Feel/items. Always writes a picture of every belt item on a plank belt from the game
camera into docs/playtest/2026-11-18-belt-items/.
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
IPICS = REPO + "docs/playtest/2026-11-18-belt-items/"

bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_missiles.py", "belts/build_belts.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="items_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)

KIND = {"arrow": "arrow", "stone_arrow": "stoneArrow", "iron_arrow": "ironArrow"}
SCALE = 0.86                     # 0.7 m arrows to about 0.6 m on the belt
GAP = 0.05                       # between shafts in a bundle
FAT = 1.5                        # a bundle drawn this much thicker across than the arrows it is made of


def band(s, z, half_w, high, colour="rope"):
    """A tie round a bundle: a flat band a little proud of it, with a knot on top."""
    s.box((0.0, high / 2, z), (2 * half_w + 0.02, high + 0.015, 0.035), colour, chamfer=0.006)
    s.lump((0.0, high + 0.012, z), 0.022, (1.0, 0.6, 1.0), colour, oak_rng(int(z * 100) + 7))


def oak_rng(seed):
    import random
    return random.Random(seed)


def bundle(name, kind, rows, bands):
    """Arrows of one kind lying along z, rows from the bottom up (count per row), tied with bands at these z."""
    s = Shape("item_" + name)
    long = MISSILES[kind][0] * SCALE
    r = MISSILES[kind][1] * SCALE
    y = r
    widest = 0.0
    for n in rows:
        for i in range(n):
            x = (i - (n - 1) / 2) * GAP
            missile(s, kind, (x, y, -long / 2), scale=SCALE)
        widest = max(widest, (n - 1) / 2 * GAP + r)
        y += GAP * 0.82
    top = y - GAP * 0.82 + r
    for z in bands:
        band(s, z, widest, top)
    s.v = [(p[0] * FAT, p[1] * FAT, p[2]) for p in s.v]   # chunkier across, the same length: it must read at play distance
    return s


def sticks():
    s = Shape("item_stick")
    for i, (x, y) in enumerate(((-0.045, 0.025), (0.0, 0.025), (0.045, 0.025), (0.0, 0.065))):
        z0, z1 = -0.28 + 0.02 * (i % 2), 0.28 - 0.015 * i
        s.cyl((x, y, z0), (x, y, z1), 0.022, "cut", sides=6, chamfer=0.0)
        s.lathe((x, y, z1), (x, y, z1 + 0.012), [(0, 0.022), (1, 0.022)], "plank", sides=6, smooth=False)   # the pale cut end
        s.lathe((x, y, z0 - 0.012), (x, y, z0), [(0, 0.022), (1, 0.022)], "plank", sides=6, smooth=False)
    for z in (-0.13, 0.13):
        band(s, z, 0.07, 0.09)
    return s


def points():
    """Three knapped points, lying flat with their tips forward, on a small scrap of hide."""
    s = Shape("item_stone_point")
    s.prism([(-0.2, -0.24), (0.2, -0.26), (0.23, 0.22), (-0.18, 0.25)], 0.0, 0.02, "sand_ochre")   # the hide
    s.v = [(-p[0], p[2], p[1]) for p in s.v]    # drawn upright: laid flat by a turn (its outline now in x, z)
    n0 = len(s.v)
    for i, x in enumerate((-0.11, 0.0, 0.11)):
        z0 = -0.18 + 0.04 * (i % 2)
        s.lathe((x, 0.05, z0), (x, 0.05, z0 + 0.36), [(0, 0.03), (0.3, 0.075), (1, 0.0)], "block", sides=4, smooth=False, angle=math.pi / 4)
    s.v = s.v[:n0] + [(p[0], 0.05 + (p[1] - 0.05) * 0.45, p[2]) for p in s.v[n0:]]   # knapped flat: a leaf, not a cone
    return s


SHAPES = {
    "arrow": lambda: bundle("arrow", "arrow", (3, 2), (-0.14, 0.12)),
    "stone_arrow": lambda: bundle("stone_arrow", "stoneArrow", (3, 2), (-0.14, 0.12)),
    "iron_arrow": lambda: bundle("iron_arrow", "ironArrow", (3, 2), (-0.14, 0.12)),
    "arrow_bundle": lambda: bundle("arrow_bundle", "stoneArrow", (4, 3, 2), (-0.18, -0.02, 0.14)),
    "stick": sticks,
    "stone_point": points,
}


FILE = {"arrow": "item_arrow_bundle", "stone_arrow": "item_stone_arrow_bundle", "iron_arrow": "item_iron_arrow_bundle",
        "arrow_bundle": "item_arrow_bundle_bundle", "stick": "item_stick", "stone_point": "item_stone_point"}


def build(name, export=False):
    s = SHAPES[name]()
    s.name = FILE[name]
    obs = assemble([s], bpy.data.materials["oak"], {s.name: (0.0, 0.0, 0.0)}, {})
    if export:
        os.makedirs(ITEM_OUT, exist_ok=True)
        oak.export(os.path.join(ITEM_OUT, FILE[name] + ".glb"), obs)
    print(FILE[name], "tris", tris(obs))
    return obs


if os.environ.get("ITEMS_EXPORT"):
    for n in SHAPES:
        for o in build(n, export=True):
            bpy.data.objects.remove(o)

# ---------------------------------------------------------------- the picture: every item on a straight plank belt
exec(open(W + "ballista/stage.py").read(), globals())
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"

ORDER = ["wood", "plank", "stick", "stone_point", "block", "stone", "arrow", "stone_arrow", "iron_arrow", "arrow_bundle"]
N = len(ORDER)
deck = BEAM_TOP - 0.045 if "BEAM_TOP" in globals() else oak.TOP


def place(obs, gx):
    """Lay an item at belt tile gx (the belt runs along game x, so the item turns a quarter), resting on the deck."""
    pts = [o.matrix_world @ Vector(c) for o in obs if o.type == "MESH" for c in o.bound_box]
    low = min(p.z for p in pts)
    for o in obs:
        if o.parent is None:
            o.rotation_euler.z += math.radians(90.0)
            o.location.x -= gx
            o.location.z += deck - low


for j in range(N):
    frame, tread = build_straight("pic_belt_%d" % j)
    for sh in (frame, tread):
        turn_shape_y = [(-p[2], p[1], p[0]) for p in sh.v]   # a quarter turn: along x
        sh.v = [(q[0] + j - (N - 1) / 2, q[1], q[2]) for q in turn_shape_y]
    assemble([frame, tread], bpy.data.materials["oak"], {}, {})
for j, name in enumerate(ORDER):
    gx = j - (N - 1) / 2
    if name in SHAPES:
        obs = build(name)
    else:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=CONTENT + "item_%s.glb" % name)
        obs = [o for o in bpy.data.objects if o not in before]
        for o in obs:
            if o.type == "MESH":
                for i, m in enumerate(o.data.materials):
                    o.data.materials[i] = bpy.data.materials["oak"]
    for o in obs:
        o.name = "pic_" + o.name
        if o.data is not None:
            o.data.name = "pic_" + o.data.name
    place(obs, gx)

sc.render.resolution_x, sc.render.resolution_y = 1920, 760
cam = sc.camera
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(40.0)
dist = 8.0
p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
d = Vector((0.0, math.cos(p), math.sin(p)))
target = Vector(game_to_blender((0.0, 0.3, 0.0)))
cam.location = target + d * dist
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
os.makedirs(IPICS, exist_ok=True)
pic = IPICS + "belt_items.png"
sc.render.filepath = pic
bpy.ops.render.render(write_still=True)
from bpy_extras.object_utils import world_to_camera_view
labels = []
for j, name in enumerate(ORDER):
    v = world_to_camera_view(sc, cam, Vector(game_to_blender((j - (N - 1) / 2, 0.3, 0.0))))
    short = {"stone_point": "point", "stone_arrow": "stone ar.", "iron_arrow": "iron ar.", "arrow_bundle": "sheaf"}.get(name, name)
    labels.append("%s@%d" % (short, int(v.x * sc.render.resolution_x)))
subprocess.run(["python3", W + "wood-set/label_picture.py", pic, pic, "16"] + labels)
print("wrote", pic)
