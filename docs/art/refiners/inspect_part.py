# One model up close, to see how it is made before using it (card FTT-402):
#   Blender -b --python-exit-code 1 -P docs/art/refiners/inspect_part.py -- <model file> <out.png>
# Prints every mesh (name, size, triangles, materials) in Blender axes, then a picture from four sides (south, east,
# north, west at 40 degrees down) side by side.
import math
import sys

import bpy
from mathutils import Vector

path, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
bpy.ops.import_scene.gltf(filepath=path)
bpy.context.view_layer.update()
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
pts = []
for o in meshes:
    ps = [o.matrix_world @ Vector(c) for c in o.bound_box]
    pts += ps
    lo = [min(p[i] for p in ps) for i in range(3)]
    hi = [max(p[i] for p in ps) for i in range(3)]
    tri = sum(len(f.vertices) - 2 for f in o.data.polygons)
    print("MESH %-30s x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f tris %d mats %s" % (o.name[:30], lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], tri,
          [m.name for m in o.data.materials]))
lo = Vector([min(p[i] for p in pts) for i in range(3)])
hi = Vector([max(p[i] for p in pts) for i in range(3)])
mid = (lo + hi) / 2
size = max(hi - lo)
print("ALL", tuple(round(v, 3) for v in lo), tuple(round(v, 3) for v in hi))
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 3.0
sun.rotation_euler = (math.radians(40), math.radians(10), math.radians(30))
sc.collection.objects.link(sun)
sc.world = bpy.data.worlds.new("w")
sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = 0.9
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.type = "ORTHO"
cam.data.ortho_scale = size * 1.5
sc.render.resolution_x = sc.render.resolution_y = 500
shots = []
for k, yaw in enumerate((0, 90, 180, 270)):
    a, p = math.radians(yaw), math.radians(40)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = mid + d * size * 4
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    q = out.replace(".png", "_%d.png" % k)
    sc.render.filepath = q
    bpy.ops.render.render(write_still=True)
    shots.append(q)
import subprocess  # noqa: E402
subprocess.run(["python3", "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/strip.py", out] + shots, check=True)
