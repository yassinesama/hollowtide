# The sawmill's four steps (card sawmill-model, FTT-298), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/sawmill_headless.py
# Builds wood, plank, stone and iron from build_gather_machines.build_sawmill, refuses when a step's parts or joints differ from
# the wood model's, writes the four files where the game reads them (Art/Feel/wood-set/saw_table*.glb), then the pictures at
# the play camera's pitch: the four steps side by side (day and night), and the wood and iron steps between two belts with an
# arrow tower beside them, from four sides, blade up and blade down, on light and dark ground.
# SAW_PICS_ONLY=1 skips the export. SAW_OUT_DIR=<folder> writes the four files there instead (while the build lock is held;
# then copy each with unity/tools/with-lock.sh --no-grant cp).
import math
import os
import subprocess
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
ART = ROOT + "unity/Assets/Hollowtide/Art/"
PICS_DIR = ROOT + "docs/playtest/2026-11-26-sawmill/"
KIND = "saw_table"
FILES = {"wood": ART + "Feel/wood-set/saw_table.glb", "plank": ART + "Feel/wood-set/saw_table_plank.glb",
         "stone": ART + "Feel/wood-set/saw_table_stone.glb", "iron": ART + "Feel/wood-set/saw_table_iron.glb"}
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="saw_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def make(step):
    shapes, piv, ch = building_step(KIND, step)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch)
    print("STEP", step, "tris", tris(obs), sorted(o.name for o in obs))
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


if not os.environ.get("SAW_PICS_ONLY"):
    out = os.environ.get("SAW_OUT_DIR")
    joints = {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in make("wood")}
    clear()
    for step, path in FILES.items():
        obs = make(step)
        if {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in obs} != joints:
            raise SystemExit("saw_table %s: the parts or joints differ from the wood model's" % step)
        oak.export(os.path.join(out, os.path.basename(path)) if out else path, obs)
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def stand(step, gx, gz=0.0, down=False, tag=None, sideways=False):
    """The model at a game spot; sideways turns it a quarter so its long side, with the wheel holes, faces south."""
    tag = tag or step
    root = bpy.data.objects.new(tag + "_root", None)
    sc.collection.objects.link(root)
    root.location = (-gx, -gz, 0.0)            # game x is Blender -x, game z is Blender -y
    root.rotation_euler.z = math.radians(90.0) if sideways else 0.0
    for o in make(step):
        if o.parent is None:
            o.parent = root
        if down and o.name == KIND + "_arm":
            o.location.z -= ARM_TRAVEL
        o.name = tag + "_" + o.name
        if o.data is not None:
            o.data.name = tag + "_" + o.data.name


def place(path, gx, gy, gz, tag):
    """A game model file, as the game has it, at a game spot."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    for o in set(bpy.data.objects) - before:
        o.name = tag + "_" + o.name
        if o.parent is None:
            o.location.x -= gx
            o.location.y -= gz
            o.location.z += gy


def neighbours():
    """Two belt tiles in and two out along z, a log riding in, a plank coming out, an arrow tower beside it."""
    for k, z in enumerate((-2.5, -1.5, 1.5, 2.5)):
        place(ART + "Models/oak/belt_straight.glb", 0.0, 0.0, z, "belt%d" % k)
    place(ART + "Models/oak/item_wood.glb", 0.0, oak.TOP, -1.7, "log_in")
    place(ART + "Models/oak/item_wood.glb", 0.0, BED_Y, -0.62, "log_bed")
    place(ART + "Models/oak/item_plank.glb", 0.0, BED_Y, 0.62, "plank_bed")
    place(ART + "Models/oak/item_plank.glb", 0.0, oak.TOP, 1.8, "plank_out")
    place(ART + "Feel/wood-set/arrow_tower.glb", -2.5, 0.0, 2.6, "tower")


os.makedirs(PICS_DIR, exist_ok=True)
cols = list(FILES)
gap = 2.6
xs = [((len(cols) - 1) / 2 - i) * gap for i in range(len(cols))]
clear()
for step, gx in zip(cols, xs):
    stand(step, -gx, sideways=True)
for name, night in (("day", False), ("night", True)):
    mood(night)
    sc.render.resolution_x, sc.render.resolution_y = 1900, 1000
    camera(gap * 4.0, 0.9, PITCH_46)
    p = PICS_DIR + "sawmill_steps_%s.png" % name
    shoot(p)
    label(p, [(s, (gx, 2.0, 0.0)) for s, gx in zip(cols, xs)])
close = []
mood(False)
for down in (False, True):           # close, the long side: the wheels in their holes, the bed, the blade up then down
    clear()
    stand("wood", 0.0, down=down, sideways=True)
    sc.render.resolution_x, sc.render.resolution_y = 1200, 900
    camera(3.6, 0.75, PITCH_46)
    p = PICS_DIR + "sawmill_close_%d.png" % down
    shoot(p)
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "860", "wood, blade %s@600" % ("down" if down else "up")], check=True)
    close.append(p)
subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "sawmill_close.png"] + close, check=True)
for p in close:
    os.remove(p)
for step in os.environ.get("SAW_SCENE_STEPS", "wood iron").split():
    for down in (False, True):
        for night in (False, True):
            clear()
            mood(night)
            stand(step, 0.0, down=down)
            neighbours()
            sc.render.resolution_x, sc.render.resolution_y = 900, 760
            sides = []
            pose = "blade down" if down else "blade up"
            for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
                camera(7.0, 0.7, PITCH_46, yaw)
                p = PICS_DIR + "sawmill_%s_%s.png" % (step, side)
                shoot(p)
                subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "725", "%s %s, %s@450" % (step, side, pose)], check=True)
                sides.append(p)
            out = PICS_DIR + "sawmill_%s_%s_%s.png" % (step, "down" if down else "up", "night" if night else "day")
            subprocess.run(["python3", W + "ballista/strip.py", out] + sides, check=True)
            for p in sides:
                os.remove(p)
mood(False)
print("PICTURES", PICS_DIR)
