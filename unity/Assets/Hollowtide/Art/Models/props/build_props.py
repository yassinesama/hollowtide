"""Map detail props (10 Nov, DESIGN.md "Ground texture and map detail"): small things scattered over every map in the oak
kit's flat look. One glb a kind, origin at the base centre on the ground, game axes (x right, y up, z forward), every
part in the shared oak palette so World draws them with Oak.Palette. They block nothing.

Run: OAK_SCRIPT=<build_oak.py> PROPS_OUT=<folder> Blender -b --python-exit-code 1 -P build_props.py
Also renders props_sheet.png in PROPS_OUT: every prop in a row from the game camera (pitch 50), beside a 1 m tile.
"""
import importlib.util
import math
import os
import random

import bpy
from mathutils import Vector

OAK_SCRIPT = os.environ["OAK_SCRIPT"]
_spec = importlib.util.spec_from_file_location("build_oak", OAK_SCRIPT)
bo = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(bo)
Shape, game_to_blender = bo.Shape, bo.game_to_blender
OUT = os.environ["PROPS_OUT"]

# The props' own colours (grass, grass_dark, bone_prop, reed, petal_white) are the last cells of the oak palette, in
# build_oak.py's COLOURS, so World draws them with the shared oak_palette.png.
SHEET = os.environ.get("PROPS_SHEET") or os.path.join(OUT, "props_sheet.png")


def blades(s, rng, n, reach, high, colours):
    """A tuft: thin pointed blades leaning out from the middle."""
    for _ in range(n):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(0, reach)
        x, z = r * math.cos(a), r * math.sin(a)
        lean = rng.uniform(0.05, 0.14)
        tip = (x + lean * math.cos(a), rng.uniform(high * 0.6, high), z + lean * math.sin(a))
        s.lathe((x, 0.0, z), tip, [(0, 0.04), (1, 0.0)], rng.choice(colours), sides=4, smooth=False)


def grass_tuft(name, tall=False):
    s = Shape(name)
    rng = random.Random(len(name))
    blades(s, rng, 14 if tall else 10, 0.12, 0.42 if tall else 0.22, ["grass", "grass", "grass_dark"])
    return s


def flowers(name, petal):
    s = Shape(name)
    rng = random.Random(len(name) + 7)
    blades(s, rng, 7, 0.1, 0.18, ["grass", "grass_dark"])
    for _ in range(4):
        a, r = rng.uniform(0, 2 * math.pi), rng.uniform(0.02, 0.13)
        x, z, y = r * math.cos(a), r * math.sin(a), rng.uniform(0.2, 0.3)
        s.cyl((x, 0.0, z), (x, y, z), 0.01, "grass_dark", sides=4, chamfer=0.0)
        for k in range(5):
            b = 2 * math.pi * k / 5
            s.lump((x + 0.035 * math.cos(b), y, z + 0.035 * math.sin(b)), 0.028, (1.0, 0.4, 1.0), petal, rng)
        s.lump((x, y + 0.01, z), 0.022, (1.0, 0.6, 1.0), "flame_light", rng)
    return s


def pebbles(name):
    s = Shape(name)
    rng = random.Random(3)
    for _ in range(6):
        a, r = rng.uniform(0, 2 * math.pi), rng.uniform(0, 0.22)
        s.lump((r * math.cos(a), 0.02, r * math.sin(a)), rng.uniform(0.035, 0.06), (1.2, 0.6, 1.0), rng.choice(["stone", "stone_dark"]), rng)
    return s


def boulder_small(name):
    s = Shape(name)
    rng = random.Random(5)
    s.lump((0.0, 0.16, 0.0), 0.3, (1.15, 0.75, 0.95), "stone", rng)
    s.lump((0.16, 0.08, 0.14), 0.16, (1.0, 0.7, 1.0), "stone_dark", rng)
    s.lump((-0.05, 0.36, 0.0), 0.09, (1.6, 0.4, 1.4), "grass_dark", rng)   # a cap of moss
    return s


