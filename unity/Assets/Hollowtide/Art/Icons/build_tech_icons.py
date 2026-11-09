"""The ember tree icons (8 Nov evening, content/tech.json): one small object a technology, in the oak kit's flat look,
rendered on a clear background at 128 by 128, the size of the UI's other icons.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P build_tech_icons.py
Env: ICONS_OUT (default UI/Resources/Icons/Tech, ui's folder: Unity loads icons by name only from a Resources folder),
OAK_SCRIPT (default ../Models/oak/build_oak.py).
"""
import importlib.util
import math
import os
import random

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
OAK_SCRIPT = os.environ.get("OAK_SCRIPT") or os.path.join(HERE, "..", "Models", "oak", "build_oak.py")
_spec = importlib.util.spec_from_file_location("build_oak", OAK_SCRIPT)
bo = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(bo)
Shape = bo.Shape
OUT = os.environ.get("ICONS_OUT") or os.path.normpath(os.path.join(HERE, "..", "..", "UI", "Resources", "Icons", "Tech"))
SIZE = 128


def arrow(s, at, yaw, pitch=0.0, long=1.0, head="iron", shaft="cut"):
    """An arrow from at along a direction turned yaw about y and pitched up, its head at the far end."""
    d = Vector((math.sin(yaw) * math.cos(pitch), math.sin(pitch), math.cos(yaw) * math.cos(pitch)))
    a = Vector(at)
    b = a + d * long
    s.cyl(tuple(a), tuple(b), 0.03, shaft, sides=6, chamfer=0.0)
    s.lathe(tuple(b - d * 0.02), tuple(b + d * 0.2), [(0, 0.08), (1, 0)], head, sides=6, smooth=False)
    side = Vector((d.z, 0.0, -d.x)).normalized() * 0.06
    for sign in (-1.0, 1.0):
        s.beam(tuple(a + d * 0.05), tuple(a + d * 0.22 + side * sign), 0.03, "plank")


def sharp_arrows():
    s = Shape("sharp_arrows")
    arrow(s, (-0.45, 0.0, -0.45), math.radians(45), long=1.1)
    arrow(s, (0.45, 0.0, -0.45), math.radians(-45), long=1.1)
    return s


def long_sight():
    s = Shape("long_sight")
    p0, p1 = Vector((-0.5, -0.15, -0.3)), Vector((0.5, 0.25, 0.3))
    d = (p1 - p0)
    for k, (t0, t1, r) in enumerate(((0.0, 0.38, 0.17), (0.36, 0.7, 0.14), (0.68, 1.0, 0.11))):
        s.cyl(tuple(p0 + d * t0), tuple(p0 + d * t1), r, "copper" if k % 2 == 0 else "frame", sides=10, chamfer=0.015)
    s.lathe(tuple(p0 - d * 0.02), tuple(p0), [(0, 0.15), (1, 0.15)], "crystal_light", sides=10, smooth=False)
    return s


def fast_cranks():
    s = Shape("fast_cranks")
    s.cyl((-0.45, 0.0, 0.0), (0.35, 0.0, 0.0), 0.22, "peg", sides=12, chamfer=0.02)
    for x in (-0.45, 0.35):
        s.cyl((x - 0.03, 0.0, 0.0), (x + 0.03, 0.0, 0.0), 0.3, "frame", sides=12, chamfer=0.0)
    s.cyl((0.35, 0.0, 0.0), (0.55, 0.0, 0.0), 0.05, "iron_dark", sides=8, chamfer=0.0)
    s.beam((0.55, 0.0, 0.0), (0.55, 0.42, 0.18), 0.05, "iron_dark")
    s.cyl((0.55, 0.42, 0.18), (0.75, 0.42, 0.18), 0.06, "peg", sides=8, chamfer=0.01)
    for k in range(3):   # rope wound round the drum
        s.lathe((-0.3 + k * 0.2, 0.0, 0.0), (-0.22 + k * 0.2, 0.0, 0.0), [(0, 0.235), (1, 0.235)], "rope", sides=12, smooth=False)
    return s


