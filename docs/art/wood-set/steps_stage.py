# The stage the step pictures share (plank_headless.py, building_steps_headless.py): the play camera's angle, day and night, labels.
# Loaded with exec after the builders, with W set.
import math
import subprocess

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

exec(open(W + "ballista/stage.py").read(), globals())
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
bpy.data.objects["ground"].scale = (8.0, 8.0, 1.0)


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
