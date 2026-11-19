"""Skeleton catapult, version 2 (feel, 18 Nov, Yassine through design: "a designed catapult done full in bones shape, kind of
round for the most parts"). The same machine, joints and crew as version 1 (build_skeleton_catapult.py), so world's wiring
stays as it is, but every piece is bone and round: a spine for a keel with rib arches over it, crossed thigh bones holding the
axle, a jawbone for the stop bar, a big horned skull on the front, a pelvis at the tail and a thigh bone for the push bar,
wheels rimmed with vertebrae and spoked with ribs, a spine for the throwing arm and a skull for its cup. Darker than bone white,
bound with black sinew, so it reads as an enemy at a glance.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_skeleton_catapult_v2.py
Pictures go to docs/playtest/2026-11-18-skeleton-catapult/ as skeleton_catapult_v2*.png. ENEMY_EXPORT=1 writes
Art/Feel/enemies/skeleton_catapult.glb (it replaces version 1 under the same name and parts).
"""
import math
import random

from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
v = {"__file__": HERE + "build_skeleton_catapult.py", "__name__": "catapult_v1"}
exec(compile(open(HERE + "build_skeleton_catapult.py").read(), HERE + "build_skeleton_catapult.py", "exec"), v)
Shape, skull, P, PIVOT, ARM_LONG, WHEEL_R, WHEELS, BAR = (v[k] for k in ("Shape", "skull", "P", "PIVOT", "ARM_LONG", "WHEEL_R", "WHEELS", "BAR"))
# 18 Nov (Yassine, "very good", then colours only): what was brown is bone white, what was pale is the bosses' blue.
# The blue is the creature palette's own glow blue, exactly; it rides in the "lapis" cell (nothing here uses lapis) so the
# parts stay plain blue and do not light up the way faces named "glow" do. On export it lands on content's blue cell.
DARK, PALE, SINEW = "bone", "lapis", "coal"
BO = v["kit"]["bo"]
BO.COLOURS["lapis"] = BO.COLOURS["glow"]
_img = next(i for i in __import__("bpy").data.images if i.name.startswith("creature_palette"))
_px = list(_img.pixels)
_k = list(BO.COLOURS).index("lapis")
for _y in range(BO.CELL):
    for _x in range(BO.CELL):
        _i = (((_k // BO.GRID) * BO.CELL + _y) * _img.size[0] + (_k % BO.GRID) * BO.CELL + _x) * 4
        _px[_i:_i + 3] = BO.COLOURS["glow"]
_img.pixels = _px


def long_bone(s, a, b, r, colour=DARK, knob=1.7):
    """A thigh bone: a shaft with a round knob at each end."""
    s.cyl(a, b, r, colour, sides=7, chamfer=0.0)
    for end, other in ((a, b), (b, a)):
        s.lump(end, r * knob, (1.0, 1.0, 1.0), colour, random.Random(int(sum(end) * 100) % 997))
        sinew_ring(s, end, other, r * 1.08)   # a dark crease just inside each knob


def vertebra(s, at, r, up=(0.0, 1.0, 0.0), colour=DARK, seed=0):
    """A round vertebra with a short spike on top."""
    s.lump(at, r, (1.0, 0.8, 0.75), colour, random.Random(seed))
    a = Vector(at)
    s.lathe(tuple(a), tuple(a + Vector(up) * r * 1.9), [(0, r * 0.45), (1, 0)], PALE, sides=5, smooth=False)


def curve(s, pts, r, colour=DARK):
    for a, b in zip(pts, pts[1:]):
        s.beam(a, b, r, colour)
    for p in pts[1:-1]:
        s.lump(p, r * 0.75, (1.0, 1.0, 1.0), colour, random.Random(int(abs(p[0] * 31 + p[2] * 17)) % 97))


def build_cart():
    # 18 Nov, his third pass: rounder, more air between the bones (three rib pairs, no hides), the big front skull gone (the
    # rib cage closes the front instead), dark sinew rings where bones meet so the white shapes separate.
    s = Shape(P + "_cart")
    for k in range(7):   # the spine keel along the middle, round vertebrae with gaps between them
        z = -1.0 + k * 0.33
        vertebra(s, (0.0, 0.5, z), 0.14, seed=k)
    for x in (-0.55, 0.55):   # two thigh bones as side rails, holding the wheels
        long_bone(s, (x, 0.48, -1.0), (x, 0.48, 1.0), 0.065, knob=1.6)
    for j, z in enumerate((-0.75, -0.05, 0.65)):   # three rib pairs: near circles from the keel out and up, open on top
        for sx in (-1.0, 1.0):
            pts = [(0.0, 0.5, z)]
            for t in range(1, 10):
                a = 0.9 * math.pi * t / 9
                pts.append((sx * 0.6 * math.sin(a), 1.0 - 0.5 * math.cos(a), z + 0.02 * t))
            curve(s, pts, 0.06)
            sinew_ring(s, pts[0], pts[1], 0.075)
            s.lump(pts[-1], 0.075, (1.0, 1.0, 1.0), PALE, random.Random(j))   # blue rib ends
    front = []   # the front closes with one full rib hoop from rail to rail
    for t in range(13):
        a = math.pi * t / 12
        front.append((-0.55 * math.cos(a), 0.5 + 0.8 * math.sin(a), 1.0 + 0.06 * math.sin(a)))
    curve(s, front, 0.06)
    for end in (front[0], front[-1]):
        s.lump(end, 0.08, (1.0, 1.0, 1.0), PALE, random.Random(5))
    for x in (-0.32, 0.32):   # crossed thigh bones holding the axle, bound with sinew where they cross
        long_bone(s, (x, 0.5, PIVOT.z - 0.55), (x, PIVOT.y + 0.12, PIVOT.z + 0.12), 0.07, knob=1.5)
        long_bone(s, (x, 0.5, PIVOT.z + 0.55), (x, PIVOT.y + 0.12, PIVOT.z - 0.12), 0.07, knob=1.5)
        s.lump((x, PIVOT.y - 0.02, PIVOT.z), 0.1, (0.8, 1.0, 1.0), SINEW, random.Random(7))
    s.cyl((-0.42, PIVOT.y, PIVOT.z), (0.42, PIVOT.y, PIVOT.z), 0.05, "iron_dark", sides=8, chamfer=0.0)   # the axle
    for x in (-0.2, 0.2):   # twisted sinew bundles on the axle, the spring
        s.lathe((x - 0.09, PIVOT.y, PIVOT.z), (x + 0.09, PIVOT.y, PIVOT.z), [(0, 0.09), (0.5, 0.13), (1, 0.09)], SINEW, sides=8, smooth=False)
    stop_y, stop_z = 2.0, 0.42
    for x in (-0.45, 0.45):   # front posts: long bones ending in blue knobs (nothing heavy at the nose)
        long_bone(s, (x, 0.55, 1.0), (x, stop_y + 0.06, stop_z), 0.07, knob=1.5)
        s.lump((x, stop_y + 0.08, stop_z), 0.1, (1.0, 1.0, 1.0), PALE, random.Random(11))
    s.cyl((-0.5, stop_y, stop_z), (0.5, stop_y, stop_z), 0.08, PALE, sides=8, chamfer=0.0)   # the stop bar: a jawbone, teeth up
    for k in range(5):
        x = -0.3 + k * 0.15
        s.lathe((x, stop_y + 0.05, stop_z + 0.02), (x, stop_y + 0.17, stop_z + 0.05), [(0, 0.03), (1, 0)], PALE, sides=4, smooth=False)
    s.lathe((-0.16, stop_y, stop_z), (0.16, stop_y, stop_z), [(0, 0.12), (1, 0.12)], "rag", sides=8, smooth=False)   # its pad
    pelvis = []   # the tail: an open pelvis ring, then two curved bones out to the push bar
    for t in range(9):
        a = math.pi * t / 8
        pelvis.append((-0.4 * math.cos(a), 0.5 + 0.32 * math.sin(a), -1.15))
    curve(s, pelvis, 0.06)
    for x in (-0.4, 0.4):
        curve(s, [(x, 0.5, -1.15), (x, 0.66, -1.35), (x, BAR[0], BAR[1])], 0.04)
        s.lump((x, 0.5, -1.15), 0.08, (1.0, 1.0, 1.0), PALE, random.Random(32))
    long_bone(s, (-0.52, BAR[0], BAR[1]), (0.52, BAR[0], BAR[1]), 0.05, PALE)   # the push bar: a thigh bone
    return s


def sinew_ring(s, a, b, r):
    """A dark band of sinew round a bone just past where it leaves its joint: the crease that separates white shapes."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s.lathe(tuple(a + d * 0.06), tuple(a + d * 0.11), [(0, r), (1, r)], SINEW, sides=8, smooth=False)


def build_wheel(k):
    # Open, round: a white bone hoop for the tyre, six blue vertebrae on it, five white spokes, a blue hub. You see through it.
    w = Shape(f"{P}_wheel_{k}")
    side = 1.0 if WHEELS[k][0] > 0 else -1.0
    n = 16
    ring = [(0.0, WHEEL_R * 0.86 * math.sin(2 * math.pi * j / n), WHEEL_R * 0.86 * math.cos(2 * math.pi * j / n)) for j in range(n + 1)]
    for a, b in zip(ring, ring[1:]):
        w.beam(a, b, 0.07, DARK)
    for j in range(6):
        a = 2 * math.pi * j / 6
        w.lump((0.0, WHEEL_R * 0.86 * math.sin(a), WHEEL_R * 0.86 * math.cos(a)), 0.085, (1.3, 1.0, 1.0), PALE, random.Random(j))
    for j in range(5):   # spokes, a little curved, so the turn shows
        a = 2 * math.pi * j / 5 + 0.3
        mid = (side * 0.03, WHEEL_R * 0.42 * math.sin(a + 0.3), WHEEL_R * 0.42 * math.cos(a + 0.3))
        end = (0.0, WHEEL_R * 0.8 * math.sin(a), WHEEL_R * 0.8 * math.cos(a))
        w.beam((side * 0.04, 0.0, 0.0), mid, 0.035, DARK)
        w.beam(mid, end, 0.035, DARK)
    w.lump((side * 0.05, 0.0, 0.0), 0.11, (0.8, 1.0, 1.0), PALE, random.Random(9))   # the hub
    w.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), 0.05, "iron_dark", sides=6, chamfer=0.0)
    return w


def build_arm():
    a = Shape(P + "_arm")   # a spine: from the axle back to the skull cup at -z, a stub past the axle at +z
    a.cyl((0.0, 0.0, 0.25), (0.0, 0.0, -ARM_LONG + 0.15), 0.06, DARK, sides=7, chamfer=0.0)
    for k in range(10):
        z = 0.18 - k * 0.135
        r = 0.095 - 0.003 * k
        a.lump((0.0, 0.0, z), r * 1.25, (1.0, 0.85, 0.7), DARK if k % 2 else PALE, random.Random(40 + k))
        a.lathe((0.0, 0.0, z), (0.0, -r * 1.8, z + 0.04), [(0, r * 0.4), (1, 0)], PALE, sides=5, smooth=False)   # spikes under
    a.lathe((0.0, -0.08, -ARM_LONG), (0.0, 0.2, -ARM_LONG), [(0, 0.14), (0.4, 0.27), (1, 0.29)], DARK, sides=10)   # the skull cup
    a.lathe((0.0, 0.2, -ARM_LONG), (0.0, 0.24, -ARM_LONG), [(0, 0.29), (1, 0.27)], PALE, sides=10, smooth=False)
    for sx in (-1.0, 1.0):   # its eye holes on the back, lit, so the cup reads as a head
        a.lump((sx * 0.1, 0.05, -ARM_LONG - 0.26), 0.055, (1.0, 1.0, 0.5), "glow", random.Random(3))
    for k in range(7):   # teeth round the rim
        t = 2 * math.pi * k / 7
        at = (0.27 * math.cos(t), 0.23, -ARM_LONG + 0.27 * math.sin(t))
        a.lathe(at, (at[0], 0.33, at[2]), [(0, 0.03), (1, 0)], PALE, sides=4, smooth=False)
    rock = Shape(P + "_rock")
    rock.lump((0.0, 0.0, 0.0), 0.21, (1.0, 0.9, 1.05), "rock_dark", random.Random(3))
    rock.lump((0.08, 0.06, 0.05), 0.1, (1.0, 1.0, 1.0), "rock", random.Random(4))
    return a, rock


v["build_cart"], v["build_wheel"], v["build_arm"] = build_cart, build_wheel, build_arm
if __import__("os").environ.get("ENEMY_EXPORT"):
    v["main"]("skeleton_catapult_v2", "skeleton_catapult")
# The pictures show the game's outline (WorldToon's outline pass: creatures at 2 pixels, colour (0.05, 0.04, 0.07)) as
# silhouette lines, then the same on dark ground.
import bpy
sc = v["g"]["sc"]
sc.render.use_freestyle = True
sc.render.line_thickness_mode = "ABSOLUTE"
sc.render.line_thickness = 1.4
ls = bpy.context.view_layer.freestyle_settings.linesets[0]
ls.select_crease, ls.select_border, ls.select_silhouette = False, False, False
ls.select_contour = True   # one line round each part, as the game outlines each part
if ls.linestyle is None:   # a scene made from empty settings has no line style yet
    ls.linestyle = bpy.data.linestyles.new("outline")
ls.linestyle.color = (0.05, 0.04, 0.07)
v["main"]("skeleton_catapult_v2", "skeleton_catapult")
for o in list(bpy.data.objects):   # out of the way, so the second build keeps its own names
    if o.name.startswith(P):
        o.name = "done_" + o.name
        o.hide_render = True
grass = bpy.data.materials["grass"]
next(n for n in grass.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.05, 0.05, 0.06, 1.0)
v["main"]("skeleton_catapult_v2_dark", "skeleton_catapult")
