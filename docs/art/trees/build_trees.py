"""Our own trees, drawn so the seasons show (feel, 18 Nov, Yassine through design). Chunky flat shaded shapes in the wood
set's palette. The leaves are near white (palette cells petal_white and sand_cream) so world's tint multiplies cleanly:
green, then yellow, then orange; world swaps full leaves for thin ones as autumn goes on, then none (bare), and shows the
fallen leaves patch under the tree late in autumn and in winter. Names agreed with world (18 Nov):

  tree_conifer.glb: tree_conifer_trunk, tree_conifer_leaves_full, tree_conifer_leaves_thin
  tree_leafy.glb:   tree_leafy_trunk, tree_leafy_leaves_full, tree_leafy_leaves_thin
  tree_leaves_ground.glb: tree_leaves_ground (a flat patch of fallen leaves, about a canopy wide)
  tree_stump.glb: tree_stump (what is left when a tree is cut)
  leaf_fall.glb: leaf_fall (one small leaf for the falling effect)

Origin at the trunk's foot; y up. The trunk part carries the branches, so a bare tree still reads as a tree.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/trees/build_trees.py
Env: TREES_EXPORT = a folder for the glbs (none: pictures only).
"""
import math
import os
import random
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-trees/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py"):
    exec(open(W + f).read(), globals())
LEAF = ("petal_white", "sand_cream")      # the two near white leaf cells: tinted by world, they give two shades
BARK, BARK_DARK = "rust", "clay_dark"


def tier(s, y, r, h, n, rng, droop=0.08, colours=LEAF):
    """One star shaped tier of a conifer: n points round a cone, the tips drooping, a flat underside."""
    ring = []
    for k in range(2 * n):
        a = math.pi * k / n + rng.uniform(-0.08, 0.08)
        rr = r * (1.0 if k % 2 == 0 else 0.62) * rng.uniform(0.92, 1.05)
        ring.append((rr * math.cos(a), y - (droop if k % 2 == 0 else 0.0), rr * math.sin(a)))
    apex = (rng.uniform(-0.03, 0.03), y + h, rng.uniform(-0.03, 0.03))
    m = len(ring)
    verts = ring + [apex, (0.0, y + 0.02, 0.0)]
    for k in range(m):
        s.add([ring[k], ring[(k + 1) % m], apex], [(0, 1, 2)], colours[k % 2])
    s.add(ring, [tuple(range(m - 1, -1, -1))], colours[1])


