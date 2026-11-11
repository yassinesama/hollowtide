"""Map detail props (10 Nov, DESIGN.md "Ground texture and map detail"): small things scattered over every map in the oak
kit's flat look. One glb a kind, origin at the base centre on the ground, game axes (x right, y up, z forward), every
part in the shared oak palette so World draws them with Oak.Palette. They block nothing.

Run: OAK_SCRIPT=<build_oak.py> PROPS_OUT=<folder> Blender -b --python-exit-code 1 -P build_props.py
Also renders props_sheet.png and props_sheet_canyon.png in PROPS_OUT (or PROPS_SHEET): every prop from the game camera
(pitch 50), beside a 1 m tile. Writes only into PROPS_OUT and the sheet's folder: the oak palette it draws with goes to a
temporary folder (the glbs carry it), and no bytecode is cached beside build_oak.py, so a scratch run never touches Art/.
"""
import importlib.util
import math
import os
import random
import sys
import tempfile

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True   # no __pycache__ beside build_oak.py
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
    # Never like a quarry rock (11 Nov): one dark, low, half sunk stone under a thick moss cap with grass at its foot, alone.
    s.lump((0.0, 0.1, 0.0), 0.24, (1.2, 0.6, 1.0), "stone_dark", rng)
    s.lump((-0.02, 0.22, 0.0), 0.19, (1.4, 0.45, 1.25), "grass_dark", rng)   # the moss cap
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.3
        s.lump((0.27 * math.cos(a), 0.04, 0.22 * math.sin(a)), 0.07, (1.0, 0.8, 1.0), "grass", rng)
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


# The valley canyon (11 Nov, DESIGN.md "The valley as a canyon"): layered sandstone like the Algarve cliffs. Bands from the
# foot up: dark foot, rust and ochre strata, gold, a cream top, grass hanging over it.
SAND_BANDS = ["sand_foot", "sand_rust", "sand_ochre", "sand_gold", "sand_rust", "sand_gold", "sand_ochre", "sand_gold", "sand_cream"]


def strata(s, rng, base, high, r_foot, r_top, sides=7, lean=(0.0, 0.0)):
    """A column of sandstone bands from base up to high: each band a low lathe, a little notched in at its seams (the
    softer layers wear back), the column wandering by lean a metre up."""
    y, k = 0.0, 0
    bands = []
    while y < high - 0.05:
        h = min(high - y, rng.uniform(0.35, 0.7))
        bands.append((y, h))
        y += h
    n = len(bands)
    for i, (y, h) in enumerate(bands):
        u = (y + h / 2) / high
        r = (r_foot + (r_top - r_foot) * u) * rng.uniform(0.92, 1.06)
        colour = SAND_BANDS[0] if i == 0 else ("sand_cream" if i == n - 1 else SAND_BANDS[1 + (i - 1) % (len(SAND_BANDS) - 2)])
        c = (base[0] + lean[0] * y, y, base[1] + lean[1] * y)
        top = (base[0] + lean[0] * (y + h), y + h, base[1] + lean[1] * (y + h))
        s.lathe(c, top, [(0, r * 0.9), (0.3, r), (0.8, r), (1, r * 0.93)], colour, sides=sides, smooth=False, angle=rng.uniform(0, 1))
        k += 1
    return (base[0] + lean[0] * high, high, base[1] + lean[1] * high)


def grass_cap(s, rng, top, r):
    s.lump((top[0], top[1] + 0.02, top[2]), r * 0.95, (1.0, 0.18, 1.0), "grass_dark", rng)
    for _ in range(4):   # tufts hanging over the edge
        a = rng.uniform(0, 2 * math.pi)
        s.lump((top[0] + r * 0.85 * math.cos(a), top[1] - 0.05, top[2] + r * 0.85 * math.sin(a)), r * 0.22, (1.0, 0.7, 1.0), "grass", rng)


def column_radius(u, r):
    """An eroded sea stack's outline at share u of its height: a flared foot, a narrow waist, a wider cap."""
    return r * (1.0 + 0.45 * math.exp(-(u / 0.13) ** 2) + 0.28 * math.exp(-((1.0 - u) / 0.1) ** 2)
                - 0.16 * math.exp(-((u - 0.62) / 0.2) ** 2))


def band_colour(i, n):
    return "sand_foot" if i == 0 else ("sand_cream" if i == n - 1 else SAND_BANDS[1 + (i - 1) % (len(SAND_BANDS) - 2)])