def twin_bolts():
    s = Shape("twin_bolts")
    for x in (-0.18, 0.18):
        s.cyl((x, 0.0, -0.6), (x, 0.0, 0.45), 0.045, "cut", sides=6, chamfer=0.0)
        s.lathe((x, 0.0, 0.42), (x, 0.0, 0.72), [(0, 0.1), (1, 0)], "iron", sides=6, smooth=False)
        for sign in (-1.0, 1.0):
            s.box((x + sign * 0.06, 0.0, -0.45), (0.09, 0.015, 0.22), "plank", chamfer=0.0)
    return s


def big_pack():
    s = Shape("big_pack")
    s.box((0.0, 0.0, 0.0), (0.7, 0.8, 0.4), "bark", chamfer=0.06)
    s.box((0.0, -0.1, 0.22), (0.5, 0.35, 0.1), "frame", chamfer=0.03)
    for x in (-0.2, 0.2):
        s.box((x, 0.05, -0.22), (0.08, 0.7, 0.04), "rope", chamfer=0.0)
    for k, (x, y) in enumerate(((-0.17, 0.52), (0.17, 0.52), (0.0, 0.72))):   # logs piled on top
        s.cyl((x, y, -0.35), (x, y, 0.35), 0.15, "bark", sides=8, chamfer=0.0, cap_colour="cut")
    return s


def quick_boots():
    s = Shape("quick_boots")
    out = [(-0.3, -0.45), (0.45, -0.45), (0.5, -0.3), (0.1, -0.18), (0.0, 0.5), (-0.32, 0.5), (-0.36, -0.2)]
    s.prism([(z, y) for z, y in out], -0.16, 0.16, "bark")
    s.v = [(x, y, z) for z, y, x in s.v]   # the outline was drawn as (z, y): stand the boot along z
    s.box((0.0, -0.48, 0.07), (0.34, 0.06, 0.86), "peg", chamfer=0.01)
    s.box((0.0, 0.42, -0.16), (0.36, 0.1, 0.36), "rope", chamfer=0.01)
    for k in range(3):   # speed streaks behind the heel
        s.box((0.0, 0.1 - k * 0.2, -0.6 - k * 0.06), (0.04, 0.05, 0.3), "crystal_light", chamfer=0.0)
    return s


def hunters_bow():
    s = Shape("hunters_bow")
    arc, spread = 0.75, math.radians(60)
    pts = [(0.0, arc * math.sin(a), arc * (math.cos(a) - 1.0)) for a in (spread * k / 6 for k in range(-6, 7))]
    for a, b in zip(pts, pts[1:]):
        s.beam(a, b, 0.05, "frame")
    s.box((0.0, 0.0, 0.0), (0.08, 0.16, 0.08), "peg", chamfer=0.01)
    s.cyl(pts[0], pts[-1], 0.012, "rope", sides=6, chamfer=0.0)
    arrow(s, (0.0, 0.0, pts[0][2]), 0.0, long=0.95)
    return s


def second_wind():
    s = Shape("second_wind")
    out = []
    for k in range(13):
        t = k / 12
        out.append((t * 1.2 - 0.6, 0.26 * math.sin(math.pi * t) * (1.0 - 0.4 * t)))
    for k in range(12, -1, -1):
        t = k / 12
        out.append((t * 1.2 - 0.6, -0.2 * math.sin(math.pi * t) * (1.0 - 0.4 * t)))
    s.prism(out, -0.02, 0.02, "silver")
    s.cyl((-0.75, 0.0, 0.0), (0.62, 0.0, 0.0), 0.022, "cut", sides=6, chamfer=0.0)
    s.lump((0.2, 0.0, 0.0), 0.0001, (1.0, 1.0, 1.0), "silver", random.Random(1))
    s.v = [(x * math.cos(0.5) - y * math.sin(0.5), x * math.sin(0.5) + y * math.cos(0.5), z) for x, y, z in s.v]
    return s