def conifer():
    rng = random.Random(7)
    trunk = Shape("tree_conifer_trunk")
    trunk.lathe((0.0, 0.0, 0.0), (0.0, 2.15, 0.0), [(0, 0.15), (0.08, 0.1), (0.3, 0.08), (1, 0.02)], BARK, sides=7, smooth=False)
    for k in range(5):                                       # root flares
        a = 2 * math.pi * k / 5 + 0.3
        trunk.lathe((0.06 * math.cos(a), 0.12, 0.06 * math.sin(a)), (0.22 * math.cos(a), 0.0, 0.22 * math.sin(a)), [(0, 0.05), (1, 0.015)], BARK_DARK, sides=4, smooth=False)
    for i, y in enumerate((0.75, 1.1, 1.45, 1.75)):         # branch stubs under each tier, for the bare look
        for k in range(3):
            a = 2 * math.pi * k / 3 + i
            trunk.beam((0.0, y, 0.0), (0.42 * (1 - i * 0.2) * math.cos(a), y + 0.12, 0.42 * (1 - i * 0.2) * math.sin(a)), 0.035, BARK_DARK)
    full = Shape("tree_conifer_leaves_full")
    for i, (y, r, h) in enumerate(((0.55, 0.78, 0.7), (0.95, 0.64, 0.62), (1.32, 0.5, 0.55), (1.66, 0.36, 0.55))):
        tier(full, y, r, h, 7 - (i // 2), rng)
    thin = Shape("tree_conifer_leaves_thin")
    rng = random.Random(8)
    for i, (y, r, h) in enumerate(((0.62, 0.5, 0.5), (1.1, 0.4, 0.45), (1.55, 0.3, 0.5))):
        tier(thin, y, r, h, 5, rng, droop=0.05)
    return [trunk, full, thin]


def leafy():
    rng = random.Random(11)
    trunk = Shape("tree_leafy_trunk")
    trunk.lathe((0.0, 0.0, 0.0), (0.0, 1.15, 0.0), [(0, 0.17), (0.1, 0.12), (0.6, 0.1), (1, 0.07)], BARK, sides=7, smooth=False)
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.5
        trunk.lathe((0.06 * math.cos(a), 0.12, 0.06 * math.sin(a)), (0.24 * math.cos(a), 0.0, 0.24 * math.sin(a)), [(0, 0.055), (1, 0.015)], BARK_DARK, sides=4, smooth=False)
    tips = []
    for k, (a, up, out) in enumerate(((0.3, 1.55, 0.5), (2.4, 1.45, 0.48), (4.3, 1.6, 0.45), (1.3, 1.85, 0.25), (3.4, 1.8, 0.3))):
        start = (0.0, 0.85 + 0.08 * k, 0.0)
        tip = (out * math.cos(a), up, out * math.sin(a))
        trunk.beam(start, tip, 0.06 - 0.005 * k, BARK)
        mid = tuple((p + q) / 2 for p, q in zip(start, tip))
        trunk.beam(mid, (tip[0] * 1.25, up + 0.18, tip[2] * 1.25), 0.03, BARK_DARK)   # a twig off each branch
        tips.append(tip)
    trunk.beam((0.0, 1.1, 0.0), (0.0, 2.0, 0.0), 0.05, BARK)
    full = Shape("tree_leafy_leaves_full")
    clumps = [((0.0, 1.75, 0.0), 0.55)] + [((t[0] * 1.05, t[1] - 0.05, t[2] * 1.05), 0.42) for t in tips[:3]] + \
             [((t[0], t[1] + 0.1, t[2]), 0.36) for t in tips[3:]] + [((0.0, 2.1, 0.05), 0.36), ((0.25, 1.35, -0.3), 0.3), ((-0.3, 1.3, 0.2), 0.3)]
    for i, (c, r) in enumerate(clumps):
        full.lump(c, r, (1.0, 0.85, 1.0), LEAF[i % 2], rng)
    thin = Shape("tree_leafy_leaves_thin")
    rng = random.Random(12)
    for i, (c, r) in enumerate([clumps[1], clumps[3], clumps[5], clumps[0]]):
        thin.lump(c, r * (0.75 if i < 3 else 0.6), (1.0, 0.8, 1.0), LEAF[i % 2], rng)
    return [trunk, full, thin]


def leaf_quad(s, x, z, y, long, a, colour):
    """A small flat leaf lying at (x, z): a diamond with a raised middle."""
    c, n = math.cos(a), math.sin(a)
    def p(u, v, h=0.0):
        return (x + c * u - n * v, y + h, z + n * u + c * v)
    s.add([p(-long / 2, 0.0), p(0.0, -long * 0.3, 0.004), p(long / 2, 0.0), p(0.0, long * 0.3, 0.004)], [(0, 1, 2, 3)], colour)


def leaves_ground():
    rng = random.Random(21)
    s = Shape("tree_leaves_ground")
    for k in range(70):
        r = 0.85 * math.sqrt(rng.random())
        a = rng.uniform(0, 2 * math.pi)
        leaf_quad(s, r * math.cos(a), r * math.sin(a), 0.012 + 0.006 * rng.random(), rng.uniform(0.09, 0.14), rng.uniform(0, math.pi), LEAF[k % 2])
    for k in range(4):                                       # a few small drifts
        a = rng.uniform(0, 2 * math.pi)
        s.lump((0.6 * math.cos(a), 0.0, 0.6 * math.sin(a)), 0.12, (1.2, 0.25, 0.9), LEAF[k % 2], rng)
    return [s]


def stump():
    s = Shape("tree_stump")
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.26, 0.0), [(0, 0.2), (0.25, 0.16), (1, 0.15)], BARK, sides=8, smooth=False)
    s.lathe((0.0, 0.26, 0.0), (0.0, 0.275, 0.0), [(0, 0.14), (1, 0.14)], "cut", sides=8, smooth=False)
    s.lathe((0.0, 0.275, 0.0), (0.0, 0.28, 0.0), [(0, 0.08), (1, 0.08)], "seam", sides=8, smooth=False)   # a ring
    s.lathe((0.0, 0.28, 0.0), (0.0, 0.285, 0.0), [(0, 0.035), (1, 0.035)], "frame", sides=6, smooth=False)
    s.prism([(-0.06, 0.26), (0.05, 0.26), (0.02, 0.36), (-0.03, 0.33)], -0.02, 0.03, BARK)               # a splinter where it broke
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        s.lathe((0.08 * math.cos(a), 0.12, 0.08 * math.sin(a)), (0.3 * math.cos(a), 0.0, 0.3 * math.sin(a)), [(0, 0.06), (1, 0.015)], BARK_DARK, sides=4, smooth=False)
    return [s]


