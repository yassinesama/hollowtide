# The refiners as one belt line (card FTT-402), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/refiners/line_headless.py -- sawmill
# For each kind: builds wood, plank, stone and iron from build_line.py, refuses when a step's parts or joints differ from the
# wood model's, writes the four files (LINE_OUT=<folder>, default the scratchpad-free Art/Feel/refiners only with LINE_GAME=1),
# then the pictures in LINE_PICS (default docs/playtest/2026-11-27-refiner-line/):
#   <kind>_sides.png    four sides (south, east, north, west), a straight belt north and south, items riding in, worked, out
#   <kind>_game.png     from the play camera, beside his reference picture
#   <kind>_steps.png    the four steps side by side
# LINE_PICS_ONLY=1 skips the export.
import math
import os
import subprocess
import sys
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
ART = ROOT + "unity/Assets/Hollowtide/Art/"
KINDS = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or ["sawmill", "mason", "forge", "combiner"]
ITEMS = ART + "Models/oak/"
BELT = ART + "Feel/belts/belt_straight.glb"
LINE_PICS = os.environ.get("LINE_PICS") or ROOT + "docs/playtest/2026-11-27-refiner-line/"
REFERENCE = W + "reference/his-sawmill-reference-a-2026-11-27.png"     # his picture every kind is held against
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
exec(open(W + "refiners/build_line.py").read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="line_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)

# what rides: (item, z); before the blade, under it, after it
RIDING = {"sawmill": [("item_wood", 1.55), ("item_wood", 0.75), ("item_wood", 0.08), ("item_plank", -0.7), ("item_plank", -1.5)],
          "mason": [("item_stone", 1.55), ("item_stone", 0.75), ("item_stone", 0.1), ("item_block", -0.45), ("item_block", -1.5)],
          "forge": [("item_iron_ore", 1.55), ("item_coal", 0.78), ("item_iron_ore", 0.25), ("item_iron", -0.32), ("item_iron", -1.5)],
          "combiner": [("item_wood", 1.55), ("item_stone", 0.78), ("item_wood", 0.18), ("item_stone_arrow", -0.38), ("item_stone_arrow", -1.5)]}


def pose(kind, objs):
    """The work caught mid way: the carriage half through its run, the blade and the pulley turned, a slab on the chute."""
    f = FILE[kind]
    if kind == "sawmill":
        objs[f + "_blade"].rotation_euler.x = math.radians(9.0)
        objs[f + "_pulley"].rotation_euler.x = math.radians(30.0)
        objs[f + "_carriage"].location.y += CARRIAGE_TRAVEL * 0.45      # Blender y is game -z
        s = objs[f + "_slab"]
        s.location.x -= SLAB_MOVE[0] * 0.45                              # Blender x is game -x
        s.location.y -= SLAB_MOVE[2] * 0.45
        s.location.z += SLAB_MOVE[1] * 0.45
    elif kind == "mason":                # the stamp down on the stone, the rocker following (game z is Blender -y)
        objs[f + "_stamp"].location.z -= STAMP_TRAVEL
        objs[f + "_rocker"].rotation_euler.y = -math.radians(ROCK_DOWN)
        objs[f + "_grind"].rotation_euler.z = math.radians(20.0)
    elif kind == "forge":                # the hammer down on the iron, the bellows lifted
        objs[f + "_hammer"].rotation_euler.y = -math.radians(HAMMER_DOWN)
        objs[f + "_cam"].rotation_euler.y = -math.radians(25.0)
        objs[f + "_bellows"].rotation_euler.y = -math.radians(BELLOWS_UP)
    elif kind == "combiner":             # the press down on the shaft, the handle and the feather wheel turned
        objs[f + "_press"].location.z -= PRESS_TRAVEL
        objs[f + "_handle"].rotation_euler.z = math.radians(50.0)
        objs[f + "_feather"].rotation_euler.x = math.radians(25.0)
        for o in objs.values():
            if "_tip_" in o.name and not o.name.endswith("_tip_stone"):
                o.hide_render = True


def make(kind, step):
    shapes, empties, piv, ch = line_step(kind, step)
    return assemble(shapes, bpy.data.materials["oak"], piv, ch, empties)


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


def signature(obs):
    return {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in obs}


if not os.environ.get("LINE_PICS_ONLY"):
    out = os.environ.get("LINE_OUT")
    if not out:
        raise SystemExit("LINE_OUT=<folder> please (copy into unity/ through unity/tools/with-lock.sh --no-grant cp)")
    os.makedirs(out, exist_ok=True)
    for kind in KINDS:
        want = None
        for step in STEPS_ALL:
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
for m in bpy.data.materials:
    m.use_backface_culling = True
os.makedirs(LINE_PICS, exist_ok=True)


def stand(kind, step, gx=0.0):
    root = bpy.data.objects.new("%s_%s_root" % (kind, step), None)
    sc.collection.objects.link(root)
    root.location = (-gx, 0.0, 0.0)
    obs = make(kind, step)
    pose(kind, {o.name: o for o in obs})
    for o in obs:
        if o.parent is None:
            o.parent = root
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


def belts_and_items(kind, gx):
    """Two straight belts north of the entry and two south of the exit, and what rides."""
    for k, z in enumerate((2.5, 1.5, -1.5, -2.5)):
        place(BELT, gx, 0.0, z, "belt_%s_%d" % (kind, k))
    for k, (item, z) in enumerate(RIDING[kind]):
        place(ITEMS + item + ".glb", gx, BELT_TOP, z, "ride_%s_%d" % (kind, k))


for kind in KINDS:
    clear()
    mood(False)
    stand(kind, "wood")
    belts_and_items(kind, 0.0)
    # four sides, south and north square to the belt
    sc.render.resolution_x, sc.render.resolution_y = 900, 800
    sides = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(7.0, 0.7, PITCH_46, yaw)
        q = LINE_PICS + "%s_%s.png" % (kind, side)
        shoot(q)
        subprocess.run(["python3", W + "wood-set/label_picture.py", q, q, "760", "%s, from the %s@450" % (kind, side)], check=True)
        sides.append(q)
    subprocess.run(["python3", W + "ballista/strip.py", LINE_PICS + "%s_sides.png" % kind] + sides, check=True)
    for q in sides:
        os.remove(q)
    # the play camera, a little turned as in his picture, beside his reference at the same height
    sc.render.resolution_x, sc.render.resolution_y = 800, 682
    camera(5.2, 0.55, PITCH_46, -20.0)
    q = LINE_PICS + "%s_game_cam.png" % kind
    shoot(q)
    subprocess.run(["python3", W + "ballista/strip.py", LINE_PICS + "%s_game.png" % kind, q, REFERENCE], check=True)
    os.remove(q)
    # the four steps side by side
    clear()
    mood(False)
    gap = 2.6
    xs = [((len(STEPS_ALL) - 1) / 2 - i) * gap for i in range(len(STEPS_ALL))]
    for step, gx in zip(STEPS_ALL, xs):
        stand(kind, step, -gx)
        belts_and_items(kind, -gx)
    sc.render.resolution_x, sc.render.resolution_y = 1900, 900
    camera(gap * 3.6, 0.9, PITCH_46)
    p = LINE_PICS + "%s_steps.png" % kind
    shoot(p)
    label(p, [(s, (gx, 1.6, 0.0)) for s, gx in zip(STEPS_ALL, xs)])
print("PICTURES", LINE_PICS)
