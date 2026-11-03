"""Render mock-ups built from KayKit pieces: tesla tower looks and building levels (floors and flags).

Runs inside Blender, with no window:
  /Applications/Blender.app/Contents/MacOS/Blender -b -P render_variants.py -- <out folder> <vendor folder> <render_previews.py>

Each variant is put together from the real model files (a tower body, a roof, a flag, rocks), then
rendered by the same camera and light as render_previews.py, as <out folder>/<CODE>.png.
These are pictures to decide from, not game assets: the game builds levels in code the same way.
"""

import math
import os
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
OUT, VENDOR, PREVIEWS = args[0], args[1], args[2]

# Reuse clear(), stage() and the camera from the preview script, without running its main().
_src = open(PREVIEWS).read().replace("\nmain()\n", "\n")
_ns = {"__name__": "previews"}
exec(compile(_src, PREVIEWS, "exec"), _ns)
clear, stage = _ns["clear"], _ns["stage"]

HEX = os.path.join(VENDOR, "kaykit-medieval-hexagon/addons/kaykit_medieval_hexagon_pack/Assets/gltf")
COPPER = (0.76, 0.40, 0.20, 1.0)


def load(rel, loc=(0, 0, 0), scale=(1, 1, 1), rot_z=0.0):
    """Import a model, move the new top level objects, return the new mesh objects."""
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(HEX, rel))
    new = [o for o in bpy.context.scene.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location = (o.location.x + loc[0], o.location.y + loc[1], o.location.z + loc[2])
            o.scale = (o.scale.x * scale[0], o.scale.y * scale[1], o.scale.z * scale[2])
            o.rotation_euler.z += rot_z
    bpy.context.view_layer.update()
    return [o for o in new if o.type == "MESH"]


def top_z(objs):
    from mathutils import Vector
    return max((o.matrix_world @ Vector(c)).z for o in objs for c in o.bound_box)


def paint(objs, rgba, emit=0.0):
    mat = bpy.data.materials.new("paint")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = 0.45
    if emit:
        bsdf.inputs["Emission Color"].default_value = rgba
        bsdf.inputs["Emission Strength"].default_value = emit
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)


def coil(z, radius=0.32, turns=4):
    """A copper coil and a glowing ball, standing on the roof: stacked rings getting smaller."""
    parts = []
    for i in range(turns):
        bpy.ops.mesh.primitive_torus_add(major_radius=radius * (1 - i * 0.15), minor_radius=0.05, location=(0, 0, z + 0.12 + i * 0.13))
        parts.append(bpy.context.object)
    paint(parts, COPPER)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.16, location=(0, 0, z + 0.2 + turns * 0.13))
    paint([bpy.context.object], (0.55, 0.85, 1.0, 1.0), emit=4.0)


def flags(z, count, radius=0.45):
    for i in range(count):
        a = math.radians(-135 + i * 120)
        load("decoration/props/flag_red.gltf", loc=(radius * math.cos(a), radius * math.sin(a), z), scale=(1.3, 1.3, 1.3))


def stacked_tower(body_rel, levels, roof_rel=None):
    """One floor per level: the body is stacked, each floor a little narrower, then the roof, then a flag per level."""
    z = 0.0
    floor_h = None
    for i in range(levels):
        s = 1.0 - i * 0.08
        objs = load(body_rel, loc=(0, 0, z), scale=(s, s, 1.0 if i == 0 else 0.55))
        h = top_z(objs) - z
        floor_h = h
        z += h * (1.0 if i == 0 else 0.92)
    if roof_rel:
        load(roof_rel, loc=(0, 0, z - floor_h))
    return top_z([o for o in bpy.context.scene.objects if o.type == "MESH"])