def leaf_fall():
    s = Shape("leaf_fall")
    leaf_quad(s, 0.0, 0.0, 0.0, 0.12, 0.0, LEAF[0])
    s.beam((-0.07, 0.003, 0.0), (0.05, 0.003, 0.0), 0.008, "frame")   # the stalk and middle vein
    return [s]


FILES = {"tree_conifer": conifer, "tree_leafy": leafy, "tree_leaves_ground": leaves_ground, "tree_stump": stump, "leaf_fall": leaf_fall}

# ---------------------------------------------------------------- the season pictures

SEASONS = [   # label, leaves shown ("full", "thin" or None), leaf tint, ground patch
    ("summer", "full", (0.3, 0.68, 0.2), False),
    ("turning", "full", (0.95, 0.82, 0.3), False),
    ("orange", "full", (0.98, 0.52, 0.16), False),
    ("sparse", "thin", (0.95, 0.45, 0.14), True),
    ("bare", None, (0.9, 0.42, 0.14), True),
]


def tinted(tint):
    """The palette material with a colour multiplied in, for the leaves (world does this with its tint)."""
    base = bpy.data.materials["oak"]
    m = base.copy()
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    nt.links.new(tex.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (*tint, 1.0)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    return m


def place(builder, x, z, leaves, tint, ground, tag):
    shapes = builder()
    for s in shapes:
        s.name = tag + "_" + s.name
    obs = assemble(shapes, bpy.data.materials["oak"], {}, {})
    mat = tinted(tint)
    for o in obs:
        o.location = Vector(game_to_blender((x, 0.0, z)))
        if "_leaves_" in o.name:
            o.data.materials[0] = mat
            if leaves is None or not o.name.endswith("_" + leaves):
                o.hide_render = True
    if ground:
        patch = leaves_ground()
        for sh in patch:
            sh.name = tag + "_ground"
        for o in assemble(patch, bpy.data.materials["oak"], {}, {}):
            o.location = Vector(game_to_blender((x, 0.0, z)))
            o.data.materials[0] = mat


def pictures():
    os.makedirs(PICS, exist_ok=True)
    exec(open(W + "ballista/stage.py").read(), globals())
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.view_settings.view_transform = "Standard"
    for i, (label, leaves, tint, ground) in enumerate(SEASONS):
        x = (i - 2.5) * 2.0
        place(leafy, x, 1.0, leaves, tint, ground, "leafy%d" % i)
        place(conifer, x, -1.0, leaves, tint, ground, "conifer%d" % i)
    st = assemble(stump(), bpy.data.materials["oak"], {}, {})
    for o in st:
        o.location = Vector(game_to_blender((5.0, 0.0, 0.0)))
    sc.render.resolution_x, sc.render.resolution_y = 1920, 900
    cam = sc.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    dist = 12.0
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    target = Vector(game_to_blender((0.0, 0.9, 0.0)))
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    path = PICS + "trees_seasons.png"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    from bpy_extras.object_utils import world_to_camera_view
    xs = [int(world_to_camera_view(sc, cam, Vector(game_to_blender(((i - 2.5) * 2.0, 0.0, -1.0)))).x * 1920) for i in range(5)]
    xs.append(int(world_to_camera_view(sc, cam, Vector(game_to_blender((5.0, 0.0, 0.0)))).x * 1920))
    items = ["%s@%d" % (lab[0], x) for lab, x in zip(SEASONS, xs)] + ["stump@%d" % xs[-1]]
    subprocess.run(["python3", W + "wood-set/label_picture.py", path, path, "20"] + items)
    print("wrote", path)


def export(folder):
    os.makedirs(folder, exist_ok=True)
    for name, builder in FILES.items():
        obs = assemble(builder(), bpy.data.materials["oak"], {}, {})
        oak.export(os.path.join(folder, name + ".glb"), obs)
        print(name, "tris", tris(obs))
        for o in obs:
            bpy.data.objects.remove(o)


palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="trees_"))
oak.material("oak", palette)
if os.environ.get("TREES_EXPORT"):
    export(os.environ["TREES_EXPORT"])
else:
    pictures()
