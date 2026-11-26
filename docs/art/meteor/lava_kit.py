# The burning rock recipe shared by the necromancer's meteor (build_meteor.py) and its impact (build_impact.py):
#   lumpy()        a rough low poly rock: an ico sphere pushed by noise, squashed, a few flat chipped faces
#   fib()          the i-th of n points spread evenly over a sphere
#   lava_material  bakes one colour map (dark rock, dull red in the cracks) and one glow map (cracks white-yellow in the
#                  middle, orange at the edge) for a set of parts into one shared picture, and gives them the material the
#                  game gets: colour map as base colour, glow map as emission. World drives the glow strength.
# The cracks are Voronoi cell edges wobbled by noise. Each group of parts has its own crack width and its own coolest glow.
import math
import os
import random

import bmesh
import bpy
from mathutils import Vector, noise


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
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def fib(i, n):
    """The i-th of n points spread evenly over a sphere."""
    y = 1 - 2 * (i + 0.5) / n
    r = math.sqrt(1 - y * y)
    a = i * math.pi * (3 - math.sqrt(5))
    return Vector((math.cos(a) * r, math.sin(a) * r, y))


def lava_material(name, parts, cells, groups, folder, size=1024, crack_scale=5.5, unwrap=True):
    """Bakes the two maps for `parts` into `folder`/<name>_color.png and <name>_glow.png and returns the material `name`.
    cells: one (u0, v0, size) square of the picture per part, in the order of parts. groups: (part names, crack width,
    coolest glow) baked in order into the same picture. unwrap False keeps each part's own UVMap (already in 0..1)."""
    scene = bpy.context.scene
    bake_mat = bpy.data.materials.new(name + "_bake")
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
    vor.inputs["Scale"].default_value = crack_scale
    L(mixv.outputs[0], vor.inputs["Vector"])
    crack = N("ShaderNodeMapRange")        # distance to a cell edge: 0 on the crack, fading out by the group's width
    crack.inputs["From Min"].default_value = 0.0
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
    rock_n = N("ShaderNodeTexNoise")       # rock colour: two dark stones by a noise, dull red where the crack is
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
        p.data.materials.clear()
        p.data.materials.append(bake_mat)
        if not p.data.uv_layers:
            p.data.uv_layers.new(name="UVMap")
    # Each part is unwrapped on its own, then moved into its own square of the picture.
    for p, (u0, v0, sq) in zip(parts, cells):
        if unwrap:
            for ob in bpy.context.view_layer.objects:
                ob.select_set(ob == p)
            bpy.context.view_layer.objects.active = p
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_all(action="SELECT")
            bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=0.02)
            bpy.ops.object.mode_set(mode="OBJECT")
        for d in p.data.uv_layers.active.data:
            d.uv = (u0 + d.uv[0] * sq * 0.98, v0 + d.uv[1] * sq * 0.98)

    scene.render.engine = "CYCLES"
    scene.cycles.samples = 8
    scene.render.bake.margin = 6

    def bake(img_name, socket):
        img = bpy.data.images.new(img_name, size, size)
        img_node.image = img
        L(socket, emit.inputs["Color"])
        for n, (names, width, cool) in enumerate(groups):
            crack.inputs["From Max"].default_value = width
            hmap.inputs["To Min"].default_value = cool
            scene.render.bake.use_clear = n == 0
            for ob in bpy.context.view_layer.objects:
                ob.select_set(ob.name in names)
            bpy.context.view_layer.objects.active = bpy.data.objects[names[0]]
            bpy.ops.object.bake(type="EMIT")
        img.filepath_raw = os.path.join(folder, img_name + ".png")
        img.file_format = "PNG"
        img.save()
        img.filepath = img.filepath_raw
        return img

    col_img = bake(name + "_color", rmix.outputs["Result"])
    glow_img = bake(name + "_glow", glow_ramp.outputs["Color"])

    mat = bpy.data.materials.new(name)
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
    return mat
