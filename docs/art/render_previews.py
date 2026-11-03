"""Render one small preview picture per model, the way the game camera sees it (high, at an angle).

Runs inside Blender, with no window:
  /Applications/Blender.app/Contents/MacOS/Blender -b -P render_previews.py -- <out folder> <model file> [<model file> ...]
  /Applications/Blender.app/Contents/MacOS/Blender -b -P render_previews.py -- <out folder> candidates.txt <vendor folder>

Each model (.gltf, .glb or .fbx) is loaded into an empty scene, framed by an orthographic camera
looking down at 40 degrees from the south west, lit by one sun, and saved as <out folder>/<file name>.png
with a see-through background. make_sheets.py then tiles them into labelled sheets.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

SIZE = 320


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    low = path.lower()
    if low.endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)


def bounds():
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    found = False
    for ob in bpy.context.scene.objects:
        if ob.type != "MESH":
            continue
        found = True
        for corner in ob.bound_box:
            p = ob.matrix_world @ Vector(corner)
            lo = Vector((min(lo.x, p.x), min(lo.y, p.y), min(lo.z, p.z)))
            hi = Vector((max(hi.x, p.x), max(hi.y, p.y), max(hi.z, p.z)))
    return (lo, hi) if found else (Vector((-1, -1, 0)), Vector((1, 1, 2)))


def stage():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys() else "BLENDER_EEVEE"
    scene.render.resolution_x = SIZE
    scene.render.resolution_y = SIZE
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.8, 0.85, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world

    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 3.0
    sun_ob = bpy.data.objects.new("sun", sun)
    sun_ob.rotation_euler = (math.radians(50), 0, math.radians(30))
    scene.collection.objects.link(sun_ob)

    lo, hi = bounds()
    centre = (lo + hi) / 2
    extent = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z)
    cam = bpy.data.cameras.new("cam")
    cam.type = "ORTHO"
    cam.ortho_scale = extent * 1.35
    cam_ob = bpy.data.objects.new("cam", cam)
    pitch = math.radians(40)
    yaw = math.radians(-135)  # from the south west
    dist = extent * 4
    direction = Vector((math.cos(pitch) * math.cos(yaw), math.cos(pitch) * math.sin(yaw), math.sin(pitch)))
    cam_ob.location = centre - direction * -dist
    cam_ob.rotation_euler = (centre - cam_ob.location).to_track_quat("-Z", "Y").to_euler()
    cam.clip_end = dist * 4
    scene.collection.objects.link(cam_ob)
    scene.camera = cam_ob


PREFIXES = {
    "H": "kaykit-medieval-hexagon/addons/kaykit_medieval_hexagon_pack/Assets/gltf",
    "W": "kaykit-halloween/addons/kaykit_halloween_bits/Assets/gltf",
    "D": "kaykit-dungeon/addons/kaykit_dungeon_remastered/Assets/gltf",
}


def read_list(list_path, vendor):
    """candidates.txt: 'group | CODE label | H/path'. Returns (picture name, model path) pairs."""
    jobs = []
    with open(list_path) as f:
        for line in f:
            if not line.strip() or line.startswith("#"):
                continue
            _, label, rel = [p.strip() for p in line.split("|")]
            prefix, rest = rel.split("/", 1)
            jobs.append((label.split()[0], os.path.join(vendor, PREFIXES[prefix], rest)))
    return jobs


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out_dir = args[0]
    os.makedirs(out_dir, exist_ok=True)
    if args[1].endswith(".txt"):
        jobs = read_list(args[1], args[2])
    else:
        jobs = [(os.path.basename(p).split(".")[0], p) for p in args[1:]]
    for name, path in jobs:
        clear()
        try:
            load(path)
        except Exception as exc:  # a broken file should not stop the batch
            print(f"SKIP {name}: {exc}")
            continue
        stage()
        bpy.context.scene.render.filepath = os.path.join(out_dir, name + ".png")
        bpy.ops.render.render(write_still=True)
        print(f"RENDERED {name}")


main()