def sharp_saws():
    s = Shape("sharp_saws")
    teeth, r = 12, 0.6
    ring = []
    for k in range(teeth):
        a = 2 * math.pi * k / teeth
        step = 2 * math.pi / teeth
        ring += [(a, r), (a + step * 0.12, r * 0.82), (a + step * 0.88, r * 0.82)]
    m = len(ring)
    verts = [(math.cos(a) * rr, math.sin(a) * rr, sign * 0.03) for sign in (-1.0, 1.0) for a, rr in ring]
    faces = [tuple(range(m)), tuple(range(m, 2 * m))] + [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)]
    s.add(verts, faces, "silver")
    s.cyl((0.0, 0.0, -0.07), (0.0, 0.0, 0.07), 0.15, "peg", sides=10, chamfer=0.015)
    s.v = [(x * math.cos(0.6) + z * math.sin(0.6), y, -x * math.sin(0.6) + z * math.cos(0.6)) for x, y, z in s.v]   # its face toward the camera
    return s


def deep_picks():
    s = Shape("deep_picks")
    head = [(x - 0.1, y) for x, y in ((-0.6, 0.15), (-0.3, 0.42), (0.0, 0.5), (0.3, 0.6), (0.62, 0.86))]
    s.cyl((-0.45, -0.55, 0.0), (head[2][0] + 0.02, head[2][1] + 0.08, 0.0), 0.05, "frame", sides=8, chamfer=0.01)   # the haft through the head's eye
    s.box((head[2][0], head[2][1], 0.0), (0.16, 0.16, 0.14), "iron_dark", chamfer=0.01)
    for a, b in zip(head, head[1:]):
        s.beam((a[0], a[1], 0.0), (b[0], b[1], 0.0), 0.07, "iron_dark")
    s.lathe((head[0][0], head[0][1], 0.0), (head[0][0] - 0.12, head[0][1] - 0.16, 0.0), [(0, 0.05), (1, 0)], "iron", sides=4, smooth=False)
    s.lathe((head[-1][0], head[-1][1], 0.0), (head[-1][0] + 0.08, head[-1][1] + 0.18, 0.0), [(0, 0.05), (1, 0)], "iron", sides=4, smooth=False)
    s.lump((0.3, -0.75, 0.0), 0.2, (1.2, 0.8, 1.0), "stone", random.Random(3))
    return s


def green_shoots():
    s = Shape("green_shoots")
    s.cyl((0.0, -0.5, 0.0), (0.0, -0.25, 0.0), 0.3, "bark", sides=10, chamfer=0.02, cap_colour="cut")
    s.cyl((0.05, -0.25, 0.0), (0.0, 0.35, 0.05), 0.04, "leaf", sides=6, chamfer=0.0)
    rng = random.Random(9)
    for x, y, z, r in ((-0.18, 0.2, 0.0, 0.16), (0.2, 0.32, 0.05, 0.15), (0.0, 0.5, 0.0, 0.18)):
        s.lump((x, y, z), r, (1.4, 0.6, 1.0), "leaf", rng)
    return s


def quick_belts():
    s = Shape("quick_belts")
    s.box((0.0, 0.0, 0.0), (0.7, 0.12, 1.3), "slat", chamfer=0.02)
    for sign in (-1.0, 1.0):
        s.box((sign * 0.38, 0.06, 0.0), (0.08, 0.16, 1.32), "frame", chamfer=0.015)
    c = Shape("chevrons")
    for k in range(3):   # chevrons lying on the belt, pointing the way it runs
        z = -0.4 + k * 0.38
        c.prism([(-0.22, z), (0.0, z + 0.2), (0.22, z), (0.22, z + 0.1), (0.0, z + 0.3), (-0.22, z + 0.1)], 0.065, 0.085, "peg")
    c.v = [(x, z, y) for x, y, z in c.v]   # drawn standing up: lay it flat on the belt
    s.merge(c, (0.0, 0.0, 0.0))
    return s


