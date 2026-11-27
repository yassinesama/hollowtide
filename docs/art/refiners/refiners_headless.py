# The four refiners with two lanes (card FTT-396), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/refiners/refiners_headless.py -- sawmill mason forge combiner
# For each kind: builds wood, plank, stone and iron from build_refiners.py, refuses when a step's parts or joints differ from
# the wood model's, writes the four files to Art/Feel/refiners, then the pictures in docs/playtest/2026-11-27-refiner-lanes:
#   <kind>_steps.png          the four steps side by side
#   <kind>_<step>_sides.png   four sides (south, east, north, west) with a straight belt on each lane, front and back,
#                             items riding in, being worked and out (south and north are square to the belts)
#   <kind>_path.png           close, from the east and from above the front: where the item enters, is worked, leaves
# REFINERS_PICS_ONLY=1 skips the export. REFINERS_OUT=<folder> writes the files there instead (while the build lock is held,
# then copy them in with unity/tools/with-lock.sh --no-grant cp). REFINERS_CULL=0 shows back faces (the game hides them).
import math
import os
import subprocess
import sys
import tempfile

import bpy
from mathutils import Vector

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
ART = ROOT + "unity/Assets/Hollowtide/Art/"
KINDS = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or ["sawmill", "mason", "forge", "combiner"]
OUT = ART + "Feel/refiners/"
ITEMS = ART + "Models/oak/"
BELT = ART + "Feel/belts/belt_straight.glb"
REFINER_PICS = ROOT + "docs/playtest/2026-11-27-refiner-lanes/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
exec(open(W + "refiners/build_refiners.py").read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="refiners_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
STEP_NAMES = STEPS_ALL

# what rides: (item file, z) in a working lane; the first half before the work point, the rest after
RIDING = {
    "sawmill": [("item_wood", 1.55), ("item_wood", 0.42), ("item_wood", 0.0), ("item_plank", -0.42), ("item_plank", -1.5)],
    "mason": [("item_stone", 1.55), ("item_stone", 0.42), ("item_stone", 0.0), ("item_block", -0.42), ("item_block", -1.5)],
    "forge": [("item_iron_ore", 1.55), ("item_coal", 0.6), ("item_iron_ore", 0.22), ("item_iron", -0.22), ("item_iron", -1.5)],
    "combiner": [("item_wood", 1.55), ("item_stone", 0.58), ("item_wood", 0.12), ("item_stone_arrow", -0.3), ("item_stone_arrow", -1.5)],
}
WORDS = {"sawmill": ("wood in", "sawn", "plank out"), "mason": ("stone in", "stamped", "block out"),
         "forge": ("ore and coal in", "in the fire, under the hammer", "iron out"),
         "combiner": ("wood and stone in", "pressed, then feathered", "arrows out")}


def pose(kind, objs, lane, at_work):
    """A lane's tools at work (the cut, the stamp, the hammer, the press down; wheels turned)."""
    if not at_work:
        return
    f = FILE[kind]
    get = lambda part: objs["%s_%s_%d" % (f, part, lane)]
    get("wheel").rotation_euler.x = math.radians(40.0)
    if kind == "sawmill":
        get("arm").location.z -= SAW_TRAVEL          # Blender z is game y
        get("blade").rotation_euler.x = math.radians(20.0)
    elif kind == "mason":
        get("stamp").location.z -= STAMP_TRAVEL
    elif kind == "forge":
        get("hammer").rotation_euler.x = math.radians(HAMMER_DOWN)    # game x is Blender -x: the head comes down
    elif kind == "combiner":
        get("press").location.z -= PRESS_TRAVEL
        get("feather").rotation_euler.x = math.radians(25.0)


def make(kind, step):
    shapes, empties, piv, ch = refiner_step(kind, step)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties)
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


def signature(obs):
    return {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in obs}


if not os.environ.get("REFINERS_PICS_ONLY"):
    out = os.environ.get("REFINERS_OUT") or OUT
    os.makedirs(out, exist_ok=True)
    for kind in KINDS:
        want = None
        for step in STEP_NAMES:
            clear()
            obs = make(kind, step)
            sig = signature(obs)
            want = want or sig
            if sig != want:
                raise SystemExit("%s %s: the parts or joints differ from the wood model's" % (kind, step))
            path = os.path.join(out, FILE[kind] + ("" if step == "wood" else "_" + step) + ".glb")
            oak.export(path, obs)
            print("EXPORT", path, "tris", tris(obs), "parts", len(obs))
    clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())
if os.environ.get("REFINERS_CULL", "1") == "1":
    for m in bpy.data.materials:
        m.use_backface_culling = True
os.makedirs(REFINER_PICS, exist_ok=True)


