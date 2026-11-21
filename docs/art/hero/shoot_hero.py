# Pictures of the built hero (docs/art/hero/hero.blend): one clip at one frame, from four sides (front, his left, back,
# his right) and one from the game's high camera, side by side in one picture.
# Run: blender -b -P docs/art/hero/shoot_hero.py -- <clip> <frame> <out.png> [--item]   (clip "rest" = the bind pose)
#   --item puts a column of ten boxes on his back where the game stacks carried items (a stand-in for the item models).
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index("--") + 1:]
clip, frame, out = args[0], int(args[1]), args[2]
stack = "--item" in args

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "hero.blend"))
scene = bpy.context.scene
rig = bpy.data.objects["Rig"]
if clip == "rest":
    rig.data.pose_position = "REST"
else:
    rig.animation_data.action = bpy.data.actions[clip]
scene.frame_set(frame)

# The weapon in hand for the clip (the game shows one at a time).
show = {"1H_Axe": clip.startswith("1H_Melee_Attack_Slice") or clip in ("Idle", "rest"),
        "2H_Axe": clip.startswith("2H_Melee") or clip == "1H_Melee_Attack_Chop",
        "2H_Crossbow": "Ranged" in clip}
if "--weapon" in args:   # --weapon <name>: show only that one
    only = args[args.index("--weapon") + 1]
    show = {n: n == only for n in ("1H_Axe", "2H_Axe", "2H_Crossbow")}
for name, on in show.items():
    if name in bpy.data.objects:
        bpy.data.objects[name].hide_render = not on

if stack:
    # The game's column (HeroLook.Column): he is drawn 2.4 * scale tall and the column starts 1.25 / 0.62 * scale above
    # his feet and 0.4 * scale behind him, so in his own height: from 84% up, a sixth of his height behind.
    k = 1.77 / 2.4
    mat = bpy.data.materials.new("item")
    mat.diffuse_color = (0.55, 0.4, 0.25, 1)
    for i in range(10):
        bpy.ops.mesh.primitive_cube_add(size=0.2 * k, location=(0, 0.4 * k, 1.25 / 0.62 * k + i * 0.18 * k))
        bpy.context.active_object.data.materials.append(mat)

scene.render.engine = "BLENDER_WORKBENCH"
shading = scene.display.shading
shading.light = "STUDIO"
shading.color_type = "TEXTURE"
shading.show_object_outline = True
shading.object_outline_color = (0.1, 0.07, 0.05)
shading.show_cavity = False
scene.render.film_transparent = False
scene.world = scene.world or bpy.data.worlds.new("w")
shading.background_type = "VIEWPORT" if hasattr(shading, "background_type") else None
scene.display.shading.background_color = (0.82, 0.82, 0.8) if hasattr(scene.display.shading, "background_color") else None
scene.render.resolution_x, scene.render.resolution_y = 640, 800
scene.render.image_settings.file_format = "PNG"

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 2.3
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

views = [("front", (0, -1, 0), 0), ("left", (1, 0, 0), 0), ("back", (0, 1, 0), 0), ("right", (-1, 0, 0), 0), ("game", (0.0, -0.55, 0.0), 1)]
shots = []
target = Vector((0, 0, 0.9))
for name, d, high in views:
    d = Vector(d)
    if high:
        d = Vector((0, -math.cos(math.radians(55)), math.sin(math.radians(55))))
    cam.location = target + d.normalized() * 6
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    path = os.path.join(os.path.dirname(os.path.abspath(out)), f".shot_{name}.png")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    shots.append(path)

# Side by side into one picture.
imgs = [bpy.data.images.load(p) for p in shots]
w, h = imgs[0].size
sheet = bpy.data.images.new("sheet", w * len(imgs), h)
px = [0.0] * (w * len(imgs) * h * 4)
for n, im in enumerate(imgs):
    src = list(im.pixels)
    for y in range(h):
        row = (y * w * len(imgs) + n * w) * 4
        px[row:row + w * 4] = src[y * w * 4:(y + 1) * w * 4]
sheet.pixels = px
sheet.filepath_raw = os.path.abspath(out)
sheet.file_format = "PNG"
sheet.save()
for p in shots:
    os.remove(p)
print("shot", out)
