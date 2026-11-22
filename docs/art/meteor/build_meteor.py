# The necromancer's meteor (his decision, 22 Nov 2026, docs/DESIGN.md): stones pulled up from the ground gather into a
# burning ball above the necromancer, which then throws it. This builds the model world draws:
#   core            the joined ball at full size (about 1 m across), origin at its centre
#   stone_1..8      the stones that fly in, each with its origin at its own centre, placed exactly where it sits on the
#                   finished ball (half sunk into the core, so there is no gap when they are joined)
# One material "meteor" for all nine parts: a colour map (dark rock, dull red in the cracks) and a glow map (the cracks
# white-yellow in the middle, orange at their edge). World drives the glow from 0 to full as the ball grows.
# The maps are baked from a crack pattern (Voronoi cell edges, wobbled by noise) into one shared 1024 picture.
# Saves docs/art/meteor/meteor.blend and the two maps, exports unity/Assets/Hollowtide/Art/Feel/missiles/meteor.glb
# (glTF: metres, Y up, +Z forward).
# Run: blender -b -P docs/art/meteor/build_meteor.py [-- --no-export]
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "unity/Assets/Hollowtide/Art/Feel/missiles/meteor.glb")
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

CORE_R = 0.48        # the core's mean radius (m)
STONES = 8
random.seed(7)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def link(ob):
    scene.collection.objects.link(ob)
    return ob