def stump(name):
    s = Shape(name)
    rng = random.Random(9)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.3, 0.0), [(0, 0.2), (0.25, 0.16), (1, 0.15)], "bark", sides=9)
    s.lathe((0.0, 0.3, 0.0), (0.0, 0.31, 0.0), [(0, 0.14), (1, 0.14)], "cut", sides=9, smooth=False)
    for k in range(3):   # roots
        a = 2 * math.pi * k / 3 + 0.4
        s.beam((0.12 * math.cos(a), 0.06, 0.12 * math.sin(a)), (0.3 * math.cos(a), 0.0, 0.3 * math.sin(a)), 0.06, "bark")
    s.lump((0.1, 0.05, -0.18), 0.07, (1.0, 0.6, 1.0), "grass", rng)
    return s


def fallen_log(name):
    s = Shape(name)
    rng = random.Random(11)
    s.cyl((-0.7, 0.14, 0.0), (0.7, 0.12, 0.05), 0.14, "bark", sides=8, chamfer=0.02, cap_colour="cut")
    s.beam((0.2, 0.2, 0.0), (0.35, 0.36, 0.12), 0.04, "bark")   # a broken branch
    for x in (-0.4, 0.5):
        s.lump((x, 0.25, 0.04), 0.07, (1.4, 0.4, 1.0), "grass_dark", rng)   # moss
    return s


def bush(name):
    s = Shape(name)
    rng = random.Random(13)
    for (x, y, z, r) in ((0.0, 0.22, 0.0, 0.26), (0.18, 0.16, 0.08, 0.18), (-0.16, 0.15, -0.06, 0.19), (0.04, 0.34, -0.1, 0.16)):
        s.lump((x, y, z), r, (1.0, 0.85, 1.0), rng.choice(["leaf", "grass_dark"]), rng)
    for _ in range(3):
        a = rng.uniform(0, 2 * math.pi)
        s.lump((0.24 * math.cos(a), 0.28, 0.24 * math.sin(a)), 0.035, (1.0, 1.0, 1.0), "pot_red", rng)   # berries
    return s


def reeds(name):
    s = Shape(name)
    rng = random.Random(17)
    for _ in range(9):
        a, r = rng.uniform(0, 2 * math.pi), rng.uniform(0, 0.16)
        x, z = r * math.cos(a), r * math.sin(a)
        h = rng.uniform(0.5, 0.8)
        top = (x + rng.uniform(-0.05, 0.05), h, z + rng.uniform(-0.05, 0.05))
        s.cyl((x, 0.0, z), top, 0.014, "reed", sides=4, chamfer=0.0)
        if rng.random() < 0.5:   # a bulrush head
            s.cyl((top[0], h - 0.12, top[2]), (top[0], h - 0.02, top[2]), 0.03, "bark", sides=6, chamfer=0.0)
    return s


def bones(name):
    s = Shape(name)
    rng = random.Random(19)
    s.lump((0.0, 0.08, 0.0), 0.09, (0.9, 0.85, 1.1), "bone_prop", rng)                   # a skull, half sunk
    for sign in (-1.0, 1.0):
        s.lump((sign * 0.035, 0.1, 0.08), 0.022, (1.0, 1.0, 0.6), "coal", rng)          # its eyes
    for k in range(3):   # loose long bones
        a = rng.uniform(0, math.pi)
        c = Vector((rng.uniform(-0.3, 0.3), 0.025, rng.uniform(-0.25, 0.25)))
        d = Vector((math.cos(a), 0.0, math.sin(a))) * 0.18
        s.cyl(tuple(c - d), tuple(c + d), 0.022, "bone_prop", sides=5, chamfer=0.0)
        for e in (c - d, c + d):
            s.lump(tuple(e), 0.035, (1.0, 0.8, 1.0), "bone_prop", rng)
    return s


