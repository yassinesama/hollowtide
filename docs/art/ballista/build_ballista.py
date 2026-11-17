"""The ballista mast, rebuilt as the anti air tower (Yassine, 17 Nov: "a proper huge anti aerial thing ... the crossbow on
top should be twice as big as the arrow [tower's]"), and its bolt as a model of its own ("a big arrow made of wood").

All wood, a level 1 building: a log trestle on crossed sole beams, a plank nest with a rope rail, a turntable and yoke,
and on it a great bow on a long stock, two rope torsion springs, a winch and a hauling rope. Same part names, pivots and
rig as the oak ballista_mast (build_oak.py, README.md in Art/Models/oak), so feel's CreatureMotion and world's loader keep
working, plus three new parts: _claw (child of the nock, rides the draw), _winch (spins about local x while drawing) and
_haul (the rope from the winch to the claw, scale local z by (HAUL - pull) / HAUL).

Run in Blender (live or headless):  exec(open(this_file).read())  or  Blender -b -P build_ballista.py
It reuses build_oak.py's shapes and palette, writes ballista_mast.glb and ballista_bolt.glb into OUT, and leaves the
models standing in the scene at rest for pictures (pose() and the STRIPS below).
Coordinates are the game's (x right, y up, z forward, as in build_oak.py); game_to_blender() turns them for Blender.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
OUT = os.path.join(REPO, "docs", "art", "ballista")
GAME_OUT = os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Feel", "ballista")
os.environ.setdefault("OAK_OUT", OUT)          # build_oak writes nothing into the repo's oak folder from here
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Models", "oak"))
import build_oak as oak                         # noqa: E402
from build_oak import Shape, game_to_blender, limb_tip, bow_parts, bow_pivots, bow_draw, game_matrix   # noqa: E402

NAME = "ballista_mast"
NEST = 2.2                                      # the nest's plank floor
CRADLE_UP = 0.62                                # the trunnion over the nest floor
SWIVEL = (0.0, NEST, 0.0)
CRADLE = (0.0, NEST + CRADLE_UP, 0.0)
ARC, FRONT, SPREAD, BY = 1.15, 0.75, math.radians(64), 0.12   # the great bow, in the cradle's frame (arrow tower: 0.62, 0.42, 62)
TIP = limb_tip(ARC, FRONT, SPREAD, BY)          # right limb tip: x 1.03, so the bow spans 2.07 (the arrow tower's 1.09)
PULL = 0.5                                      # full draw, the nock back along -z
BOLT_LONG, BOLT_R = 1.7, 0.042
WINCH = (0.0, 0.17, -0.9)                       # the winch drum's axle, cradle frame
HAUL_FROM = (0.0, 0.17, -0.83)                  # where the hauling rope leaves the drum
CLAW_BACK = -0.2                                # the claw's tail, behind the nock
HAUL = (TIP[2] + CLAW_BACK) - HAUL_FROM[2]      # rope length at rest


def bolt(s, at, long=BOLT_LONG, r=BOLT_R, back=False):
    """An all wood bolt lying along +z with its tail at `at` (along -z with its tip at `at` when back): a pale shaft, a
    charred fire hardened point, two rope bindings and three wooden vanes."""
    x, y, z = at
    k = -1.0 if back else 1.0
    z0 = z - long if back else z
    P = lambda f: (x, y, z0 + long * f)
    s.cyl(P(0.0), P(0.84), r, "cut", sides=6, chamfer=0.0)
    s.lathe(P(0.82), P(1.0), [(0, r * 1.5), (0.3, r * 1.9), (1, 0)], "coal", sides=6, smooth=False)
    s.lathe(P(0.8), P(0.84), [(0, r * 1.55), (1, r * 1.55)], "bark", sides=6, smooth=False)
    for f in (0.2, 0.62):
        s.lathe(P(f - 0.012), P(f + 0.012), [(0, r * 1.3), (1, r * 1.3)], "rope", sides=6, smooth=False)
    for i in range(3):
        a = math.pi / 2 + 2 * math.pi * i / 3
        d, n, th = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)), 0.01
        pts = [(x + d[0] * r * 0.8 + n[0] * th, y + d[1] * r * 0.8 + n[1] * th), (x + d[0] * r * 4.0 + n[0] * th, y + d[1] * r * 4.0 + n[1] * th),
               (x + d[0] * r * 4.0 - n[0] * th, y + d[1] * r * 4.0 - n[1] * th), (x + d[0] * r * 0.8 - n[0] * th, y + d[1] * r * 0.8 - n[1] * th)]
        s.prism(pts, z0 + long * 0.03, z0 + long * 0.2, "plank")
    _ = k


def build_frame():
    t = Shape(NAME + "_frame")
    t.box((0.0, 0.09, 0.0), (1.92, 0.18, 0.24), "bark", chamfer=0.03)      # crossed sole beams
    t.box((0.0, 0.09, 0.0), (0.24, 0.18, 1.92), "bark", chamfer=0.03)
    feet = [(-0.8, -0.8), (0.8, -0.8), (0.8, 0.8), (-0.8, 0.8)]
    lean = 0.52

    def on_leg(x, z, y):
        f = y / NEST
        return (x + (x * lean - x) * f, y, z + (z * lean - z) * f)

    for x, z in feet:
        t.box((x, 0.08, z), (0.3, 0.16, 0.3), "peg", chamfer=0.0)
        t.cyl((x, 0.1, z), on_leg(x, z, NEST - 0.1), 0.095, "frame", sides=6, chamfer=0.0)
    for i in range(4):
        (x0, z0), (x1, z1) = feet[i], feet[(i + 1) % 4]
        t.beam(on_leg(x0, z0, 0.3), on_leg(x1, z1, 1.2), 0.07, "frame")    # an X brace on each side
        t.beam(on_leg(x1, z1, 0.3), on_leg(x0, z0, 1.2), 0.07, "frame")
        t.beam(on_leg(x0, z0, 1.22), on_leg(x1, z1, 1.22), 0.085, "table")  # the ring beams
        t.beam(on_leg(x0, z0, 1.78), on_leg(x1, z1, 1.78), 0.07, "frame")
        mid = [(a + b) / 2 for a, b in zip(on_leg(x0, z0, 0.75), on_leg(x1, z1, 0.75))]
        t.lathe((mid[0], mid[1] - 0.05, mid[2]), (mid[0], mid[1] + 0.05, mid[2]), [(0, 0.075), (1, 0.075)], "rope", sides=6, smooth=False)  # lashing where the X crosses
    t.beam(on_leg(-0.8, -0.8, 1.22), on_leg(0.8, 0.8, 1.22), 0.07, "frame")
    t.beam(on_leg(0.8, -0.8, 1.22), on_leg(-0.8, 0.8, 1.22), 0.07, "frame")
    t.cyl((0.0, 1.22, 0.0), (0.0, NEST - 0.1, 0.0), 0.15, "frame", sides=8, chamfer=0.0)   # the king post under the turntable
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        t.beam((0.0, NEST - 0.75, 0.0), (0.78 * math.sin(a), NEST - 0.12, 0.78 * math.cos(a)), 0.06, "frame")
    # the nest: a round plank floor on a rim, seams across it
    t.lathe((0.0, NEST - 0.1, 0.0), (0.0, NEST, 0.0), [(0, 0.9), (1, 0.9)], "table", sides=12, smooth=False)
    t.lathe((0.0, NEST - 0.14, 0.0), (0.0, NEST - 0.08, 0.0), [(0, 0.95), (1, 0.95)], "frame", sides=12, smooth=False)
    for k in range(-3, 4):
        x = k * 0.24
        t.box((x, NEST + 0.003, 0.0), (0.018, 0.008, 2 * math.sqrt(0.86 ** 2 - x ** 2)), "seam", chamfer=0.0)
    # the rail: posts with two rope rails, open at the ladder (south)
    posts = []
    for k in range(10):
        a = 2 * math.pi * k / 10
        if math.cos(a) < -0.9:
            posts.append(None)
            continue
        x, z = 0.86 * math.sin(a), 0.86 * math.cos(a)
        t.cyl((x, NEST, z), (x, NEST + 0.46, z), 0.038, "frame", sides=4, chamfer=0.0)
        posts.append((x, z))
    for a, b in zip(posts, posts[1:] + posts[:1]):
        if a and b:
            t.cyl((a[0], NEST + 0.4, a[1]), (b[0], NEST + 0.38, b[1]), 0.018, "rope", sides=4, chamfer=0.0)
    # the ladder up the south face
    for sx in (-1.0, 1.0):
        t.cyl((sx * 0.2, 0.0, -0.96), (sx * 0.2, NEST + 0.3, -0.84), 0.03, "frame", sides=6, chamfer=0.0)
    for k in range(7):
        y = 0.3 + k * 0.3
        z = -0.96 + (y / (NEST + 0.3)) * 0.12
        t.cyl((-0.2, y, z), (0.2, y, z), 0.024, "peg", sides=4, chamfer=0.0)
    # a coil of spare cord on the nest, and a bundle of spare bolts on two trestles on the ground
    t.lathe((0.5, NEST, -0.45), (0.5, NEST + 0.07, -0.45), [(0, 0.14), (1, 0.12)], "rope", sides=8, smooth=False)
    for z in (-0.5, 0.45):
        t.box((0.5, 0.2, z), (0.44, 0.06, 0.08), "frame", chamfer=0.01)
        for sx in (-1.0, 1.0):
            t.beam((0.5 + sx * 0.18, 0.0, z), (0.5 + sx * 0.12, 0.2, z), 0.05, "frame")
    for dx, dy in ((-0.06, 0.0), (0.06, 0.0)):
        bolt(t, (0.5 + dx, 0.27 + dy, -0.85), long=1.6, r=0.035)
    t.lathe((0.5, 0.29, 0.0 - 0.03), (0.5, 0.29, 0.03), [(0, 0.13), (1, 0.13)], "rope", sides=8, smooth=False)
    return t


def build_swivel():
    sw = Shape(NAME + "_swivel")    # the turntable and its yoke on the nest floor: turn it about local y to aim
    sw.lathe((0.0, 0.0, 0.0), (0.0, 0.1, 0.0), [(0, 0.5), (1, 0.46)], "table", sides=12, smooth=False)
    sw.lathe((0.0, 0.1, 0.0), (0.0, 0.15, 0.0), [(0, 0.32), (1, 0.29)], "frame", sides=10, smooth=False)
    for k in range(6):   # push handles round the turntable
        a = 2 * math.pi * k / 6 + math.pi / 6
        sw.cyl((0.45 * math.sin(a), 0.05, 0.45 * math.cos(a)), (0.62 * math.sin(a), 0.05, 0.62 * math.cos(a)), 0.026, "peg", sides=4, chamfer=0.0)
    for sx in (-1.0, 1.0):
        sw.box((sx * 0.21, (0.15 + CRADLE_UP + 0.1) / 2, 0.0), (0.09, CRADLE_UP - 0.05, 0.3), "frame", chamfer=0.0)
        sw.beam((sx * 0.21, 0.15, -0.38), (sx * 0.21, CRADLE_UP - 0.18, -0.06), 0.055, "frame")
        sw.beam((sx * 0.21, 0.15, 0.38), (sx * 0.21, CRADLE_UP - 0.18, 0.06), 0.055, "frame")
        sw.cyl((sx * 0.255, CRADLE_UP, 0.0), (sx * 0.31, CRADLE_UP, 0.0), 0.065, "peg", sides=8, chamfer=0.01)
    return sw


def build_cradle():
    c = Shape(NAME + "_cradle")     # the stock on its trunnion: tilt it about local x, negative raises the bolt
    c.cyl((-0.21, 0.0, 0.0), (0.21, 0.0, 0.0), 0.05, "peg", sides=8, chamfer=0.0)
    c.box((0.0, 0.0, -0.06), (0.22, 0.14, 1.96), "frame", chamfer=0.02)
    c.box((0.0, 0.072, -0.1), (0.07, 0.012, 1.7), "seam", chamfer=0.0)       # the groove the bolt runs in
    for sx in (-1.0, 1.0):          # the torsion springs: two twisted rope skeins in a wooden frame at the grip
        c.cyl((sx * 0.21, BY - 0.24, FRONT), (sx * 0.21, BY + 0.3, FRONT), 0.085, "rope", sides=8, chamfer=0.0)
        for y in (BY - 0.12, BY + 0.18):
            c.lathe((sx * 0.21, y - 0.02, FRONT), (sx * 0.21, y + 0.02, FRONT), [(0, 0.1), (1, 0.1)], "bark", sides=8, smooth=False)
        c.box((sx * 0.37, BY + 0.03, FRONT), (0.08, 0.66, 0.16), "frame", chamfer=0.015)
        c.lathe((sx * 0.21, BY + 0.34, FRONT), (sx * 0.21, BY + 0.42, FRONT), [(0, 0.06), (1, 0.06)], "peg", sides=8, smooth=False)   # the twisting levers' hubs
        c.beam((sx * 0.21, BY + 0.42, FRONT - 0.16), (sx * 0.21, BY + 0.42, FRONT + 0.16), 0.035, "peg")
    for y in (BY + 0.32, BY - 0.26):
        c.box((0.0, y, FRONT), (0.86, 0.08, 0.2), "table", chamfer=0.015)
    for sx in (-1.0, 1.0):          # the winch's brackets and two side grips to swing the stock
        c.box((sx * 0.2, 0.12, WINCH[2]), (0.04, 0.16, 0.14), "frame", chamfer=0.01)
        c.cyl((sx * 0.11, 0.0, -0.7), (sx * 0.34, -0.06, -0.86), 0.028, "peg", sides=6, chamfer=0.0)
    return c


def build_bow():
    shapes = bow_parts(NAME, ARC, FRONT, SPREAD, "bark", 0.072, 0.022)
    for s in shapes:                # a rope wrap near each tip, the tips capped
        if "_limb_" in s.name:
            sign = 1.0 if s.name.endswith("_r") else -1.0
            for f in (0.78, 0.92):
                a = sign * SPREAD * f
                p = Vector((ARC * math.sin(a), 0.0, ARC * (math.cos(a) - 1.0)))
                along = Vector((math.cos(a), 0.0, -math.sin(a))) * 0.025
                s.lathe(tuple(p - along), tuple(p + along), [(0, 0.09), (1, 0.09)], "rope", sides=6, smooth=False)
    return shapes


def build_parts():
    claw = Shape(NAME + "_claw")    # child of the nock: the slide that holds the cord, it rides the draw
    claw.box((0.0, -0.035, CLAW_BACK / 2), (0.17, 0.06, -CLAW_BACK + 0.06), "peg", chamfer=0.012)
    for sx in (-1.0, 1.0):
        claw.box((sx * 0.055, 0.0, 0.0), (0.04, 0.07, 0.06), "peg", chamfer=0.008)
    winch = Shape(NAME + "_winch")  # the drum across the stock's tail: spin it about local x while drawing
    winch.cyl((-0.17, 0.0, 0.0), (0.17, 0.0, 0.0), 0.06, "rope", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        winch.cyl((sx * 0.2, 0.0, 0.0), (sx * 0.24, 0.0, 0.0), 0.05, "peg", sides=8, chamfer=0.0)
        for k in range(4):
            a = k * math.pi / 2 + (math.pi / 4 if sx > 0 else 0.0)
            winch.cyl((sx * 0.25, 0.0, 0.0), (sx * 0.25, 0.2 * math.sin(a), 0.2 * math.cos(a)), 0.022, "frame", sides=4, chamfer=0.0)
    haul = Shape(NAME + "_haul")    # tied at the drum, runs along +z to the claw's tail: scale local z by (HAUL - pull) / HAUL
    haul.cyl((0.0, 0.0, 0.0), (0.0, 0.0, HAUL), 0.016, "rope", sides=5, chamfer=0.0)
    b = Shape(NAME + "_bolt")       # child of the nock, its tail on the cord: rides the draw, hide it on the shot
    bolt(b, (0.0, 0.0, 0.0))
    return [claw, winch, haul, b]


def build_flying_bolt():
    f = Shape("ballista_bolt")      # the bolt in flight, its own file: origin at the tip, the shaft back along -z
    bolt(f, (0.0, 0.0, 0.0), back=True)
    return [f]


def pivots():
    p = {NAME + "_swivel": SWIVEL, NAME + "_cradle": CRADLE, **bow_pivots(NAME, CRADLE, ARC, FRONT, SPREAD, BY)}
    nock = p[NAME + "_nock"]
    cx, cy, cz = CRADLE
    p.update({NAME + "_bolt": nock, NAME + "_claw": nock,
              NAME + "_winch": (cx + WINCH[0], cy + WINCH[1], cz + WINCH[2]),
              NAME + "_haul": (cx + HAUL_FROM[0], cy + HAUL_FROM[1], cz + HAUL_FROM[2])})
    return p


CHILDREN = {NAME + "_cradle": NAME + "_swivel", NAME + "_limb_l": NAME + "_cradle", NAME + "_limb_r": NAME + "_cradle",
            NAME + "_cord_l": NAME + "_limb_l", NAME + "_cord_r": NAME + "_limb_r", NAME + "_nock": NAME + "_cradle",
            NAME + "_bolt": NAME + "_nock", NAME + "_claw": NAME + "_nock", NAME + "_winch": NAME + "_cradle", NAME + "_haul": NAME + "_cradle"}


def assemble(shapes, mat, empties=()):
    for n in [s.name for s in shapes] + list(empties):
        for store in (bpy.data.objects, bpy.data.meshes):
            if n in store:
                store.remove(store[n])
    obs = [s.object(mat) for s in shapes]
    for e in empties:
        ob = bpy.data.objects.new(e, None)
        ob.empty_display_size = 0.05
        bpy.context.scene.collection.objects.link(ob)
        obs.append(ob)
    piv = pivots()
    for ob in obs:
        if ob.name in piv:
            ob.location = game_to_blender(piv[ob.name])
    names = {ob.name for ob in obs}
    for child, parent in CHILDREN.items():
        if child in names and parent in names:
            c, p = bpy.data.objects[child], bpy.data.objects[parent]
            c.parent = p
            c.matrix_parent_inverse = Matrix()
            c.location = Vector(game_to_blender(piv[child])) - Vector(game_to_blender(piv[parent]))
    bpy.context.view_layer.update()
    return obs


def tris(obs):
    return sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in obs if ob.type == "MESH")


def build(export=True):
    mat = bpy.data.materials.get("oak")
    if mat is None:
        palette, _ = oak.write_pictures(OUT)
        mat = oak.material("oak", palette)
    tower = assemble([build_frame(), build_swivel(), build_cradle()] + build_bow() + build_parts(), mat, empties=[NAME + "_nock"])
    flying = assemble(build_flying_bolt(), mat)
    if export:   # into feel's art folder, where the art table finds them (world, 17 Nov); only one file of each name under Assets
        os.makedirs(GAME_OUT, exist_ok=True)
        oak.export(os.path.join(GAME_OUT, NAME + ".glb"), tower)
        oak.export(os.path.join(GAME_OUT, "ballista_bolt.glb"), flying)
    print("ballista_mast tris", tris(tower), "bow span", round(2 * TIP[0], 2), "haul", round(HAUL, 3), "ballista_bolt tris", tris(flying))
    return tower, flying


def drawn(pull=PULL):
    pose = bow_draw(pull, NAME, ARC, FRONT, SPREAD, BY)
    pose[NAME + "_haul"] = [("sz", (HAUL - pull) / HAUL)]
    pose[NAME + "_winch"] = [("rx", -math.degrees(pull / 0.06))]
    return pose


def pose(moves_by_part):
    """Rest, then the given moves about each part's own pivot (build_oak's game_matrix). ("hide",) hides a part."""
    piv = pivots()
    for name in list(piv) + [NAME + "_nock"]:
        ob = bpy.data.objects.get(name)
        if ob is None:
            continue
        rest = Vector(game_to_blender(piv[name]))
        parent = CHILDREN.get(name)
        if parent:
            rest = rest - Vector(game_to_blender(piv[parent]))
        moves = moves_by_part.get(name, [])
        ob.hide_render = ob.hide_viewport = any(m[0] == "hide" for m in moves)
        ob.matrix_basis = Matrix.Translation(rest) @ game_matrix([m for m in moves if m[0] != "hide"])
    bpy.context.view_layer.update()


if __name__ == "__main__" and not globals().get("NO_BUILD"):
    build()
