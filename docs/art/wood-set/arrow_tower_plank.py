# The plank tier of the arrow tower (Yassine, 19 Nov: "It will look like the wood one but slightly different"), in Blender's
# background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/arrow_tower_plank.py
# Builds level 1 and the plank tier (build_arrow_tower.py, arrow_tower_level(1, plank=True)) with the same lantern pass as
# towers_headless.py, pictures them side by side at the play camera by day and by night and closer, and with PLANK_EXPORT=1
# writes Art/Feel/wood-set/arrow_tower_plank.glb (same part names and joints as arrow_tower.glb).
import math
import os
import subprocess
import tempfile

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
FEEL = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Feel/"
PLANK_PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-19-arrow-plank/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="plank_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def make(plank):
    shapes, piv, ch, empties = arrow_tower_level(1, plank)
    frame = shapes[0]
    low = [p for p in frame.v if p[1] < 0.35] or frame.v
    x0, z0 = min(p[0] for p in low), min(p[2] for p in low)
    lantern(frame, (x0 + 0.02, 0.78, z0 + 0.02), size=1.4)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    print("plank" if plank else "level 1", "tris", tris(obs), "parts", sorted(o.name for o in obs))
    return obs, piv, ch


def top(obs):
    bpy.context.view_layer.update()
    return max((o.matrix_world @ Vector(c)).z for o in obs if o.type == "MESH" for c in o.bound_box)


if os.environ.get("PLANK_EXPORT"):
    obs, _, _ = make(True)
    oak.export(FEEL + "wood-set/arrow_tower_plank.glb", obs)
    print("wrote", FEEL + "wood-set/arrow_tower_plank.glb")
    for o in obs:
        bpy.data.objects.remove(o)

exec(open(W + "ballista/stage.py").read(), globals())
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"

roots, heights = [], {}
for gx, plank in ((-1.7, False), (1.7, True)):
    obs, piv, ch = make(plank)
    pose(piv, ch, AIMS[A])
    for o in obs:
        if o.parent is None:
            o.location.x += gx
        o.name = ("plank_" if plank else "old_") + o.name
        if o.data is not None:      # assemble() removes meshes by part name, so the first tower's meshes get their own
            o.data.name = ("plank_" if plank else "old_") + o.data.name
    heights[plank] = top(obs)
print("height: level 1 %.2f m, plank %.2f m (%+.0f%%)" % (heights[False], heights[True], 100 * (heights[True] / heights[False] - 1)))


def mood(night):
    g = next(n for n in bpy.data.objects["ground"].data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    g.inputs["Base Color"].default_value = (0.035, 0.05, 0.06, 1.0) if night else (0.19, 0.42, 0.13, 1.0)
    bgn = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bgn.inputs[0].default_value = (0.25, 0.32, 0.55, 1.0) if night else (1.0, 1.0, 1.0, 1.0)
    bgn.inputs[1].default_value = 0.34 if night else 0.62
    sun = bpy.data.objects["sun"].data
    sun.energy = 0.8 if night else 2.2
    sun.color = (0.65, 0.75, 1.0) if night else (1.0, 1.0, 1.0)
    glow = bpy.data.materials.get("glow")
    if glow is not None:
        for n in glow.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                n.inputs["Emission Strength"].default_value = 3.0 if night else 0.6


def camera(dist, h, pitch_at=None):
    """The play camera: pitch 68 - 34 * (110 - dist) / 102 degrees, from the south, 40 degrees tall view.
    pitch_at keeps the pitch of that play distance while standing closer, so the towers fill the frame."""
    p = math.radians(68.0 - 34.0 * (110.0 - (pitch_at or dist)) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    cam.location = Vector((0.0, 0.0, h)) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def label(path, items):
    """Each name goes just under the foot of its own tower (at is a point on the ground in front of it)."""
    rx, ry = sc.render.resolution_x, sc.render.resolution_y
    for text, at in items:
        v = world_to_camera_view(sc, cam, Vector(at))
        y = min(int((1.0 - v.y) * ry) + 8, ry - max(14, rx // 45) - 12)
        subprocess.run(["python3", W + "wood-set/label_picture.py", path, path, str(y), "%s@%d" % (text, int(v.x * rx))], check=True)


bpy.data.objects["ground"].scale = (8.0, 8.0, 1.0)     # the stage's 60 m ground shows its edge from 46 m away


os.makedirs(PLANK_PICS, exist_ok=True)
shots = []
# play: the 46 m play camera's angle, stood close so the two towers fill the frame; beside: the 9 m angle, lower
for name, dist, pitch_at, res in (("play", 8.0, 46.0, (1920, 1080)), ("beside", 9.0, None, (1600, 900))):
    for night in (False, True):
        mood(night)
        sc.render.resolution_x, sc.render.resolution_y = res
        camera(dist, 1.2, pitch_at)
        p = PLANK_PICS + "%s_%s.png" % (name, "night" if night else "day")
        shoot(p)
        label(p, [("wood (now)", (-1.7, 1.0, 0.0)), ("plank tier", (1.7, 1.0, 0.0))])
        shots.append(p)
out = PLANK_PICS + "arrow_tower_plank.png"
subprocess.run(["python3", W + "ballista/strip.py", out] + shots[2:], check=True)
print("wrote", out)
