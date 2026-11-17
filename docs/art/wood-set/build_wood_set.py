"""Three wooden models in the oak family of the great ballista (design, 17 Nov, from Yassine): the volley tower, the lever on
a post and the belt switch (railway points for belts). Same palette, axes and rules as build_oak.py (README.md in
Art/Models/oak): game coordinates (x right, y up, z forward), origin in the middle of what the model stands on, every moving
part its own node on its real joint.

Run in Blender:  exec(open(this_file).read())  (set NO_BUILD = True first to only load the functions).
Writes into unity/Assets/Hollowtide/Art/Feel/wood-set/:
  volley_tower.glb, volley_arrow.glb, lever.glb, belt_switch_right.glb, belt_switch_left.glb
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
OUT = os.path.join(REPO, "docs", "art", "wood-set")
GAME_OUT = os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Feel", "wood-set")
os.environ.setdefault("OAK_OUT", OUT)
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Models", "oak"))
import build_oak as oak   # noqa: E402
from build_oak import Shape, game_to_blender, game_matrix, tread, rails, arm_path, arrow_mark, TOP, HALF, WIDTH, FORK, LEG_R   # noqa: E402

# ---------------------------------------------------------------- shared

def assemble(shapes, mat, pivots, children, empties=()):
    """Objects for the shapes plus empty nodes, each at its pivot (game coordinates), children under their parents."""
    for n in [s.name for s in shapes] + list(empties):
        for store in (bpy.data.objects, bpy.data.meshes):
            if n in store:
                store.remove(store[n])
    band = bpy.data.materials.get("oak_tread")
    obs = [s.object(band, tread=True) if s.vuv is not None else s.object(mat) for s in shapes]
    for e in empties:
        ob = bpy.data.objects.new(e, None)
        ob.empty_display_size = 0.05
        bpy.context.scene.collection.objects.link(ob)
        obs.append(ob)
    for ob in obs:
        if ob.name in pivots:
            ob.location = game_to_blender(pivots[ob.name])
    names = {ob.name for ob in obs}
    for child, parent in children.items():
        if child in names and parent in names:
            c, p = bpy.data.objects[child], bpy.data.objects[parent]
            c.parent = p
            c.matrix_parent_inverse = Matrix()
            c.location = Vector(game_to_blender(pivots[child])) - Vector(game_to_blender(pivots[parent]))
    bpy.context.view_layer.update()
    return obs


def pose(pivots, children, moves_by_part):
    """Rest, then moves about each part's own pivot (build_oak's game_matrix). ("hide",) hides a part."""
    for name, at in pivots.items():
        ob = bpy.data.objects.get(name)
        if ob is None:
            continue
        rest = Vector(game_to_blender(at))
        if name in children:
            rest = rest - Vector(game_to_blender(pivots[children[name]]))
        moves = moves_by_part.get(name, [])
        ob.hide_render = ob.hide_viewport = any(m[0] == "hide" for m in moves)
        ob.matrix_basis = Matrix.Translation(rest) @ game_matrix([m for m in moves if m[0] != "hide"])
    bpy.context.view_layer.update()


def tris(obs):
    return sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in obs if ob.type == "MESH")


def small_arrow(s, tail, long=0.7, r=0.014, back=False, vanes=3):
    """A volley arrow lying along +z from its tail (along -z from its tip at `tail` when back): pale shaft, charred point,
    three wooden vanes."""
    x, y, z = tail
    z0 = z - long if back else z
    P = lambda f: (x, y, z0 + long * f)
    s.cyl(P(0.0), P(0.86), r, "cut", sides=5, chamfer=0.0)
    s.lathe(P(0.84), P(1.0), [(0, r * 1.8), (0.3, r * 2.2), (1, 0)], "coal", sides=5, smooth=False)
    for i in range(vanes):
        a = math.pi / 2 + 2 * math.pi * i / vanes
        d, n, th = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)), 0.006
        pts = [(x + d[0] * r + n[0] * th, y + d[1] * r + n[1] * th), (x + d[0] * r * 4.2 + n[0] * th, y + d[1] * r * 4.2 + n[1] * th),
               (x + d[0] * r * 4.2 - n[0] * th, y + d[1] * r * 4.2 - n[1] * th), (x + d[0] * r - n[0] * th, y + d[1] * r - n[1] * th)]
        s.prism(pts, z0 + long * 0.03, z0 + long * 0.22, "plank")


def ladder(t, x0, z_foot, z_top, top, rungs):
    for sx in (-1.0, 1.0):
        t.cyl((x0 + sx * 0.18, 0.0, z_foot), (x0 + sx * 0.18, top, z_top), 0.028, "frame", sides=6, chamfer=0.0)
    for k in range(rungs):
        y = 0.28 + k * (top - 0.4) / max(1, rungs - 1)
        z = z_foot + (y / top) * (z_top - z_foot)
        t.cyl((x0 - 0.18, y, z), (x0 + 0.18, y, z), 0.022, "peg", sides=4, chamfer=0.0)


# ---------------------------------------------------------------- 1. the volley tower: a tilted rack of twelve small bows

V = "volley_tower"
V_DECK = 1.1
V_SWIVEL = (0.0, V_DECK, 0.0)
V_RACK_UP = 0.78                      # the rack's trunnion over the deck
V_RACK = (0.0, V_DECK + V_RACK_UP, 0.0)
V_TILT = -42.0                        # the rack is built leaning back so the arrows point 42 degrees up (a high arc)
V_ROWS, V_COLS = (-0.3, 0.0, 0.3), (-0.45, -0.15, 0.15, 0.45)
V_BOW_ARC, V_BOW_SPREAD, V_BOW_FRONT = 0.18, math.radians(58), 0.3
V_DRAW = 0.12
V_ARROW = 0.7


def volley_frame():
    t = Shape(V + "_frame")
    p = 0.7
    posts = [(-p, -p), (p, -p), (p, p), (-p, p)]
    for x, z in posts:
        t.cyl((x, 0.0, z), (x, V_DECK + 0.32, z), 0.1, "frame", sides=8, chamfer=0.0)
        t.box((x, 0.06, z), (0.28, 0.12, 0.28), "peg", chamfer=0.0)
    for a, b in zip(posts, posts[1:] + posts[:1]):
        t.beam((a[0], 0.2, a[1]), (b[0], V_DECK - 0.22, b[1]), 0.065, "frame")
        t.beam((b[0], 0.2, b[1]), (a[0], V_DECK - 0.22, a[1]), 0.065, "frame")
        mid = ((a[0] + b[0]) / 2, (V_DECK - 0.02) / 2, (a[1] + b[1]) / 2)
        t.lathe((mid[0], mid[1] - 0.04, mid[2]), (mid[0], mid[1] + 0.04, mid[2]), [(0, 0.07), (1, 0.07)], "rope", sides=6, smooth=False)
        t.cyl((a[0], V_DECK + 0.26, a[1]), (b[0], V_DECK + 0.24, b[1]), 0.018, "rope", sides=4, chamfer=0.0)   # the rope rail
    t.box((0.0, V_DECK - 0.08, 0.0), (1.66, 0.16, 1.66), "frame", chamfer=0.015)
    for k in (-1, 0, 1):
        t.box((k * 0.5, V_DECK + 0.005, 0.0), (0.48, 0.02, 1.6), "table", chamfer=0.006)
    ladder(t, 0.0, -0.92, -0.8, V_DECK, 4)
    # a sheaf of spare arrows standing in a tub at the south-west corner, tied round the middle
    t.lathe((-0.5, V_DECK, -0.5), (-0.5, V_DECK + 0.22, -0.5), [(0, 0.13), (1, 0.15)], "frame", sides=8, smooth=False)
    for k in range(7):
        a = 2 * math.pi * k / 7
        x, z = -0.5 + 0.07 * math.cos(a), -0.5 + 0.07 * math.sin(a)
        t.cyl((x, V_DECK + 0.1, z), (x + 0.02 * math.cos(a), V_DECK + 0.72, z + 0.02 * math.sin(a)), 0.012, "cut", sides=4, chamfer=0.0)
        t.box((x + 0.02 * math.cos(a), V_DECK + 0.64, z + 0.02 * math.sin(a)), (0.05, 0.12, 0.012), "plank", chamfer=0.0)
    t.lathe((-0.5, V_DECK + 0.4, -0.5), (-0.5, V_DECK + 0.45, -0.5), [(0, 0.1), (1, 0.1)], "rope", sides=8, smooth=False)
    return t


def volley_swivel():
    sw = Shape(V + "_swivel")    # turntable and yoke on the deck: turn it about local y to aim
    sw.lathe((0.0, 0.0, 0.0), (0.0, 0.09, 0.0), [(0, 0.42), (1, 0.38)], "table", sides=12, smooth=False)
    sw.box((0.0, 0.14, 0.0), (1.56, 0.1, 0.18), "frame", chamfer=0.012)          # the cross beam the uprights stand on
    for sx in (-1.0, 1.0):
        sw.box((sx * 0.74, (0.14 + V_RACK_UP + 0.1) / 2, 0.0), (0.08, V_RACK_UP - 0.04, 0.2), "frame", chamfer=0.0)
        sw.beam((sx * 0.74, 0.18, -0.3), (sx * 0.74, V_RACK_UP - 0.2, -0.04), 0.05, "frame")
        sw.cyl((sx * 0.78, V_RACK_UP, 0.0), (sx * 0.83, V_RACK_UP, 0.0), 0.05, "peg", sides=8, chamfer=0.0)
    return sw


def bow_arc(cx, cy, cz):
    """Points of one small bow lying flat, from its left tip round to its right tip, and the tips."""
    pts = []
    for i in range(5):
        a = -V_BOW_SPREAD + 2 * V_BOW_SPREAD * i / 4
        pts.append((cx + V_BOW_ARC * math.sin(a), cy, cz + V_BOW_FRONT + V_BOW_ARC * (math.cos(a) - 1.0)))
    return pts


def volley_rack():
    """The rack and what rides in it, built facing +z then leant back by V_TILT, all about the rack's trunnion."""
    r = Shape(V + "_rack")       # tilt it about local x; turns with the swivel
    sd = Shape(V + "_strings_drawn")   # the twelve strings pulled back to the nocks: shown loaded, hidden on the loose
    sl = Shape(V + "_strings_loose")   # the same strings straight between the tips: shown after the loose
    ar = Shape(V + "_arrows")          # the twelve arrows on the rack: hidden on the loose, back on the reload
    r.cyl((-0.86, 0.0, 0.0), (0.86, 0.0, 0.0), 0.045, "peg", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):     # an open frame: a front and a back stile on each side, joined at top and bottom
        for z in (V_BOW_FRONT, -0.12):
            r.box((sx * 0.66, 0.0, z), (0.07, 1.04, 0.07), "frame", chamfer=0.0)
        for y in (-0.48, 0.48):
            r.box((sx * 0.66, y, (V_BOW_FRONT - 0.12) / 2), (0.07, 0.07, V_BOW_FRONT + 0.19), "frame", chamfer=0.0)
    for y in (-0.48, 0.48):
        r.box((0.0, y, V_BOW_FRONT), (1.4, 0.07, 0.07), "frame", chamfer=0.0)
        r.box((0.0, y, -0.12), (1.4, 0.07, 0.07), "frame", chamfer=0.0)
    for y in V_ROWS:                     # a shelf under each row, the arrows lying on it
        r.box((0.0, y - 0.05, 0.16), (1.26, 0.03, 0.42), "table", chamfer=0.0)
        for x in V_COLS:
            pts = bow_arc(x, y, 0.0)
            for a, b in zip(pts, pts[1:]):
                r.beam(a, b, 0.032, "bark")
            r.box((x, y, V_BOW_FRONT - 0.01), (0.05, 0.05, 0.05), "peg", chamfer=0.0)   # the grip on the shelf's front
            l, rt = pts[0], pts[-1]
            nock = (x, y, l[2] - V_DRAW)
            sd.cyl(l, nock, 0.007, "rope", sides=4, chamfer=0.0)
            sd.cyl(rt, nock, 0.007, "rope", sides=4, chamfer=0.0)
            sl.cyl(l, rt, 0.007, "rope", sides=4, chamfer=0.0)
            small_arrow(ar, (x, y + 0.012, nock[2]), V_ARROW, vanes=2)
    for s in (r, sd, sl, ar):
        s.tip(V_TILT)
    return [r, sd, sl, ar]


