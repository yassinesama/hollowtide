# The four looks of each tower (wood, plank, stone, iron) side by side, in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/plank_headless.py -- [kinds]
# Pictures each kind at the play camera's angle, close by day and by night, and the plank step from four sides. With PLANK_EXPORT=1 also
# writes Art/Feel/wood-set/<kind>_plank.glb (build_plank.py; same part names and joints as the wood tower).
import math
import os
import subprocess
import sys
import tempfile

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
FEEL = ROOT + "unity/Assets/Hollowtide/Art/Feel/"
PLANK_PICS = ROOT + "docs/playtest/2026-11-25-tower-steps/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py", "build_plank.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="plank_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)
KINDS = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or list(PLANK)
STEPS = ("wood", "plank", "stone", "iron")


def make(kind, step):
    shapes, piv, ch, empties = PLANK[kind]() if step == "plank" else LEVELS[kind]({"wood": 1, "stone": 2, "iron": 3}[step])
    frame = shapes[0]
    low = [p for p in frame.v if p[1] < 0.35]
    lantern(frame, (min(p[0] for p in low) + 0.02, 0.78, min(p[2] for p in low) + 0.02), size=1.4)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    top = max((o.matrix_world @ Vector(c)).z for o in obs if o.type == "MESH" for c in o.bound_box)
    print("STEP", kind, step, "tris", tris(obs), "height %.2f" % top)
    return obs, piv, ch


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


if os.environ.get("PLANK_EXPORT"):
    for kind in KINDS:
        obs, _, _ = make(kind, "plank")
        parts = {o.name for o in obs}
        oak.export(FEEL + "wood-set/%s_plank.glb" % kind, obs)
        clear()
        obs, _, _ = make(kind, "wood")
        missing = {o.name for o in obs} ^ parts
        clear()
        if missing:
            raise SystemExit("%s: the plank step's parts differ from the wood tower's: %s" % (kind, sorted(missing)))

exec(open(W + "ballista/stage.py").read(), globals())
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
bpy.data.objects["ground"].scale = (8.0, 8.0, 1.0)


def stand(kind, step, gx):
    obs, piv, ch = make(kind, step)
    pose(piv, ch, AIMS[kind])
    for o in obs:
        if o.parent is None:
            o.location.x += gx
        o.name = step + "_" + o.name
        if o.data is not None:      # assemble() removes meshes by part name, so each tower's meshes get their own
            o.data.name = step + "_" + o.data.name


def mood(night):
    by_type = lambda tree, kind: next(n for n in tree.nodes if n.type == kind)
    g = by_type(bpy.data.objects["ground"].data.materials[0].node_tree, "BSDF_PRINCIPLED")
    g.inputs["Base Color"].default_value = (0.035, 0.05, 0.06, 1.0) if night else (0.19, 0.42, 0.13, 1.0)
    bgn = by_type(sc.world.node_tree, "BACKGROUND")
    bgn.inputs[0].default_value = (0.25, 0.32, 0.55, 1.0) if night else (1.0, 1.0, 1.0, 1.0)
    bgn.inputs[1].default_value = 0.34 if night else 0.62
    sun = bpy.data.objects["sun"].data
    sun.energy = 0.8 if night else 2.2
    sun.color = (0.65, 0.75, 1.0) if night else (1.0, 1.0, 1.0)


def camera(dist, h, pitch, yaw=0.0):
    """Pitch degrees down, from the south turned yaw degrees, 40 degrees tall view."""
    p, a = math.radians(pitch), math.radians(yaw)
    d = Vector((math.sin(a) * math.cos(p), math.cos(a) * math.cos(p), math.sin(p)))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    cam.location = Vector((0.0, 0.0, h)) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def label(path, items):
    rx, ry = sc.render.resolution_x, sc.render.resolution_y
    for text, at in items:
        v = world_to_camera_view(sc, cam, Vector(at))
        y = min(int((1.0 - v.y) * ry) + 8, ry - max(14, rx // 45) - 12)
        subprocess.run(["python3", W + "wood-set/label_picture.py", path, path, str(y), "%s@%d" % (text, int(v.x * rx))], check=True)


PITCH_46 = 68.0 - 34.0 * (110.0 - 46.0) / 102.0     # the play camera's pitch 46 m away
os.makedirs(PLANK_PICS, exist_ok=True)
for kind in KINDS:
    clear()
    gap = 3.3
    xs = [(1.5 - i) * gap for i in range(4)]            # Blender x runs left from the south: wood first on the left
    for step, gx in zip(STEPS, xs):
        stand(kind, step, gx)
    shots = []
    for name, dist, h, pitch, night in (("play", 11.5, 1.3, PITCH_46, False), ("low", 11.0, 1.5, 24.0, False), ("night", 11.5, 1.3, PITCH_46, True)):
        mood(night)
        sc.render.resolution_x, sc.render.resolution_y = 1900, 900
        camera(dist, h, pitch)
        p = PLANK_PICS + "%s_%s.png" % (kind, name)
        shoot(p)
        label(p, [(s, (gx, 1.15, 0.0)) for s, gx in zip(STEPS, xs)])
        shots.append(p)
    clear()
    stand(kind, "plank", 0.0)
    mood(False)
    sc.render.resolution_x, sc.render.resolution_y = 700, 800
    sides = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(6.0 if kind != "ballista_mast" else 7.2, 1.5 if kind != "ballista_mast" else 1.9, 18.0, yaw)
        p = PLANK_PICS + "%s_plank_%s.png" % (kind, side)
        shoot(p)
        subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "760", "%s@350" % side], check=True)
        sides.append(p)
    subprocess.run(["python3", W + "ballista/strip.py", PLANK_PICS + kind + "_plank_sides.png"] + sides, check=True)
    for p in sides:
        os.remove(p)
