# A picture of free model parts side by side, to choose from (card FTT-402):
#   Blender -b --python-exit-code 1 -P docs/art/refiners/parts_sheet.py -- <out.png> <model file> <model file> ...
# Each model stands on the ground in a row, with its file name under it in the console (left to right), seen from the
# play camera's angle.
import math
import os
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out, files = args[0], args[1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
x = 0.0
for f in files:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    new = [o for o in set(bpy.data.objects) - before]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in new if o.type == "MESH" for c in o.bound_box]
    if os.environ.get("PARTS_FIT"):      # every part scaled to 1 m at its largest, to compare shapes, not sizes
        k = 1.0 / max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
        for o in new:
            if o.parent is None:
                o.scale *= k
                o.location *= k
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ Vector(c) for o in new if o.type == "MESH" for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    shift = Vector((x - lo.x, -(lo.y + hi.y) / 2, -lo.z))
    for o in new:
        if o.parent is None:
            o.location += shift
    print("PART", os.path.basename(f), "at x %.2f" % (x + (hi.x - lo.x) / 2), "size %.2f %.2f %.2f" % tuple(hi - lo))
    x += (hi.x - lo.x) + 0.4
bpy.ops.mesh.primitive_plane_add(size=1.0, location=(x / 2, 0.0, 0.0))
g = bpy.context.object
g.scale = (x + 6, 12, 1)
m = bpy.data.materials.new("ground")
m.use_nodes = True
next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1)
g.data.materials.append(m)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 3.0
sun.rotation_euler = (math.radians(40), math.radians(10), math.radians(30))
sc.collection.objects.link(sun)
sc.world = bpy.data.worlds.new("w")
sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = 0.8
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.type = "ORTHO"
cam.data.ortho_scale = x + 0.5
p = math.radians(46.0)
cam.location = Vector((x / 2, -math.cos(p) * 30, math.sin(p) * 30))
cam.rotation_euler = (math.radians(90 - 46), 0, 0)
sc.render.resolution_x, sc.render.resolution_y = 1800, 700
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("SHEET", out)
