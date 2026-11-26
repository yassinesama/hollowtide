# Draws model files exactly as the game has them, side by side with their names, to prove which model each step is.
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/show_game_files.py -- <out.png> <file.glb> [<file.glb> ...]
# Paths are relative to the repo root or absolute. Nothing is built or exported; the files are only imported and photographed.
import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
args = sys.argv[sys.argv.index("--") + 1:]
out, files = args[0], [f if f.startswith("/") else ROOT + f for f in args[1:]]

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 480 * len(files), 720
world = bpy.data.worlds.new("w")
world.use_nodes = True
next(n for n in world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.55, 0.62, 0.7, 1)
sc.world = world

gap = 4.0
tops = []
for i, f in enumerate(files):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    new = [o for o in bpy.data.objects if o not in before]
    x = (i - (len(files) - 1) / 2) * gap
    for o in new:
        if o.parent is None:
            o.location.x += x
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in new if o.type == "MESH" for v in o.data.vertices]
    tops.append(max(p.z for p in pts))
    t = bpy.data.curves.new("t%d" % i, "FONT")
    t.body = os.path.basename(f)
    t.size = 0.32
    t.align_x = "CENTER"
    lab = bpy.data.objects.new("label%d" % i, t)
    lab.location = (x, -2.2, 0.02)
    sc.collection.objects.link(lab)

bpy.ops.mesh.primitive_plane_add(size=60)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 3.5
sun.rotation_euler = (math.radians(50), 0, math.radians(30))
sc.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
span = gap * len(files)
cam.data.lens = 40
target = Vector((0, 0, max(tops) * 0.45))
cam.location = target + Vector((0, -span * 1.1, span * 0.55))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("wrote", out)
