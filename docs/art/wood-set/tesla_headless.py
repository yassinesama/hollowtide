# The lightning tower's four steps (card lightning-tower-look), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/tesla_headless.py
# Builds wood, plank, stone and iron from build_oak.build_tesla_tower, refuses when a step's parts or joints differ from the
# wood model's, writes the four files where the game already reads them (wood and stone in Art/Models/oak, plank and iron in
# Art/Feel/wood-set), then the pictures: the four steps side by side (play camera, low, night) and each step from four sides.
# TESLA_PICS_ONLY=1 skips the export. TESLA_OUT_DIR=<folder> writes the four files there instead (while the build lock is held;
# then copy each with unity/tools/with-lock.sh --no-grant cp).
import os
import subprocess
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
ART = ROOT + "unity/Assets/Hollowtide/Art/"
PICS_DIR = ROOT + "docs/playtest/2026-11-26-lightning-tower/"
KIND = "tesla_tower"
FILES = {"wood": ART + "Models/oak/tesla_tower.glb", "plank": ART + "Feel/wood-set/tesla_tower_plank.glb",
         "stone": ART + "Models/oak/tesla_tower_stone.glb", "iron": ART + "Feel/wood-set/tesla_tower_iron.glb"}
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="tesla_"))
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


if not os.environ.get("TESLA_PICS_ONLY"):
    out = os.environ.get("TESLA_OUT_DIR")
    joints = {o.name: tuple(round(c, 4) for c in o.location) for o in make("wood")}
    clear()
    for step, path in FILES.items():
        obs = make(step)
        if {o.name: tuple(round(c, 4) for c in o.location) for o in obs} != joints:
            raise SystemExit("tesla_tower %s: the parts or joints differ from the wood model's" % step)
        oak.export(os.path.join(out, os.path.basename(path)) if out else path, obs)
        clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def stand(step, gx):
    for o in make(step):
        if o.parent is None:
            o.location.x += gx
        o.name = step + "_" + o.name
        if o.data is not None:
            o.data.name = step + "_" + o.data.name


os.makedirs(PICS_DIR, exist_ok=True)
cols = list(FILES)
gap = 2.6
xs = [((len(cols) - 1) / 2 - i) * gap for i in range(len(cols))]
clear()
for step, gx in zip(cols, xs):
    stand(step, gx)
for name, pitch, night in (("play", PITCH_46, False), ("low", 18.0, False), ("night", PITCH_46, True)):
    mood(night)
    sc.render.resolution_x, sc.render.resolution_y = 1900, 900
    camera(gap * 4.2, 1.5, pitch)
    p = PICS_DIR + "tesla_tower_%s.png" % name
    shoot(p)
    label(p, [(s, (gx, 3.4, 0.0)) for s, gx in zip(cols, xs)])
mood(False)
for step in cols:
    clear()
    stand(step, 0.0)
    sc.render.resolution_x, sc.render.resolution_y = 640, 760
    sides = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(7.5, 1.6, 30.0, yaw)
        p = PICS_DIR + "tesla_tower_%s_%s.png" % (step, side)
        shoot(p)
        subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "725", "%s %s@320" % (step, side)], check=True)
        sides.append(p)
    subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "tesla_tower_%s_sides.png" % step] + sides, check=True)
    for p in sides:
        os.remove(p)
print("PICTURES", PICS_DIR)