def volley_flying_arrow():
    f = Shape("volley_arrow")    # one arrow of the volley in flight, its own file: origin at the tip, shaft back along -z
    small_arrow(f, (0.0, 0.0, 0.0), V_ARROW, back=True)
    return [f]


V_PIVOTS = {V + "_swivel": V_SWIVEL, V + "_rack": V_RACK, V + "_strings_drawn": V_RACK, V + "_strings_loose": V_RACK, V + "_arrows": V_RACK}
V_CHILDREN = {V + "_rack": V + "_swivel", V + "_strings_drawn": V + "_rack", V + "_strings_loose": V + "_rack", V + "_arrows": V + "_rack"}


# ---------------------------------------------------------------- 2. the lever on a post

L = "lever"
L_PIVOT = (0.0, 0.92, -0.1)          # the arm's pin, on the post's south face
L_ARM_LONG, L_TAIL = 0.72, 0.2
L_UP = 35.0                          # the arm is built up: the handle 35 degrees over level; down is rx -70
L_PULLEY = (0.0, 0.14, 0.24)         # the rope's wheel at the post's foot (north side): the rope leaves from here
L_DOWN = -70.0


def lever_tail(angle_deg):
    a = math.radians(angle_deg)
    return Vector(L_PIVOT) + Vector((0.0, -math.sin(a), math.cos(a))) * L_TAIL   # the short end, behind the pin