def hearth(level):
    rocks = ["decoration/nature/rock_single_A.gltf", "decoration/nature/rock_single_D.gltf", "decoration/nature/rock_single_E.gltf"]
    n = 5 + level * 2
    r = 0.7 + level * 0.25
    for i in range(n):
        a = 2 * math.pi * i / n
        load(rocks[i % 3], loc=(r * math.cos(a), r * math.sin(a), 0), scale=(1.2, 1.2, 1.0 + 0.2 * level), rot_z=a * 1.7)
    bpy.ops.mesh.primitive_cone_add(radius1=0.35 + 0.12 * level, depth=0.7 + 0.45 * level, location=(0, 0, (0.7 + 0.45 * level) / 2))
    paint([bpy.context.object], (0.95, 0.25, 0.02, 1.0), emit=1.5)
    bpy.ops.mesh.primitive_cone_add(radius1=0.18 + 0.06 * level, depth=0.45 + 0.3 * level, location=(0, 0, (0.45 + 0.3 * level) / 2 + 0.05))
    paint([bpy.context.object], (1.0, 0.7, 0.1, 1.0), emit=2.0)


def tower_a_split(colour):
    """Tower A as two parts: the body and the roof (KayKit ships them as two meshes in one file)."""
    objs = load(f"buildings/{colour}/building_tower_A_{colour}.gltf")
    roof = [o for o in objs if "_top_" in o.name]
    return objs, roof


FIXED = {"L": (3.6, 1.5), "S": (2.6, 0.5), "H": (4.0, 0.5)}  # row letter: (camera width in metres, height it looks at)


def render(code):
    stage()
    if code[0] in FIXED:
        # Same camera for every level of a row, so a taller level really looks taller.
        from mathutils import Vector
        width, look_z = FIXED[code[0]]
        cam = bpy.context.scene.camera
        cam.data.ortho_scale = width
        pitch, yaw = math.radians(40), math.radians(-135)
        d = Vector((math.cos(pitch) * math.cos(yaw), math.cos(pitch) * math.sin(yaw), math.sin(pitch)))
        target = Vector((0, 0, look_z))
        cam.location = target + d * 30
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.clip_end = 200
    bpy.context.scene.render.filepath = os.path.join(OUT, code + ".png")
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED {code}")


JOBS = []


def job(code):
    def wrap(fn):
        JOBS.append((code, fn))
        return fn
    return wrap


@job("E1")
def tesla_copper_roof():
    _, roof = tower_a_split("yellow")
    paint(roof, COPPER)


@job("E2")
def tesla_coil():
    objs, roof = tower_a_split("yellow")
    coil(top_z(objs))


@job("E3")
def tesla_both():
    objs, roof = tower_a_split("yellow")
    paint(roof, COPPER)
    coil(top_z(objs))


@job("E4")
def tesla_base_coil():
    objs = load("buildings/blue/building_tower_base_blue.gltf")
    coil(top_z(objs) - 0.1, radius=0.45, turns=5)


for lvl in (1, 2, 3):
    def arrow(lvl=lvl):
        z = stacked_tower("buildings/blue/building_tower_base_blue.gltf", lvl)
        flags(z - 0.05, lvl)
    JOBS.append((f"L{lvl}", arrow))

for lvl in (1, 2, 3):
    def store(lvl=lvl):
        objs = load("buildings/blue/building_market_blue.gltf")
        z = top_z(objs)
        if lvl >= 2:
            load("decoration/props/crate_A_big.gltf", loc=(0.75, -0.55, 0), scale=(0.8, 0.8, 0.8))
            load("decoration/props/barrel.gltf", loc=(-0.8, -0.5, 0), scale=(0.8, 0.8, 0.8))
        if lvl >= 3:
            load("decoration/props/crate_long_A.gltf", loc=(0.0, -0.85, 0), scale=(0.8, 0.8, 0.8))
            load("decoration/props/sack.gltf", loc=(0.85, 0.5, 0), scale=(0.8, 0.8, 0.8))
        flags(z - 0.1, lvl, radius=0.55)
    JOBS.append((f"S{lvl}", store))

for lvl in (1, 2, 3):
    JOBS.append((f"H{lvl}", lambda lvl=lvl: hearth(lvl)))


def main():
    os.makedirs(OUT, exist_ok=True)
    for code, fn in JOBS:
        clear()
        try:
            fn()
        except Exception as exc:
            print(f"SKIP {code}: {exc}")
            continue
        render(code)


main()
