"""The skeleton catapult's shot as a real skull (feel, 19 Nov, Yassine through design: "if possible the one that runners carry").

The skull is the runner's own head: the Head and Jaw meshes of Characters/Skeleton_Minion.fbx (the KayKit skeleton the game
draws as the runner), taken in their rest pose and joined into one mesh so the game's projectile drawer (one mesh, one
material) can fly it. Each face keeps the colour it has on the runner: its colour is read from skeleton_texture.png and the
face is pointed at the cell of content's creature_palette.png that holds the nearest colour. Content's file is never touched.
It is sized like our catapult's rock (about 0.55 m across) with its origin at its centre, so it can spin in flight.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_skull_rock.py
Without SKULL_EXPORT: one picture, docs/playtest/2026-11-19-skull-rock/skull_rock.png, the skull beside our rock at game
size from the game camera's angle. SKULL_EXPORT=1 writes Art/Feel/missiles/skull_rock.glb (one part, "skull_rock"),
never while unity/.build-lock exists.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
RUNNER = REPO + "/unity/Assets/Hollowtide/Resources/Characters/Skeleton_Minion.fbx"
PALETTE = REPO + "/unity/Assets/Hollowtide/Art/Models/creatures/creature_palette.png"
ROCK = REPO + "/unity/Assets/Hollowtide/Art/Feel/missiles/rock.glb"
OUT = os.environ.get("SKULL_OUT") or REPO + "/unity/Assets/Hollowtide/Art/Feel/missiles/skull_rock.glb"   # SKULL_OUT: a dry run elsewhere
PICS = REPO + "/docs/playtest/2026-11-19-skull-rock/"
ACROSS = 0.55   # the rock's size across, build_missiles.rock()
CELLS = 8
PARTS = ("Skeleton_Minion_Head", "Skeleton_Minion_Jaw")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=RUNNER)
skin = next(i for i in bpy.data.images if i.name.startswith("skeleton_texture"))
SW, SH = skin.size
SPX = list(skin.pixels)
pal = bpy.data.images.load(PALETTE, check_existing=True)
PW, PH = pal.size
PPX = list(pal.pixels)


def skin_colour(u, v):
    x, y = min(SW - 1, max(0, int(u * SW))), min(SH - 1, max(0, int(v * SH)))
    i = (y * SW + x) * 4
    return tuple(SPX[i:i + 3])


cells = {}
for cy in range(CELLS):
    for cx in range(CELLS):
        x, y = int((cx + 0.5) * PW / CELLS), int((cy + 0.5) * PH / CELLS)
        i = (y * PW + x) * 4
        col = tuple(PPX[i:i + 3])
        if col != (1.0, 0.0, 1.0):
            cells.setdefault(tuple(round(c, 3) for c in col), (cx, cy))


def nearest_cell(col):
    best = min(cells, key=lambda c: sum((p - q) ** 2 for p, q in zip(c, col)))
    return best, cells[best]


# the head and jaw in rest, freed from the rig, joined into one mesh
obs = []
for name in PARTS:
    ob = bpy.data.objects[name]
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    mw = ob.matrix_world.copy()
    ob.parent = None
    ob.matrix_world = mw
    ob.vertex_groups.clear()
    obs.append(ob)
for ob in list(bpy.data.objects):
    if ob not in obs:
        bpy.data.objects.remove(ob)
bpy.ops.object.select_all(action="DESELECT")
for ob in obs:
    ob.select_set(True)
bpy.context.view_layer.objects.active = obs[0]
bpy.ops.object.join()
skull = bpy.context.view_layer.objects.active
skull.name = skull.data.name = "skull_rock"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# every face onto the content palette cell nearest its runner colour
me = skull.data
uv = me.uv_layers.active.data
used = {}
for poly in me.polygons:
    u = sum(uv[i].uv[0] for i in poly.loop_indices) / poly.loop_total
    v = sum(uv[i].uv[1] for i in poly.loop_indices) / poly.loop_total
    col, (cx, cy) = nearest_cell(skin_colour(u, v))
    used[(cx, cy, col)] = used.get((cx, cy, col), 0) + 1
    for i in poly.loop_indices:
        uv[i].uv = ((cx + 0.5) / CELLS, (cy + 0.5) / CELLS)
for (cx, cy, col), n in sorted(used.items(), key=lambda t: -t[1]):
    print("SKULL CELL", (cx, cy), "rgb", tuple(round(c * 255) for c in col), "faces", n)
mat = bpy.data.materials.new("skull_rock")
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = pal
tex.interpolation = "Closest"
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.9
me.materials.clear()
me.materials.append(mat)

# origin at its centre, sized like the rock
lo = Vector([min(v.co[k] for v in me.vertices) for k in range(3)])
hi = Vector([max(v.co[k] for v in me.vertices) for k in range(3)])
k = ACROSS / max(hi - lo)
me.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-(lo + hi) / 2))
size = (hi - lo) * k
print("SKULL size m", [round(c, 3) for c in size], "tris", sum(len(p.vertices) - 2 for p in me.polygons))

if os.environ.get("SKULL_EXPORT"):
    if OUT.startswith(REPO + "/unity") and os.path.exists(REPO + "/unity/.build-lock"):
        raise SystemExit("unity/.build-lock is held: not exporting skull_rock")
    bpy.ops.object.select_all(action="DESELECT")
    skull.select_set(True)
    bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True, export_yup=True, export_apply=False,
                              export_materials="EXPORT", export_animations=False, export_cameras=False, export_lights=False)
    print("exported", OUT)
    raise SystemExit(0)

# the picture: our rock on the left, the skull on the right, a runner behind for scale, on grass, from the game camera's pitch
bpy.ops.import_scene.gltf(filepath=ROCK)
rock = [o for o in bpy.context.selected_objects if o.type == "MESH"]
for o in bpy.context.selected_objects:
    if o.parent is None:
        o.location = (0.45, 0.0, 0.6)
skull.location = (-0.45, 0.0, 0.6)
skull.rotation_euler = (0.0, 0.0, math.radians(-20))   # looking a little toward the camera's right
bpy.ops.mesh.primitive_plane_add(size=30.0)
ground = bpy.context.active_object
gm = bpy.data.materials.new("grass")
gm.use_nodes = True
next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.22, 0.36, 0.16, 1.0)
ground.data.materials.append(gm)
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
sc.world = bpy.data.worlds.new("sky")
sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs["Color"].default_value = (0.55, 0.6, 0.65, 1.0)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 3.5
sun.rotation_euler = (math.radians(40), math.radians(15), math.radians(30))
sc.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(40.0)
dist = 3.2   # close in: at the game's own distance both are a few pixels
p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
d = Vector((0.0, -math.cos(p), math.sin(p)))
target = Vector((0.0, 0.0, 0.5))
cam.location = target + d * dist
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
sc.render.resolution_x, sc.render.resolution_y = 1200, 700
os.makedirs(PICS, exist_ok=True)
sc.render.filepath = PICS + "skull_rock.png"
bpy.ops.render.render(write_still=True)
print("wrote", sc.render.filepath)