def lever_frame():
    t = Shape(L + "_frame")
    t.box((0.0, 0.07, 0.0), (0.86, 0.14, 0.2), "bark", chamfer=0.02)
    t.box((0.0, 0.07, 0.0), (0.2, 0.14, 0.86), "bark", chamfer=0.02)
    t.box((0.0, 0.22, 0.0), (0.34, 0.16, 0.34), "frame", chamfer=0.02)
    t.box((0.0, 0.75, 0.0), (0.16, 1.1, 0.16), "frame", chamfer=0.015)      # the post, 1.3 tall
    t.lathe((0.0, 1.3, 0.0), (0.0, 1.36, 0.0), [(0, 0.11), (1, 0.09)], "peg", sides=8, smooth=False)
    t.cyl((0.0, 1.36, 0.0), (0.0, 2.15, 0.0), 0.025, "peg", sides=6, chamfer=0.0)   # the flag pole
    for sx in (-1.0, 1.0):     # two cheeks the arm's pin sits in, and two braces at the foot
        t.box((sx * 0.07, L_PIVOT[1], L_PIVOT[2] - 0.03), (0.03, 0.16, 0.1), "peg", chamfer=0.0)
        t.beam((sx * 0.38, 0.14, 0.0), (sx * 0.06, 0.6, 0.0), 0.05, "frame")
    t.cyl((-0.1, L_PIVOT[1], L_PIVOT[2] - 0.03), (0.1, L_PIVOT[1], L_PIVOT[2] - 0.03), 0.02, "peg", sides=6, chamfer=0.0)
    px, py, pz = L_PULLEY       # the pulley at the foot, in a fork
    t.cyl((px - 0.04, py, pz), (px + 0.04, py, pz), 0.08, "peg", sides=10, chamfer=0.0)
    for sx in (-1.0, 1.0):
        t.box((sx * 0.06, py, pz - 0.04), (0.02, 0.2, 0.14), "frame", chamfer=0.0)
    return t