def lumpy(name, subdiv, radius, lump, seed, squash=(1, 1, 1), chips=0):
    """A rough rock: an ico sphere pushed in and out by noise, squashed, then a few flat chipped faces (cut planes)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in bm.verts:
        d = v.co.normalized()
        n = noise.noise(d * 1.6 + off) * 0.6 + noise.noise(d * 3.5 + off) * 0.4
        r = radius * (1 + lump * n)
        v.co = Vector((d.x * r * squash[0], d.y * r * squash[1], d.z * r * squash[2]))
    rnd = random.Random(seed)
    for _ in range(chips):   # a flat chip: every vertex beyond a plane is pulled back onto it
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized()
        cut = radius * rnd.uniform(0.72, 0.85)
        for v in bm.verts:
            d = v.co.dot(n)
            if d > cut:
                v.co -= n * (d - cut)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = False
    return link(bpy.data.objects.new(name, me))


def fib(i, n):
    """The i-th of n points spread evenly over a sphere."""
    y = 1 - 2 * (i + 0.5) / n
    r = math.sqrt(1 - y * y)
    a = i * math.pi * (3 - math.sqrt(5))
    return Vector((math.cos(a) * r, math.sin(a) * r, y))


core = lumpy("core", 4, CORE_R, 0.10, 1, chips=5)
stones = []
for i in range(STONES):
    d = fib(i, STONES)
    d = (d + Vector((random.uniform(-.15, .15), random.uniform(-.15, .15), random.uniform(-.15, .15)))).normalized()
    size = random.uniform(0.16, 0.22)
    s = lumpy(f"stone_{i + 1}", 2, size, 0.22, 10 + i, squash=(1.15, 1.0, 0.72), chips=2)
    # Lay the flat side on the ball: the stone's own z (its thin axis) points out from the centre.
    s.rotation_mode = "QUATERNION"
    s.rotation_quaternion = d.to_track_quat("Z", "Y")
    s.location = d * (CORE_R + size * 0.32)   # about half sunk into the core
    stones.append(s)
parts = [core] + stones

# The material used to bake: one emission output, switched between the colour graph and the glow graph.
bake_mat = bpy.data.materials.new("meteor_bake")
nt = bake_mat.node_tree if bake_mat.node_tree else None
if nt is None:
    bake_mat.use_nodes = True
    nt = bake_mat.node_tree
nt.nodes.clear()
N = nt.nodes.new
L = nt.links.new
tc = N("ShaderNodeTexCoord")
warp = N("ShaderNodeTexNoise")
warp.inputs["Scale"].default_value = 3.0
warp.inputs["Detail"].default_value = 2.0
mixv = N("ShaderNodeVectorMath")
mixv.operation = "MULTIPLY_ADD"
mixv.inputs[1].default_value = (0.18, 0.18, 0.18)
L(warp.outputs["Color"], mixv.inputs[0])
L(tc.outputs["Object"], mixv.inputs[2])
L(tc.outputs["Object"], warp.inputs["Vector"])
vor = N("ShaderNodeTexVoronoi")
vor.feature = "DISTANCE_TO_EDGE"
vor.inputs["Scale"].default_value = 5.5
L(mixv.outputs[0], vor.inputs["Vector"])
crack = N("ShaderNodeMapRange")        # distance to a cell edge: 0 on the crack, fading out by 0.05
crack.inputs["From Min"].default_value = 0.0
crack.inputs["From Max"].default_value = 0.05
crack.inputs["To Min"].default_value = 1.0
crack.inputs["To Max"].default_value = 0.0
L(vor.outputs["Distance"], crack.inputs["Value"])
heat = N("ShaderNodeTexNoise")         # some cracks burn brighter than others
heat.inputs["Scale"].default_value = 2.2
L(tc.outputs["Object"], heat.inputs["Vector"])
hmul = N("ShaderNodeMath")
hmul.operation = "MULTIPLY"
L(crack.outputs[0], hmul.inputs[0])
hmap = N("ShaderNodeMapRange")
hmap.inputs["From Min"].default_value = 0.3
hmap.inputs["From Max"].default_value = 0.7
hmap.inputs["To Min"].default_value = 0.55
hmap.inputs["To Max"].default_value = 1.0
L(heat.outputs["Fac"], hmap.inputs["Value"])
L(hmap.outputs[0], hmul.inputs[1])
glow_ramp = N("ShaderNodeValToRGB")
cr = glow_ramp.color_ramp
cr.elements[0].position, cr.elements[0].color = 0.0, (0, 0, 0, 1)
cr.elements[1].position, cr.elements[1].color = 1.0, (1.0, 0.95, 0.7, 1)
for pos, col in ((0.12, (0.35, 0.02, 0.0, 1)), (0.45, (1.0, 0.25, 0.02, 1)), (0.75, (1.0, 0.6, 0.12, 1))):
    e = cr.elements.new(pos)
    e.color = col
L(hmul.outputs[0], glow_ramp.inputs["Fac"])
# Rock colour: two dark stones by a noise, dull red where the crack is.
rock_n = N("ShaderNodeTexNoise")
rock_n.inputs["Scale"].default_value = 6.0
rock_n.inputs["Detail"].default_value = 4.0
L(tc.outputs["Object"], rock_n.inputs["Vector"])
rock_ramp = N("ShaderNodeValToRGB")
rr = rock_ramp.color_ramp
rr.elements[0].position, rr.elements[0].color = 0.35, (0.025, 0.02, 0.02, 1)
rr.elements[1].position, rr.elements[1].color = 0.65, (0.085, 0.065, 0.055, 1)
L(rock_n.outputs["Fac"], rock_ramp.inputs["Fac"])
rmix = N("ShaderNodeMix")
rmix.data_type = "RGBA"
rmix.inputs["B"].default_value = (0.3, 0.045, 0.01, 1)
L(rock_ramp.outputs["Color"], rmix.inputs["A"])
L(crack.outputs[0], rmix.inputs["Factor"])
emit = N("ShaderNodeEmission")
outn = N("ShaderNodeOutputMaterial")
L(emit.outputs[0], outn.inputs["Surface"])
img_node = N("ShaderNodeTexImage")
nt.nodes.active = img_node

for p in parts:
    p.data.materials.append(bake_mat)
    p.data.uv_layers.new(name="UVMap")

# One picture for all nine parts: each part is unwrapped on its own, then moved into its own square of the picture.
# The core takes the bottom left three quarters; the stones the right column (four squares of 0.25) and the top row
# (four squares of 0.1875).
CELLS = [(0.0, 0.0, 0.75)] + [(0.75, 0.25 * k, 0.25) for k in range(4)] + [(0.1875 * k, 0.75, 0.1875) for k in range(4)]
for p, (u0, v0, size) in zip(parts, CELLS):
    for ob in bpy.context.view_layer.objects:
        ob.select_set(ob == p)
    bpy.context.view_layer.objects.active = p
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    for d in p.data.uv_layers.active.data:
        d.uv = (u0 + d.uv[0] * size * 0.98, v0 + d.uv[1] * size * 0.98)

scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.render.bake.margin = 6


# The core is the molten heart: wide cracks that burn hot. The stones are cooler crust: thin cracks. Both are baked into
# the same picture, the core first, then the stones without clearing it.
GROUPS = ((("core",), 0.10, 0.75), (tuple(s.name for s in stones), 0.04, 0.55))


def bake(name, socket):
    img = bpy.data.images.new(name, 1024, 1024)
    img_node.image = img
    L(socket, emit.inputs["Color"])
    for n, (names, width, cool) in enumerate(GROUPS):
        crack.inputs["From Max"].default_value = width
        hmap.inputs["To Min"].default_value = cool
        scene.render.bake.use_clear = n == 0
        for ob in bpy.context.view_layer.objects:
            ob.select_set(ob.name in names)
        bpy.context.view_layer.objects.active = bpy.data.objects[names[0]]
        bpy.ops.object.bake(type="EMIT")
    img.filepath_raw = os.path.join(HERE, name + ".png")
    img.file_format = "PNG"
    img.save()
    return img


col_img = bake("meteor_color", rmix.outputs["Result"])
glow_img = bake("meteor_glow", glow_ramp.outputs["Color"])

# The material the game gets: the colour map as the base colour, the glow map as the emission.
mat = bpy.data.materials.new("meteor")
if not mat.node_tree:
    mat.use_nodes = True
mt = mat.node_tree
bsdf = next(n for n in mt.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Roughness"].default_value = 0.9
ci = mt.nodes.new("ShaderNodeTexImage")
ci.image = col_img
gi = mt.nodes.new("ShaderNodeTexImage")
gi.image = glow_img
mt.links.new(ci.outputs["Color"], bsdf.inputs["Base Color"])
mt.links.new(gi.outputs["Color"], bsdf.inputs["Emission Color"])
bsdf.inputs["Emission Strength"].default_value = 1.0
for p in parts:
    p.data.materials[0] = mat
bpy.data.materials.remove(bake_mat)
col_img.filepath = col_img.filepath_raw
glow_img.filepath = glow_img.filepath_raw

tris = {p.name: sum(len(f.vertices) - 2 for f in p.data.polygons) for p in parts}
print("triangles", tris, "total", sum(tris.values()))
lo = Vector((min(v.co.x for v in core.data.vertices), min(v.co.y for v in core.data.vertices), min(v.co.z for v in core.data.vertices)))
print("core size", [round(-2 * c, 2) for c in lo])

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "meteor.blend"))
if "--no-export" not in args:
    for ob in bpy.context.view_layer.objects:
        ob.select_set(ob in parts)
    bpy.ops.export_scene.gltf(filepath=OUT, use_selection=True, export_yup=True, export_apply=True,
                              export_materials="EXPORT", export_image_format="AUTO")
    print("exported", OUT)