def sand_stack(name, high, r, seed):
    """A sea stack: one eroded column of sandstone, its bands of uneven thickness painted into the rock (one outline,
    only a slight step at each seam), a few chipped faces, grass on its head."""
    s = Shape(name)
    rng = random.Random(seed)
    lean = (rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03))
    cuts, y = [0.0], 0.0
    while y < high - 0.3:
        y = min(high, y + rng.choice([0.25, 0.35, 0.5, 0.7, 0.9]))
        cuts.append(y)
    if cuts[-1] < high:
        cuts[-1] = high
    n, turn = len(cuts) - 1, rng.uniform(0, 1)
    for i in range(n):
        y0, y1 = cuts[i], cuts[i + 1]
        step = rng.uniform(0.97, 1.03)   # the slight step at a seam
        prof = [(k / 4, column_radius((y0 + (y1 - y0) * k / 4) / high, r) * step) for k in range(5)]
        a, b = (lean[0] * y0, y0, lean[1] * y0), (lean[0] * y1, y1, lean[1] * y1)
        s.lathe(a, b, prof, band_colour(i, n), sides=9, smooth=False, angle=turn)
    for _ in range(4):   # chipped and leaning faces: broken blocks half out of the side
        u = rng.uniform(0.15, 0.85)
        yy = u * high
        i = max(k for k in range(n) if cuts[k] <= yy)
        ang = rng.uniform(0, 2 * math.pi)
        rr = column_radius(u, r) * 0.92
        s.lump((lean[0] * yy + rr * math.cos(ang), yy, lean[1] * yy + rr * math.sin(ang)), r * rng.uniform(0.28, 0.4),
               (1.0, rng.uniform(0.6, 1.1), 0.7), band_colour(i, n), rng)
    top = (lean[0] * high, high, lean[1] * high)
    grass_cap(s, rng, top, column_radius(1.0, r) * 0.9)
    for _ in range(3):   # rubble at its foot
        ang = rng.uniform(0, 2 * math.pi)
        d = column_radius(0.0, r) + 0.2
        s.lump((d * math.cos(ang), 0.12, d * math.sin(ang)), rng.uniform(0.15, 0.3), (1.0, 0.7, 1.0), rng.choice(["sand_ochre", "sand_rust"]), rng)
    return s


def sand_boulders(name):
    """Fallen blocks at a cliff foot: three broken sandstone lumps, the biggest about 1.3 m."""
    s = Shape(name)
    rng = random.Random(29)
    for (x, z, r, col) in ((0.0, 0.0, 0.65, "sand_gold"), (0.85, 0.35, 0.4, "sand_ochre"), (-0.6, 0.55, 0.3, "sand_rust")):
        s.lump((x, r * 0.7, z), r, (1.2, 0.85, 1.0), col, rng)
        s.lump((x + 0.05, r * 1.35, z - 0.05), r * 0.7, (1.1, 0.3, 1.0), "sand_cream", rng)   # the pale top layer still on it
    return s


def sand_slab(name):
    """A tall flat slab broken off the cliff, leaning on a boulder."""
    s = Shape(name)
    rng = random.Random(31)
    s.lump((0.75, 0.45, 0.0), 0.55, (1.1, 0.85, 1.0), "sand_ochre", rng)
    # The slab is its own strata, each band set a little further over, so it leans onto the boulder.
    y, k = 0.0, 0
    for h in (0.5, 0.45, 0.4, 0.5, 0.45, 0.4):
        colour = "sand_foot" if k == 0 else ("sand_cream" if k == 5 else ["sand_rust", "sand_gold", "sand_ochre"][k % 3])
        s.box((0.07 * k, y + h / 2, 0.0), (0.5, h, 1.3 - 0.04 * k), colour, chamfer=0.04)
        y += h
        k += 1
    return s


def height_colour(y):
    for top, colour in ((0.5, "sand_foot"), (1.2, "sand_rust"), (1.9, "sand_ochre"), (2.6, "sand_gold"), (3.1, "sand_rust"), (3.6, "sand_gold")):
        if y < top:
            return colour
    return "sand_cream"


def sand_arch(name):
    """A natural sea arch: one mass of sandstone with a curved hole through it, built in horizontal bands so the strata run
    straight through the legs and over the hole (a few large faces, no radial blocks), the legs flaring into the ground
    and a thick uneven top. About 5 m across and 4 m high."""
    s = Shape(name)
    rng = random.Random(37)
    hole_w, hole_h, deep = 1.55, 2.65, 1.3
    cuts = [0.0, 0.5, 1.1, 1.6, 2.0, 2.3, 2.5, 2.65, 3.05, 3.45, 3.8]
    for i in range(len(cuts) - 1):
        y0, y1 = cuts[i], cuts[i + 1]
        ym = (y0 + y1) / 2
        outer = (2.6 - 0.35 * min(ym, 1.6) / 1.6 - 0.25 * max(0.0, ym - 3.0)) * rng.uniform(0.97, 1.03)
        hx = hole_w * math.sqrt(max(0.0, 1.0 - (y1 / hole_h) ** 2)) if y1 < hole_h else 0.0   # the hole at the band's top
        if ym < hole_h and y1 > hole_h:
            hx = 0.0
        colour = height_colour(ym)
        d = deep * rng.uniform(0.92, 1.05)
        if hx > 0:
            for sign in (-1.0, 1.0):
                w = outer - hx
                s.box((sign * (hx + w / 2), ym, rng.uniform(-0.05, 0.05)), (w, y1 - y0, d), colour, chamfer=min(0.14, (y1 - y0) * 0.3))
        else:
            s.box((rng.uniform(-0.1, 0.1), ym, rng.uniform(-0.05, 0.05)), (2 * outer, y1 - y0, d), colour, chamfer=min(0.14, (y1 - y0) * 0.3))
    for sign in (-1.0, 1.0):   # weathered shoulders round the outer sides, so it is no box
        for y, r in ((0.6, 0.75), (1.6, 0.6), (2.9, 0.55)):
            s.lump((sign * (2.45 - 0.2 * y / 3), y, 0.0), r, (0.7, 0.9, 1.0), height_colour(y), rng)
    for _ in range(5):   # the uneven top: a few broken blocks on the cream layer
        s.lump((rng.uniform(-1.5, 1.5), 3.8, rng.uniform(-0.3, 0.3)), rng.uniform(0.3, 0.45), (1.2, 0.45, 1.0), rng.choice(["sand_cream", "sand_gold"]), rng)
    grass_cap(s, rng, (0.2, 3.85, 0.0), 0.7)
    return s


