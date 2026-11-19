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
    for end in (a, b):
        s.lump(end, r * knob, (1.0, 1.0, 1.0), colour, random.Random(int(sum(end) * 100) % 997))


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
    s = Shape(P + "_cart")
    for k in range(9):   # the spine keel along the middle, big round vertebrae
        z = -1.05 + k * 0.26
        vertebra(s, (0.0, 0.5, z), 0.15, seed=k)
    for x in (-0.55, 0.55):   # two thigh bones as side rails, holding the wheels
        long_bone(s, (x, 0.48, -1.0), (x, 0.48, 1.0), 0.08, knob=1.6)
    for j in range(4):   # thick rib arches from the keel out and up: a round barrel, open on top for the arm
        z = -0.8 + j * 0.5
        for sx in (-1.0, 1.0):
            pts = [(0.0, 0.5, z)]
            for t in range(1, 8):
                a = 0.92 * math.pi * t / 7
                pts.append((sx * (0.62 * math.sin(a)), 0.95 - 0.45 * math.cos(a), z + 0.03 * t))
            curve(s, pts, 0.07)
            s.lump(pts[-1], 0.08, (1.0, 1.0, 1.0), PALE, random.Random(j))   # pale rib ends
        s.prism([(-0.3, 0.0), (0.25, 0.0), (0.22, -0.32), (0.0, -0.24), (-0.25, -0.36)], z - 0.015, z + 0.015, "rag")   # torn hide hanging
    for x in (-0.32, 0.32):   # crossed thigh bones holding the axle, bound with sinew where they cross
        long_bone(s, (x, 0.5, PIVOT.z - 0.55), (x, PIVOT.y + 0.12, PIVOT.z + 0.12), 0.08, knob=1.5)
        long_bone(s, (x, 0.5, PIVOT.z + 0.55), (x, PIVOT.y + 0.12, PIVOT.z - 0.12), 0.08, knob=1.5)
        s.lump((x, PIVOT.y - 0.02, PIVOT.z), 0.1, (0.8, 1.0, 1.0), SINEW, random.Random(7))
    s.cyl((-0.42, PIVOT.y, PIVOT.z), (0.42, PIVOT.y, PIVOT.z), 0.05, "iron_dark", sides=8, chamfer=0.0)   # the axle
    for x in (-0.2, 0.2):   # twisted sinew bundles on the axle, the spring
        s.lathe((x - 0.09, PIVOT.y, PIVOT.z), (x + 0.09, PIVOT.y, PIVOT.z), [(0, 0.09), (0.5, 0.13), (1, 0.09)], SINEW, sides=8, smooth=False)
    stop_y, stop_z = 2.0, 0.42
    for x in (-0.45, 0.45):   # front posts: long bones
        long_bone(s, (x, 0.55, 1.0), (x, stop_y + 0.06, stop_z), 0.08, knob=1.5)
    s.cyl((-0.5, stop_y, stop_z), (0.5, stop_y, stop_z), 0.08, PALE, sides=8, chamfer=0.0)   # the stop bar: a jawbone, teeth up
    for k in range(7):
        x = -0.36 + k * 0.12
        s.lathe((x, stop_y + 0.05, stop_z + 0.02), (x, stop_y + 0.17, stop_z + 0.05), [(0, 0.03), (1, 0)], PALE, sides=4, smooth=False)
    s.lathe((-0.16, stop_y, stop_z), (0.16, stop_y, stop_z), [(0, 0.12), (1, 0.12)], "rag", sides=8, smooth=False)   # its pad
    s.lump((0.0, 0.95, 1.22), 0.42, (1.0, 0.95, 1.05), DARK, random.Random(77))   # the big round front skull
    n0 = len(s.colour)
    skull(s, (0.0, 0.92, 1.4), 0.3, eyes=True, jaw=True)   # its face, blue, eyes lit
    s.colour[n0:] = [c if c.startswith("glow") else PALE for c in s.colour[n0:]]
    for sx in (-1.0, 1.0):   # its horns sweeping back
        pts = [(sx * 0.22, 1.1, 1.22), (sx * 0.42, 1.25, 1.12), (sx * 0.55, 1.42, 0.92), (sx * 0.52, 1.6, 0.72)]
        for k, (a, b) in enumerate(zip(pts, pts[1:])):
            s.lathe(a, b, [(0, 0.09 - 0.025 * k), (1, 0.065 - 0.025 * k)], DARK, sides=6, smooth=False)
        s.lathe(pts[-1], (sx * 0.47, 1.72, 0.6), [(0, 0.02), (1, 0)], DARK, sides=5, smooth=False)
    s.lump((0.0, 0.62, -1.18), 0.26, (1.6, 0.8, 0.7), DARK, random.Random(31))   # the pelvis at the tail
    for sx in (-1.0, 1.0):
        s.lump((sx * 0.3, 0.68, -1.18), 0.15, (1.0, 1.2, 0.8), PALE, random.Random(32))
    for x in (-0.4, 0.4):   # two curved bones out to the push bar
        curve(s, [(x * 0.8, 0.6, -1.2), (x, 0.72, -1.35), (x, BAR[0], BAR[1])], 0.04)
    long_bone(s, (-0.52, BAR[0], BAR[1]), (0.52, BAR[0], BAR[1]), 0.05, PALE)   # the push bar: a thigh bone
    return s


def build_wheel(k):
    w = Shape(f"{P}_wheel_{k}")
    side = 1.0 if WHEELS[k][0] > 0 else -1.0
    w.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), WHEEL_R * 0.9, DARK, sides=14, chamfer=0.02)   # a solid round disc of dark bone
    n = 12
    for j in range(n):   # the rim: a ring of pale vertebrae, the tread
        a = 2 * math.pi * j / n
        w.lump((0.0, WHEEL_R * 0.88 * math.sin(a), WHEEL_R * 0.88 * math.cos(a)), 0.075, (1.3, 1.0, 1.0), PALE, random.Random(j))
    for j in range(5):   # rib spokes on the outer face, curved, so the turn shows
        a = 2 * math.pi * j / 5
        mid = (side * 0.1, WHEEL_R * 0.42 * math.sin(a + 0.3), WHEEL_R * 0.42 * math.cos(a + 0.3))
        end = (side * 0.09, WHEEL_R * 0.74 * math.sin(a), WHEEL_R * 0.74 * math.cos(a))
        w.beam((side * 0.1, 0.0, 0.0), mid, 0.035, PALE)
        w.beam(mid, end, 0.035, PALE)
    w.lump((side * 0.11, 0.0, 0.0), 0.12, (0.8, 1.0, 1.0), PALE, random.Random(9))   # the hub: a knuckle of bone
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
v["main"]("skeleton_catapult_v2", "skeleton_catapult")