def lead_shot():
    """A rock on its arc, coming down onto a dotted footprint on the ground ahead: the catapult aims where the swarm will be."""
    s = Shape("lead_shot")
    rng = random.Random(9)
    cx, cz = 0.3, 0.3                        # the footprint's middle, where the rock lands
    for k in range(9):                       # the dotted footprint ring
        a = 2 * math.pi * k / 9
        x, z = cx + 0.5 * math.cos(a), cz + 0.5 * math.sin(a)
        s.lathe((x, 0.0, z), (x, 0.05, z), [(0, 0.1), (1, 0.1)], "flame_light", sides=8, smooth=False)
    s.lathe((cx, 0.0, cz), (cx, 0.05, cz), [(0, 0.13), (1, 0.13)], "flame", sides=10, smooth=False)   # the aim point
    start = Vector((cx - 1.15, 0.2, cz + 1.0))   # off to the left as the camera sees it, so the arc crosses the picture
    for k in range(1, 7):                    # the dotted arc, rising high then falling toward the footprint
        t = k / 8
        x = start.x + (cx - start.x) * t
        z = start.z + (cz - start.z) * t
        y = start.y + 5.2 * t * (1 - t) * 0.9 + (0.6 - start.y) * t
        s.lump((x, y, z), 0.12, (1.0, 1.0, 1.0), "plank", rng)
    s.lump((cx - 0.08, 0.62, cz - 0.06), 0.27, (1.0, 0.9, 1.0), "stone", rng)   # the rock, about to land
    s.lump((cx - 0.02, 0.7, cz - 0.12), 0.13, (1.0, 0.9, 1.0), "stone_dark", rng)
    return s


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    img = bpy.data.images.new("oak_palette", bo.CELL * bo.GRID, bo.CELL * bo.GRID, alpha=False)
    size = bo.CELL * bo.GRID
    names = list(bo.COLOURS)
    px = [0.0] * (size * size * 4)
    for y in range(size):
        for x in range(size):
            i = x // bo.CELL + y // bo.CELL * bo.GRID
            c = bo.COLOURS[names[i]] if i < len(names) else (1.0, 0.0, 1.0)
            px[(y * size + x) * 4:(y * size + x) * 4 + 4] = [c[0], c[1], c[2], 1.0]
    img.pixels = px
    mat = bo.material("oak", img)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = SIZE * 2
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 2.2
    s = bpy.data.objects.new("sun", sun)
    s.rotation_euler = (math.radians(45), math.radians(20), math.radians(-35))
    scene.collection.objects.link(s)
    world = bpy.data.worlds.new("world")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    scene.world = world
    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("cam", cam_data)
    cam.rotation_mode = "QUATERNION"
    scene.collection.objects.link(cam)
    scene.camera = cam
    makers = [sharp_arrows, long_sight, fast_cranks, twin_bolts, big_pack, quick_boots, hunters_bow, second_wind,
              sharp_saws, deep_picks, green_shoots, quick_belts, lead_shot]
    only = os.environ.get("ICONS_ONLY")
    if only:
        makers = [m for m in makers if m.__name__ in only.split(",")]
    for make in makers:
        shape = make()
        ob = shape.object(mat)
        bpy.context.view_layer.update()
        pts = [ob.matrix_world @ v.co for v in ob.data.vertices]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        centre = (lo + hi) / 2
        look = Vector((0.55, 0.75, 0.62)).normalized()   # from the front right and above, like the game camera
        cam.location = centre + look * 10.0
        cam.rotation_quaternion = (centre - cam.location).to_track_quat("-Z", "Y")
        cam_data.ortho_scale = (hi - lo).length * 0.92
        path = os.path.join(OUT, shape.name + ".png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)   # rendered at twice the size, shrunk to 128 for clean edges
        img.scale(SIZE, SIZE)
        img.save()
        bpy.data.images.remove(img)
        bpy.data.objects.remove(ob)


main()
