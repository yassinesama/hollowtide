"""Our own trees, drawn so the seasons show (feel, 18 Nov, Yassine through design). Chunky flat shaded shapes in the wood
set's palette. The leaves are near white (palette cells petal_white and sand_cream) so world's tint multiplies cleanly:
green, then yellow, then orange; world swaps full leaves for thin ones as autumn goes on, then none (bare), and shows the
fallen leaves patch under the tree late in autumn and in winter. Names agreed with world (18 Nov):

  tree_conifer.glb: tree_conifer_trunk, tree_conifer_leaves_full, tree_conifer_leaves_thin
  tree_leafy.glb, tree_leafy_b.glb, tree_leafy_c.glb (round, tall, wide and leaning; round 2, 18 Nov): <file>_trunk and 16
  separate leaf clumps <file>_clump_0 to _15; world turns each clump yellow or orange and drops it on its own, per tree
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


LEAFY = {   # file: (seed, canopy centre height, canopy radii (x, y, z), lean, branch count, clumps)
    "tree_leafy": (11, 1.65, (0.62, 0.5, 0.62), 0.0, 5, 16),        # round
    "tree_leafy_b": (23, 1.85, (0.45, 0.72, 0.45), 0.0, 4, 16),     # tall oval
    "tree_leafy_c": (37, 1.5, (0.8, 0.38, 0.7), 0.18, 6, 16),       # wide, leaning
}


def leafy_shape(file):
    """A leafy tree: the trunk with its branches (one part, reads bare) and 16 separate leaf clumps <file>_clump_<n>, near
    white, spread over the canopy so world can turn and drop each one on its own (Yassine, 18 Nov)."""
    seed, cy, (rx, ry, rz), lean, branches, n = LEAFY[file]
    rng = random.Random(seed)
    top = (lean, cy, 0.0)
    trunk = Shape(file + "_trunk")
    trunk.lathe((0.0, 0.0, 0.0), (lean * 0.6, cy - 0.45, 0.0), [(0, 0.17), (0.1, 0.12), (0.6, 0.1), (1, 0.075)], BARK, sides=7, smooth=False)
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.5
        trunk.lathe((0.06 * math.cos(a), 0.12, 0.06 * math.sin(a)), (0.24 * math.cos(a), 0.0, 0.24 * math.sin(a)), [(0, 0.055), (1, 0.015)], BARK_DARK, sides=4, smooth=False)
    fork = (lean * 0.6, cy - 0.45, 0.0)
    # the clumps: points spread over the canopy's shell (golden angle spiral), a little jitter, outer ones bigger
    spots = []
    for i in range(n):
        yv = 1.0 - 2.0 * (i + 0.5) / n
        yv = max(-0.75, yv)                                  # none hanging under the canopy
        r = math.sqrt(max(0.0, 1.0 - yv * yv))
        a = i * 2.39996 + rng.uniform(-0.3, 0.3)
        d = rng.uniform(0.72, 0.95)
        c = (top[0] + rx * r * math.cos(a) * d, top[1] + ry * yv * d, top[2] + rz * r * math.sin(a) * d)
        spots.append((c, rng.uniform(0.24, 0.32) * (1.0 + 0.25 * (rx + rz) / 1.3)))
    clumps = []
    for i, (c, r) in enumerate(spots):
        s = Shape("%s_clump_%d" % (file, i))
        s.lump(c, r, (1.0, 0.82, 1.0), LEAF[i % 2], rng)
        clumps.append(s)
    # branches from the fork to some clump centres, twigs to others, so the bare tree carries its canopy's shape
    order = sorted(range(n), key=lambda i: -spots[i][0][1])
    for k, i in enumerate(order[:branches] + order[-branches:]):
        c = spots[i][0]
        tip = (fork[0] + (c[0] - fork[0]) * 0.85, fork[1] + (c[1] - fork[1]) * 0.85, fork[2] + (c[2] - fork[2]) * 0.85)
        trunk.beam(fork, tip, 0.055 if k < branches else 0.035, BARK if k < branches else BARK_DARK)
    trunk.beam(fork, (top[0], top[1] + ry * 0.6, top[2]), 0.045, BARK)
    return [trunk] + clumps


def leafy():
    return leafy_shape("tree_leafy")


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


FILES = {"tree_conifer": conifer, "tree_leafy": leafy, "tree_leafy_b": lambda: leafy_shape("tree_leafy_b"),
         "tree_leafy_c": lambda: leafy_shape("tree_leafy_c"), "tree_leaves_ground": leaves_ground, "tree_stump": stump, "leaf_fall": leaf_fall}

# ---------------------------------------------------------------- the season pictures

GREEN, YELLOW, ORANGE = (0.3, 0.68, 0.2), (0.95, 0.8, 0.28), (0.97, 0.5, 0.15)
STAGES = [("early autumn", 0.15), ("mid autumn", 0.45), ("late autumn", 0.75), ("start of winter", 0.95)]


def h01(*k):
    """A stable random number in [0, 1) from integers (the picture's stand in for world's seed per tree)."""
    return random.Random(hash(k) & 0xFFFFFFFF).random()


def clump_states(seed, n, p):
    """Per clump: None (fallen) or the tint, by the rule sent to world: a tree starts late or early, a few clumps turn
    first and more as the season goes on, yellow and orange mixed (more orange later), then they fall."""
    start = h01(seed, 1) * 0.55
    t = max(0.0, min(1.0, (p - start) / (0.85 - start))) ** 1.4      # every clump has turned by 85 percent of autumn
    f = max(0.0, min(1.0, (p - 0.55 - 0.3 * start) / 0.42))
    out = []
    for c in range(n):
        r = h01(seed, 2, c)
        if r < f:
            out.append(None)
        elif r < t:
            out.append(ORANGE if h01(seed, 3, c) < 0.3 + 0.6 * p else YELLOW)
        else:
            out.append(GREEN)
    return out, f


def tinted(tint):
    """The palette material with a colour multiplied in, for the leaves (world does this with its tint)."""
    key = "tint_%.2f_%.2f_%.2f" % tint
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    m = bpy.data.materials["oak"].copy()
    m.name = key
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


def place_tree(file, x, z, seed, p, tag):
    shapes = FILES[file]()
    for sh in shapes:
        sh.name = tag + "_" + sh.name
    obs = assemble(shapes, bpy.data.materials["oak"], {}, {})
    clumps = sorted([o for o in obs if "_clump_" in o.name], key=lambda o: int(o.name.rsplit("_", 1)[1]))
    states, fallen = clump_states(seed, len(clumps), p)
    turn = h01(seed, 4) * 6.28
    for o in obs:
        o.location = Vector(game_to_blender((x, 0.0, z)))
        o.rotation_euler = (0.0, 0.0, turn)
    for o, st in zip(clumps, states):
        if st is None:
            o.hide_render = True
        else:
            o.data.materials[0] = tinted(st)
    if fallen > 0.0:
        patch = leaves_ground()
        for sh in patch:
            sh.name = tag + "_ground"
        for o in assemble(patch, bpy.data.materials["oak"], {}, {}):
            o.location = Vector(game_to_blender((x, 0.0, z)))
            o.scale = (0.35 + 0.65 * fallen,) * 3
            o.data.materials[0] = tinted(ORANGE if h01(seed, 5) < 0.6 else YELLOW)


def pictures():
    os.makedirs(PICS, exist_ok=True)
    exec(open(W + "ballista/stage.py").read(), globals())
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.view_settings.view_transform = "Standard"
    shapes = ["tree_leafy", "tree_leafy_b", "tree_leafy_c", "tree_leafy", "tree_leafy_c", "tree_leafy_b", "tree_leafy", "tree_leafy_c"]
    paths = []
    for row, (label, p) in enumerate(STAGES):
        for o in list(bpy.data.objects):
            if o.type in ("MESH", "EMPTY") and o.name != "ground":
                bpy.data.objects.remove(o)
        for i, file in enumerate(shapes):
            place_tree(file, (i - 3.5) * 1.9, 0.0, 100 + i, p, "r%d_%d" % (row, i))
        sc.render.resolution_x, sc.render.resolution_y = 1920, 560
        cam = sc.camera
        cam.data.sensor_fit = "VERTICAL"
        cam.data.angle_y = math.radians(40.0)
        dist = 9.0
        pitch = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
        d = Vector((0.0, math.cos(pitch), math.sin(pitch)))
        target = Vector(game_to_blender((0.0, 1.3, 0.0)))
        cam.location = target + d * dist
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        path = PICS + "trees_row_%d.png" % row
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        subprocess.run(["python3", W + "wood-set/label_picture.py", path, path, "14", "%s@200" % label])
        paths.append(path)
    out = PICS + "trees_autumn.png"
    subprocess.run(["python3", W + "ballista/strip.py", "-v", out] + paths)
    print("wrote", out)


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