def stand(kind, step, gx=0.0, work=(True, False), tip="stone"):
    """The model at a game spot (game x is Blender -x, game z is Blender -y); work: each lane at work or at rest."""
    root = bpy.data.objects.new("%s_%s_root" % (kind, step), None)
    sc.collection.objects.link(root)
    root.location = (-gx, 0.0, 0.0)
    obs = make(kind, step)
    objs = {o.name: o for o in obs}
    for lane, at_work in enumerate(work, 1):
        pose(kind, objs, lane, at_work)
    for o in obs:
        if o.parent is None:
            o.parent = root
        if "_tip_" in o.name and not o.name.startswith("%s_tip_%s_" % (FILE[kind], tip)):
            o.hide_render = True
        o.name = "%s_%s_%s" % (kind, step, o.name)
        if o.data is not None:
            o.data.name = o.name
    return root


def place(path, gx, gy, gz, tag):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    for o in set(bpy.data.objects) - before:
        o.name = tag + "_" + o.name
        if o.parent is None:
            o.location.x -= gx
            o.location.y -= gz
            o.location.z += gy


def belts_and_items(kind, gx, lanes):
    """A straight belt on each lane, two tiles behind and two in front, and what rides along the lanes that work."""
    for lane, lx in enumerate(LANES, 1):
        for k, z in enumerate((2.0, 1.0, -1.0, -2.0)):
            place(BELT, gx + lx, 0.0, z, "belt_%s_%d_%d" % (kind, lane, k))
        if lane in lanes:
            for k, (item, z) in enumerate(RIDING[kind]):
                place(ITEMS + item + ".glb", gx + lx, BELT_TOP, z, "ride_%s_%d_%d" % (kind, lane, k))


def lanes_working(step):
    return (1, 2) if step == "iron" else (1,)


for kind in KINDS:
    # the four steps side by side, lane 1 at work, lane 2 at work only in iron
    clear()
    mood(False)
    gap = 3.0
    xs = [((len(STEP_NAMES) - 1) / 2 - i) * gap for i in range(len(STEP_NAMES))]
    for step, gx in zip(STEP_NAMES, xs):
        stand(kind, step, -gx, work=(True, step == "iron"))
        belts_and_items(kind, -gx, lanes_working(step))
    sc.render.resolution_x, sc.render.resolution_y = 1900, 900
    camera(gap * 3.4, 0.9, PITCH_46)
    p = REFINER_PICS + "%s_steps.png" % kind
    shoot(p)
    label(p, [(s + (" (2 lanes)" if s == "iron" else ""), (gx, 2.4, 0.0)) for s, gx in zip(STEP_NAMES, xs)])
    # four sides, with belts on both lanes, for the wood and the iron step
    for step in ("wood", "iron"):
        clear()
        mood(False)
        stand(kind, step, work=(True, step == "iron"))
        belts_and_items(kind, 0.0, lanes_working(step))
        sc.render.resolution_x, sc.render.resolution_y = 900, 760
        sides = []
        for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
            camera(6.2, 0.6, PITCH_46, yaw)
            q = REFINER_PICS + "%s_%s_%s.png" % (kind, step, side)
            shoot(q)
            subprocess.run(["python3", W + "wood-set/label_picture.py", q, q, "725", "%s %s, from the %s@450" % (kind, step, side)], check=True)
            sides.append(q)
        subprocess.run(["python3", W + "ballista/strip.py", REFINER_PICS + "%s_%s_sides.png" % (kind, step)] + sides, check=True)
        for q in sides:
            os.remove(q)
    # the item path, close: from the east (low, square across the lane) and from above the front
    clear()
    mood(False)
    stand(kind, "wood", work=(True, False))
    belts_and_items(kind, 0.0, (1,))
    shots = []
    for tag, dist, h, pitch, yaw in (("east", 3.6, 0.55, 18.0, -90.0), ("above", 3.6, 0.5, 58.0, 0.0)):
        sc.render.resolution_x, sc.render.resolution_y = 1100, 850
        camera(dist, h, pitch, yaw)
        q = REFINER_PICS + "%s_path_%s.png" % (kind, tag)
        shoot(q)
        lx = LANES[0]
        a, b, c = WORDS[kind]
        work_z = sum(WORK[kind].values()) / len(WORK[kind])
        label(q, [(a, (-lx, -0.62, 1.05)), (b, (-lx, -work_z, 1.75)), (c, (-lx, 0.62, 1.05))])
        shots.append(q)
    subprocess.run(["python3", W + "ballista/strip.py", REFINER_PICS + "%s_path.png" % kind] + shots, check=True)
    for q in shots:
        os.remove(q)
print("PICTURES", REFINER_PICS)