def lever_arm():
    a = Shape(L + "_arm")        # the arm on its pin: turn it about local x, rest up, rx -70 down
    u = math.radians(L_UP)
    d = Vector((0.0, math.sin(u), -math.cos(u)))
    tail = Vector((0.0, -math.sin(u), math.cos(u))) * L_TAIL
    a.cyl(tuple(tail), tuple(d * L_ARM_LONG), 0.04, "frame", sides=6, chamfer=0.0)
    end = d * L_ARM_LONG
    a.cyl((end.x - 0.09, end.y, end.z), (end.x + 0.09, end.y, end.z), 0.035, "rope", sides=6, chamfer=0.0)   # the grip, rope wound
    a.lathe(tuple(end + d * 0.0), tuple(end + d * 0.12), [(0, 0.06), (0.5, 0.075), (1, 0.0)], "pot_red", sides=8, smooth=False)   # the red knob
    a.lathe(tuple(tail - d * 0.0), tuple(tail + Vector((0.0, -0.03, 0.0))), [(0, 0.03), (1, 0.03)], "peg", sides=6, smooth=False)   # the rope's eye
    return a


def lever_flags():
    up = Shape(L + "_flag_up")       # green, high on the pole: shown when the lever is up
    up.prism([(0.02, 2.12), (0.36, 2.06), (0.36, 1.86), (0.02, 1.8)], -0.012, 0.012, "leaf")
    down = Shape(L + "_flag_down")   # yellow, low on the pole: shown when the lever is down
    down.prism([(0.02, 1.7), (0.36, 1.64), (0.36, 1.44), (0.02, 1.38)], -0.012, 0.012, "gold")
    return [up, down]