def dead_tree(name):
    s = Shape(name)
    rng = random.Random(23)
    s.lathe((0.0, 0.0, 0.0), (0.03, 1.6, 0.02), [(0, 0.13), (0.3, 0.09), (1, 0.02)], "rust", sides=7)
    for (y, a, long, up) in ((0.7, 0.3, 0.55, 0.35), (1.0, 2.6, 0.45, 0.4), (1.25, 4.4, 0.35, 0.25)):
        base = Vector((0.0, y, 0.0))
        tip = base + Vector((math.cos(a) * long, up, math.sin(a) * long))
        s.lathe(tuple(base), tuple(tip), [(0, 0.045), (1, 0.01)], "rust", sides=5)
        twig = tip + Vector((math.cos(a + 0.8) * 0.15, 0.12, math.sin(a + 0.8) * 0.15))
        s.lathe(tuple(tip), tuple(twig), [(0, 0.015), (1, 0.003)], "rust", sides=4)
    for k in range(3):
        a = 2 * math.pi * k / 3
        s.beam((0.08 * math.cos(a), 0.05, 0.08 * math.sin(a)), (0.25 * math.cos(a), 0.0, 0.25 * math.sin(a)), 0.05, "rust")
    return s


PROPS = [("grass_tuft", lambda n: grass_tuft(n)), ("grass_tuft_tall", lambda n: grass_tuft(n, True)),
         ("flowers_yellow", lambda n: flowers(n, "flame_light")), ("flowers_white", lambda n: flowers(n, "petal_white")),
         ("flowers_blue", lambda n: flowers(n, "crystal")), ("pebbles", pebbles), ("boulder_small", boulder_small),
         ("stump", stump), ("fallen_log", fallen_log), ("bush", bush), ("reeds", reeds), ("bones", bones), ("dead_tree", dead_tree)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    palette, _ = bo.write_pictures()
    mat = bo.material("oak", palette)
    objs = {}
    for name, make in PROPS:
        ob = make("prop_" + name).object(mat)
        bpy.context.view_layer.update()
        bo.export(os.path.join(OUT, "prop_" + name + ".glb"), [ob])
        objs[name] = ob

    # The sheet: every prop in a row from the game camera, a 1 m tile under each for size.
    scene = bpy.context.scene
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-50, -50, -0.003), (50, -50, -0.003), (50, 50, -0.003), (-50, 50, -0.003)], [], [(0, 1, 2, 3)])
    grass = bpy.data.materials.new("lawn")
    grass.use_nodes = True
    grass.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    ground.materials.append(grass)
    scene.collection.objects.link(bpy.data.objects.new("ground", ground))
    tile = bpy.data.materials.new("tile")
    tile.use_nodes = True
    tile.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.5, 0.18, 1.0)
    cols, gap = 7, 1.6
    for i, (name, _) in enumerate(PROPS):
        x, z = (i % cols - (cols - 1) / 2) * gap, (i // cols) * -gap
        ob = objs[name]
        ob.location = game_to_blender((x, 0.0, z))
        sq = bpy.data.meshes.new("sq")
        a, b = game_to_blender((x - 0.5, 0.0, z - 0.5)), game_to_blender((x + 0.5, 0.0, z + 0.5))
        sq.from_pydata([(a[0], a[1], -0.001), (b[0], a[1], -0.001), (b[0], b[1], -0.001), (a[0], b[1], -0.001)], [], [(0, 1, 2, 3)])
        sq.materials.append(tile)
        scene.collection.objects.link(bpy.data.objects.new("sq", sq))
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 1.8
    s = bpy.data.objects.new("sun", sun)
    s.rotation_euler = (math.radians(50), math.radians(25), math.radians(-30))
    scene.collection.objects.link(s)
    world = bpy.data.worlds.new("world")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.62
    scene.world = world
    cam = bpy.data.cameras.new("cam")
    c = bpy.data.objects.new("cam", cam)
    c.rotation_mode = "QUATERNION"
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.resolution_x, scene.render.resolution_y = 2000, 900
    scene.view_settings.view_transform = "Standard"
    scene.render.engine = "BLENDER_EEVEE"
    target = Vector(game_to_blender((0.0, 0.2, -gap / 2)))
    pitch = math.radians(50)
    c.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * 15.5
    c.rotation_quaternion = (target - c.location).to_track_quat("-Z", "Y")
    scene.render.filepath = SHEET
    bpy.ops.render.render(write_still=True)


main()