def scree(name):
    """Scree: a fan of small broken sandstone where the cliff meets the floor."""
    s = Shape(name)
    rng = random.Random(41)
    for _ in range(14):
        a, r = rng.uniform(0, 2 * math.pi), rng.uniform(0, 0.6)
        s.lump((r * math.cos(a), 0.04, r * math.sin(a)), rng.uniform(0.05, 0.13), (1.2, 0.55, 1.0), rng.choice(["sand_ochre", "sand_gold", "sand_rust", "sand_cream"]), rng)
    return s


PROPS = [("grass_tuft", lambda n: grass_tuft(n)), ("grass_tuft_tall", lambda n: grass_tuft(n, True)),
         ("flowers_yellow", lambda n: flowers(n, "flame_light")), ("flowers_white", lambda n: flowers(n, "petal_white")),
         ("flowers_blue", lambda n: flowers(n, "crystal")), ("pebbles", pebbles), ("boulder_small", boulder_small),
         ("stump", stump), ("fallen_log", fallen_log), ("bush", bush), ("reeds", reeds), ("bones", bones), ("dead_tree", dead_tree),
         ("sand_stack_tall", lambda n: sand_stack(n, 5.5, 0.85, 43)), ("sand_stack", lambda n: sand_stack(n, 3.4, 0.7, 47)),
         ("sand_boulders", sand_boulders), ("sand_slab", sand_slab), ("sand_arch", sand_arch), ("scree", scree)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    palette, _ = bo.write_pictures(tempfile.mkdtemp(prefix="props-palette-"))
    mat = bo.material("oak", palette)
    objs = {}
    for name, make in PROPS:
        ob = make("prop_" + name).object(mat)
        bpy.context.view_layer.update()
        bo.export(os.path.join(OUT, "prop_" + name + ".glb"), [ob])
        objs[name] = ob

    # The sheets from the game camera, a 1 m tile under each prop for size: the small props, then the canyon's sandstone.
    small = [n for n, _ in PROPS if not n.startswith("sand_") and n != "scree"]
    big = [n for n, _ in PROPS if n.startswith("sand_") or n == "scree"]
    sheet(objs, small, 7, 1.6, 15.5, 0.2, SHEET)
    sheet(objs, big, 3, 6.5, 34.0, 2.5, SHEET.replace(".png", "_canyon.png"))


def sheet(objs, names, cols, gap, distance, look_y, path):
    """Renders the named props in rows, the others moved out of sight."""
    scene = bpy.context.scene
    for ob in list(scene.collection.objects):
        if ob.name not in objs.values() and ob.type != "MESH" or ob.name.startswith(("ground", "sq", "sun", "cam")):
            bpy.data.objects.remove(ob, do_unlink=True)
    for name, ob in objs.items():
        ob.location = game_to_blender((0.0, -100.0, 0.0))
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
    for i, name in enumerate(names):
        x, z = (i % cols - (min(cols, len(names)) - 1) / 2) * gap, (i // cols) * -gap
        objs[name].location = game_to_blender((x, 0.0, z))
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
    fill = bpy.data.lights.new("fill", "SUN")   # a soft light from behind the camera, so tall props' faces read their colour
    fill.energy = 1.0
    f = bpy.data.objects.new("sun_fill", fill)
    f.rotation_euler = (math.radians(-40), 0.0, 0.0)
    scene.collection.objects.link(f)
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
    rows = (len(names) + cols - 1) // cols
    target = Vector(game_to_blender((0.0, look_y, -gap * (rows - 1) / 2)))
    pitch = math.radians(50)
    c.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * distance
    c.rotation_quaternion = (target - c.location).to_track_quat("-Z", "Y")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

main()