def lever_rope():
    """The short rope from the arm's tail down to the pulley: tied at the pulley's top (its pivot), along local +y to the
    tail. Down: turn it about local x by L_ROPE_DOWN[0] and scale local y by L_ROPE_DOWN[1]."""
    s = Shape(L + "_rope")
    top = Vector(L_PULLEY) + Vector((0.0, 0.08, 0.0))
    up_tail = lever_tail(L_UP)
    d = up_tail - top
    s.cyl((0.0, 0.0, 0.0), tuple(d), 0.012, "rope", sides=4, chamfer=0.0)
    return s


def lever_rope_down():
    top = Vector(L_PULLEY) + Vector((0.0, 0.08, 0.0))
    a, b = lever_tail(L_UP) - top, lever_tail(L_UP + L_DOWN) - top
    ang = math.degrees(math.atan2(b.z, b.y) - math.atan2(a.z, a.y))
    return ang, b.length / a.length


L_PIVOTS = {L + "_flag_up": (0.0, 0.0, 0.0), L + "_flag_down": (0.0, 0.0, 0.0), L + "_arm": L_PIVOT, L + "_rope": tuple(Vector(L_PULLEY) + Vector((0.0, 0.08, 0.0))), L + "_rope_out": L_PULLEY}
L_CHILDREN = {}


# ---------------------------------------------------------------- 3. the belt switch: railway points for belts

def switch_parts(side):
    """side +1: in from the south, out north (ahead) or east (the side exit); -1: the side exit is west."""
    n = f"belt_switch_{'right' if side > 0 else 'left'}"
    f = Shape(n + "_frame")
    low = oak.RAIL_LOW
    f.box((0.0, (low + TOP - 0.01) / 2, 0.0), (FORK, TOP - 0.01 - low, FORK), "frame")
    f.lathe((0.0, TOP - 0.04, 0.0), (0.0, TOP, 0.0), [(0, FORK / 2 - 0.04), (1, FORK / 2 - 0.04)], "slat", sides=16, smooth=False)
    for x in (-0.18, 0.18):
        for z in (-0.18, 0.18):
            f.cyl((x, 0.0, z), (x, low + 0.03, z), LEG_R, "frame")
    exits = {"in": (0.0, -1.0), "ahead": (0.0, 1.0), "side": (side, 0.0)}
    for way, d in exits.items():
        rails(f, arm_path(d, True), 1)
    closed = (-side, 0.0)                              # the fourth side has a solid board, nothing passes there
    f.box((closed[0] * (FORK / 2 + 0.02), TOP + 0.02, 0.0), (0.06, 0.12, FORK + 0.04), "frame", chamfer=0.01)
    arrow_mark(f, 0.0, -0.36, 0.0, 1.0, 0.18, 0.2, TOP + 0.002, oak.MARK)
    treads = [tread(n + "_tread_in", arm_path(exits["in"], True), 1, 0.0, 0.25),
              tread(n + "_tread_ahead", arm_path(exits["ahead"], False), 1, 0.75, 1.0),
              tread(n + "_tread_side", arm_path(exits["side"], False), 1, 0.75, 1.0)]
    # the blade: a plank on edge hinged on a post at the hub's corner away from the side exit. At rest it lies along that
    # side (items go ahead); pulled, it swings 45 degrees across the hub and items slide off it to the side exit.
    b = Shape(n + "_blade")
    b.cyl((0.0, -0.06, 0.0), (0.0, 0.82, 0.0), 0.045, "peg", sides=8, chamfer=0.0)
    b.box((0.0, TOP + 0.1, -0.25), (0.045, 0.2, 0.5), "bark", chamfer=0.008)
    b.box((0.0, TOP + 0.21, -0.25), (0.06, 0.03, 0.5), "peg", chamfer=0.0)
    b.beam((0.0, 0.8, 0.0), (0.0, 0.8, 0.3), 0.045, "frame")                     # the crank on top: the rope pulls it
    b.lathe((0.0, 0.76, 0.3), (0.0, 0.84, 0.3), [(0, 0.035), (1, 0.035)], "peg", sides=6, smooth=False)
    pivot = (-side * (FORK / 2), 0.0, FORK / 2)
    pivots = {n + "_blade": pivot, n + "_rope_tie": (pivot[0], 0.8, pivot[2] + 0.3)}
    children = {n + "_rope_tie": n + "_blade"}
    return n, [f] + treads + [b], pivots, children


SWITCH_SIDE_DEG = 45.0     # the side exit: blade ry -45 for the right switch, +45 for the left


# ---------------------------------------------------------------- build all

def build(export=True):
    mat = bpy.data.materials.get("oak")
    if mat is None or bpy.data.materials.get("oak_tread") is None:
        palette, slats = oak.write_pictures(OUT)
        mat = oak.material("oak", palette)
        oak.material("oak_tread", slats)
    made = {}
    made["volley_tower"] = assemble([volley_frame(), volley_swivel()] + volley_rack(), mat, V_PIVOTS, V_CHILDREN)
    made["volley_arrow"] = assemble(volley_flying_arrow(), mat, {}, {})
    made["lever"] = assemble([lever_frame(), lever_arm(), lever_rope()] + lever_flags(), mat, L_PIVOTS, L_CHILDREN, empties=[L + "_rope_out"])
    for side in (1, -1):
        n, shapes, piv, ch = switch_parts(side)
        made[n] = assemble(shapes, mat, piv, ch, empties=[n + "_rope_tie"])
    if export:
        os.makedirs(GAME_OUT, exist_ok=True)
        for name, obs in made.items():
            oak.export(os.path.join(GAME_OUT, name + ".glb"), obs)
    for name, obs in made.items():
        print(name, "tris", tris(obs))
    print("lever rope down: rx %.1f, sy %.3f" % lever_rope_down())
    return made


if __name__ == "__main__" and not globals().get("NO_BUILD"):
    build()
