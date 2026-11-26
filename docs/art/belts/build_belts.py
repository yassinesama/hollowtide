"""The belts, round 2 (feel, 18 Nov, Yassine through design: "a little more realistic like the ones I sent"): a thick plank
deck sitting low on the ground. Wide boards laid across the way of travel ARE the moving band (they scroll); sturdy
bevelled side beams; log sleepers under it with their ends showing. A turn is a quarter wheel: planks fanned round a hub
post at the inside corner, a curved rim beam outside. Same files, part names and sizes as content's oak belts
(Art/Models/oak/build_oak.py), so world's BeltRenderer and junction wiring take them as they are:

  belt_straight, belt_turn_from_right, belt_turn_from_left, belt_bridge, belt_water_straight, belt_water_turn_from_right,
  belt_water_turn_from_left: two meshes each, <file>_frame (palette) and <file>_tread (the band)
  belt_end: one mesh, belt_end (the log roller where a run starts or stops)
  belt_junction, belt_overflow: content's part names (hub, arm_<side>, arm_<side>_in / _out, arrow_<side>_<way>, paddle,
  the overflow's plate)
  belt_band.png: the band's picture: 3 wide boards a tile, one warm wood with a slight natural change, no marks.
  One repeat a tile along V (items flow toward +V); U runs across the band (on a turn: from the hub out, so
  the boards fan).

Rules kept: the tile is 1 m, the band's top at TOP 0.24, 0.8 wide here (the beams take the rest of the 0.9), a straight
frame exactly 1 m long along z, origin the tile's middle, belt along +z.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/build_belts.py
Env: BELTS_EXPORT = a folder for the glbs and belt_band.png.
"""
import math
import os
import random
import tempfile

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"

if "oak" not in globals():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    NO_BUILD = True
    for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py"):
        exec(open(W + f).read(), globals())
TOP, HALF, FORK = oak.TOP, oak.HALF, oak.FORK
BOARDS = 3                      # boards on the band a tile
DECK = 0.4                      # the band's half width
BEAM_IN, BEAM_OUT = 0.4, 0.49   # a side beam, off the middle line
BEAM_LOW, BEAM_TOP = 0.07, TOP + 0.045

# ---------------------------------------------------------------- the band's picture

BAND_W, BAND_H = 64, 192


def band_pixels():
    """3 boards a tile, all the same warm wood with only a slight natural change: each board a touch lighter or darker,
    a soft gradient along it, a few faint grain lines, a dark joint between boards. No marks: the moving joints show the
    way (Yassine, 18 Nov)."""
    base = oak.COLOURS["table"]
    joint = oak.COLOURS["bark"]
    per = BAND_H // BOARDS
    shade = (1.0, 0.95, 1.035)                       # each board's own tone
    rng = random.Random(5)
    grains = [sorted(rng.sample(range(5, per - 4), 3)) for _ in range(BOARDS)]
    px = []
    for y in range(BAND_H):
        b, k = y // per, y % per
        for x in range(BAND_W):
            u = (x + 0.5) / BAND_W
            if k < 3:
                c = joint
            else:
                f = shade[b] * (1.0 + 0.04 * math.sin(math.pi * u * (1.3 + 0.4 * b) + b))   # lighter and darker along the board
                if k in grains[b] and 0.04 < (u + 0.13 * b) % 1.0 < 0.8:
                    f *= 0.93                                                          # a faint grain line
                c = tuple(min(1.0, ch * f) for ch in base)
            px += [c[0], c[1], c[2], 1.0]
    return px


def band_image(folder):
    img = bpy.data.images.get("belt_band") or bpy.data.images.new("belt_band", BAND_W, BAND_H, alpha=False)
    img.pixels = band_pixels()
    img.filepath_raw = os.path.join(folder, "belt_band.png")
    img.file_format = "PNG"
    img.save()
    return img


# ---------------------------------------------------------------- paths

def arc(kind, r=0.5):
    """The turn as a quarter circle round its hub (the inside corner), leaving by +z: the sim's curve is within 3 cm."""
    x = 1.0 if kind == "right" else -1.0
    hub = (x * HALF, 0.0, HALF)

    def path(u):
        a = math.radians(-90.0 - x * 90.0 * u)
        p = (hub[0] + r * math.cos(a), 0.0, hub[2] + r * math.sin(a))
        da = -x                                          # the sign the angle moves
        along = (-math.sin(a) * da, 0.0, math.cos(a) * da)
        return p, along
    return path, hub, x


def at(path, u, x, y):
    p, along = path(u)
    side = (along[2], 0.0, -along[0])
    return (p[0] + side[0] * x, p[1] + y, p[2] + side[2] * x), along, side


def deck_tread(name, path, seg, v0=0.0, v1=1.0, half=DECK):
    """The band: a flat strip at TOP whose U runs across (0 left, 1 right) and V along, like oak.tread but 0.8 wide."""
    s = Shape(name)
    s.vuv = []
    for i in range(seg + 1):
        p, along = path(i / seg)
        side = (along[2], 0.0, -along[0])
        v = v0 + (v1 - v0) * i / seg
        for k, w in ((0.0, -half), (1.0, half)):
            s.v.append((p[0] + side[0] * w, p[1] + TOP, p[2] + side[2] * w))
            s.vuv.append((k, v))
    for i in range(seg):
        a = i * 2
        s.f.append((a, a + 1, a + 3, a + 2))
        s.colour.append("slat")
        s.smooth.append(False)
    return s


# ---------------------------------------------------------------- the frame language

def side_beams(s, path, seg, beam_low=BEAM_LOW, beam_top=BEAM_TOP, sides=(-1.0, 1.0)):
    """Thick bevelled side beams along the path, the bed under the band between them."""
    for sign in sides:
        a, b = sorted((sign * BEAM_IN, sign * BEAM_OUT))
        s.sweep(path, seg, a, b, beam_low, beam_top, "frame", chamfer=0.022)
    s.sweep(path, seg, -BEAM_IN, BEAM_IN, beam_low + 0.03, TOP - 0.008, "peg", chamfer=0.0)


def sleeper(s, path, u, reach=0.5, y0=0.0, y1=BEAM_LOW + 0.005):
    """A log sleeper across under the deck, its cut ends showing past the beams."""
    p0, along, side = at(path, u, -reach, (y0 + y1) / 2)
    p1, _, _ = at(path, u, reach, (y0 + y1) / 2)
    r = (y1 - y0) / 2 + 0.012
    s.cyl(p0, p1, r, "bark", sides=7, chamfer=0.0, cap_colour="cut")


def strap(s, path, u):
    """An iron strap wrapped over each beam."""
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * (BEAM_IN - 0.006), sign * (BEAM_OUT + 0.006)))
        s.sweep(lambda t: path(u - 0.02 + 0.04 * t), 1, a, b, BEAM_LOW + 0.02, BEAM_TOP + 0.006, "iron_dark", chamfer=0.0)
        p, _, side = at(path, u, sign * (BEAM_IN + BEAM_OUT) / 2, BEAM_TOP + 0.008)
        s.lump(p, 0.018, (1.0, 0.5, 1.0), "iron", random.Random(int(u * 100) + int(sign)))


def frame_along(s, path, seg, ends=(True, True), hubs=None):
    """The deck frame along any path (kept under this name for the base's alcove belts and the belt blocks)."""
    side_beams(s, path, seg)
    sleeper(s, path, 0.5)


def legs(s, path, u, reach=0.4):
    """Nothing more: the deck sits on its sleepers (kept for callers of the first round)."""
    return None


# ---------------------------------------------------------------- the belt files

def build_straight(name):
    frame = Shape(name + "_frame")
    path = oak.straight()
    side_beams(frame, path, 1)
    for u in (0.22, 0.78):
        sleeper(frame, path, u)
    strap(frame, path, 0.5)
    return [frame, deck_tread(name + "_tread", path, 1)]


def build_turn(name, kind, water=False):
    path, hub, x = arc(kind)
    seg = oak.SEG_TURN
    frame = Shape(name + "_frame")
    # the rim: a curved beam round the outside; the inside is the hub post
    outer = -x                                           # which offset (right of travel) is outside the turn
    a, b = sorted((outer * BEAM_IN, outer * BEAM_OUT))
    frame.sweep(path, seg, a, b, BEAM_LOW, BEAM_TOP, "frame", chamfer=0.022)
    # the bed under the fanned planks
    bed = []
    for i in range(seg + 1):
        p, along = path(i / seg)
        d = Vector((p[0] - hub[0], 0.0, p[2] - hub[2])).normalized()
        bed.append(d)
    n = len(bed)
    verts = [(hub[0] + d.x * 0.09, TOP - 0.008, hub[2] + d.z * 0.09) for d in bed] + [(hub[0] + d.x * 0.9, TOP - 0.008, hub[2] + d.z * 0.9) for d in bed]
    frame.add(verts, [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)], "peg")
    verts = [(hub[0] + d.x * 0.09, BEAM_LOW + 0.03, hub[2] + d.z * 0.09) for d in bed] + [(hub[0] + d.x * 0.9, BEAM_LOW + 0.03, hub[2] + d.z * 0.9) for d in bed]
    frame.add(verts, [(n + i, n + i + 1, i + 1, i) for i in range(n - 1)], "peg")
    frame.add([(hub[0] + d.x * 0.9, y, hub[2] + d.z * 0.9) for d in bed for y in (BEAM_LOW + 0.03, TOP - 0.008)],
              [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n - 1)], "peg")
    # the hub post at the inside corner, its iron cap, and the spokes: sleepers from the hub out under the planks
    frame.cyl((hub[0], 0.0, hub[2]), (hub[0], BEAM_TOP + 0.02, hub[2]), 0.1, "frame", sides=8, chamfer=0.02, cap_colour="cut")
    frame.lathe((hub[0], BEAM_TOP + 0.02, hub[2]), (hub[0], BEAM_TOP + 0.05, hub[2]), [(0, 0.075), (1, 0.06)], "iron_dark", sides=8, smooth=False)
    for u in (0.2, 0.5, 0.8):
        p, _ = path(u)
        d = Vector((p[0] - hub[0], 0.0, p[2] - hub[2])).normalized()
        frame.cyl((hub[0] + d.x * 0.1, BEAM_LOW / 2 + 0.006, hub[2] + d.z * 0.1), (hub[0] + d.x * 1.0, BEAM_LOW / 2 + 0.006, hub[2] + d.z * 1.0),
                  BEAM_LOW / 2 + 0.012, "bark", sides=7, chamfer=0.0, cap_colour="cut")
    if water:
        p, along = path(0.5)
        oak.water_piles(frame, p, along, 0.3)
    strap_path = path
    for u in (0.5,):                                     # one iron strap on the rim
        aa, bb = sorted((outer * (BEAM_IN - 0.006), outer * (BEAM_OUT + 0.006)))
        frame.sweep(lambda t: strap_path(u - 0.02 + 0.04 * t), 1, aa, bb, BEAM_LOW + 0.02, BEAM_TOP + 0.006, "iron_dark", chamfer=0.0)
    return [frame, deck_tread(name + "_tread", path, seg)]


def build_water(name, kind=None):
    if kind is not None:
        return build_turn(name, kind, water=True)
    path = oak.straight()
    frame = Shape(name + "_frame")
    side_beams(frame, path, 1)
    strap(frame, path, 0.5)
    oak.water_piles(frame, (0.0, 0.0, 0.0), (0.0, 0.0, 1.0), 0.42)
    return [frame, deck_tread(name + "_tread", path, 1)]


def build_bridge(name):
    """An arched footbridge: deep stringers following world's bridge curve (BeltRenderer Deck 0.55, DeckFlat 0.55, kept so
    a belt still crosses under), a thin deck, open below, square posts in the corners, hand rails along the top."""
    frame = Shape(name + "_frame")
    seg = oak.SEG_BRIDGE
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * BEAM_IN, sign * BEAM_OUT))
        frame.sweep(oak.over, seg, a, b, TOP - 0.12, BEAM_TOP, "frame", chamfer=0.022)
    frame.sweep(oak.over, seg, -BEAM_IN, BEAM_IN, TOP - 0.06, TOP - 0.008, "peg", chamfer=0.0)
    for z in (-oak.POST, oak.POST):
        lift = oak.rise(z)
        for sign in (-1.0, 1.0):
            x = sign * 0.445
            frame.box((x, (lift + TOP) / 2, z), (0.09, lift + TOP, 0.07), "frame", chamfer=0.012)
            frame.box((x, 0.03, z), (0.14, 0.06, 0.11), "stone", chamfer=0.015)
    hand = lambda u: (lambda q: ((q[0][0], q[0][1] + 0.3, q[0][2]), q[1]))(oak.over(0.12 + 0.76 * u))
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * 0.43, sign * 0.48))
        frame.sweep(hand, 10, a, b, TOP, TOP + 0.05, "table", chamfer=0.012)
        for u in (0.12, 0.31, 0.5, 0.69, 0.88):
            p, _, _ = at(oak.over, u, sign * 0.455, BEAM_TOP)
            frame.box((p[0], p[1] + 0.13, p[2]), (0.045, 0.27, 0.045), "frame", chamfer=0.008)
    return [frame, deck_tread(name + "_tread", oak.over, seg)]


def build_end(name):
    """A log roller across the end of a run, its cut ends in iron caps, sitting on the beams' ends."""
    s = Shape(name)
    r, z = 0.1, HALF - 0.11
    y = TOP + 0.03 - r
    s.cyl((-BEAM_OUT, y, z), (BEAM_OUT, y, z), r, "bark", sides=10, chamfer=0.02, cap_colour="cut")
    for sign in (-1.0, 1.0):
        s.cyl((sign * BEAM_OUT, y, z), (sign * (BEAM_OUT + 0.025), y, z), 0.06, "iron_dark", sides=8, chamfer=0.0)
        s.box((sign * (BEAM_IN + BEAM_OUT) / 2, (BEAM_LOW + BEAM_TOP) / 2, HALF - 0.05), (BEAM_OUT - BEAM_IN + 0.02, BEAM_TOP - BEAM_LOW, 0.1), "frame", chamfer=0.02)
    return [s]


JUNCTION_SIDES = {"n": (0.0, 1.0), "e": (1.0, 0.0), "s": (0.0, -1.0), "w": (-1.0, 0.0)}


def build_junction(name):
    """A square plank platform at the middle, an arm of deck to each side's edge; for each side a tread and a painted arrow
    for in and for out (world shows the set that matches), and the paddle on its post."""
    hub = Shape(name + "_hub")
    h = FORK / 2 + 0.06
    hub.box((0.0, (BEAM_LOW + TOP - 0.01) / 2, 0.0), (2 * h, TOP - 0.01 - BEAM_LOW, 2 * h), "peg", chamfer=0.01)
    for k in range(5):                                   # its own boards, across
        z = -h + (k + 0.5) * 2 * h / 5
        hub.box((0.0, TOP - 0.005, z), (2 * h - 0.04, 0.03, 2 * h / 5 - 0.02), "table" if k % 2 else "cut", chamfer=0.006)
    for cx in (-1.0, 1.0):                               # corner posts with iron caps, cut ends up
        for cz in (-1.0, 1.0):
            hub.box((cx * h, (BEAM_TOP + 0.03) / 2, cz * h), (0.1, BEAM_TOP + 0.03, 0.1), "frame", chamfer=0.018)
            hub.box((cx * h, BEAM_TOP + 0.04, cz * h), (0.11, 0.025, 0.11), "iron_dark", chamfer=0.004)
    shapes = [hub]
    for side, direction in JUNCTION_SIDES.items():
        arm = Shape(f"{name}_arm_{side}")
        side_beams(arm, oak.arm_path(direction, True), 1)
        shapes.append(arm)
        for way, coming_in in (("in", True), ("out", False)):
            path = oak.arm_path(direction, coming_in)
            v0, v1 = (0.0, 0.25) if coming_in else (0.75, 1.0)
            shapes.append(deck_tread(f"{name}_arm_{side}_{way}", path, 1, v0, v1))
            mark = Shape(f"{name}_arrow_{side}_{way}")
            dx, dz = direction
            sgn = -1.0 if coming_in else 1.0
            oak.arrow_mark(mark, dx * (h - 0.08), dz * (h - 0.08), dx * sgn, dz * sgn, 0.12, 0.15, TOP + 0.012, "rust")   # a calm painted mark
            shapes.append(mark)
    paddle = Shape(name + "_paddle")                     # on a post in the middle of the platform, lying along +z; turn it about y
    paddle.cyl((0.0, 0.0, 0.0), (0.0, 0.22, 0.0), 0.045, "frame", sides=8, chamfer=0.012)
    paddle.lathe((0.0, 0.22, 0.0), (0.0, 0.26, 0.0), [(0, 0.055), (1, 0.03)], "iron_dark", sides=8, smooth=False)
    paddle.box((0.0, 0.09, 0.12), (0.04, 0.14, 0.2), "table", chamfer=0.014)
    paddle.box((0.0, 0.09, 0.215), (0.05, 0.15, 0.02), "iron_dark", chamfer=0.0)
    shapes.append(paddle)
    return shapes


def build_overflow(name):
    shapes = build_junction(name)
    plate = Shape(name + "_plate")
    edge, y = FORK / 2, TOP + 0.02
    plate.box((0.0, y + 0.012, -edge + 0.1), (0.42, 0.024, 0.19), "gold_rim", chamfer=0.006)
    oak.arrow_mark(plate, 0.0, -edge + 0.1, 0.0, -1.0, 0.16, 0.34, y + 0.025, "gold")
    shapes.append(plate)
    return shapes


BELT_PADDLE = (0.0, TOP, 0.0)   # a junction's or an overflow's paddle turns about its post (any file's <file>_paddle)
PIECES = (("belt_straight", lambda n: build_straight(n)), ("belt_turn_from_right", lambda n: build_turn(n, "right")),
          ("belt_turn_from_left", lambda n: build_turn(n, "left")), ("belt_bridge", lambda n: build_bridge(n)),
          ("belt_water_straight", lambda n: build_water(n)), ("belt_water_turn_from_right", lambda n: build_water(n, "right")),
          ("belt_water_turn_from_left", lambda n: build_water(n, "left")), ("belt_end", lambda n: build_end(n)),
          ("belt_junction", lambda n: build_junction(n)), ("belt_overflow", lambda n: build_overflow(n)))


def build_all(suffix=""):
    """Every belt file, by file name. suffix names a step's copy (belt_steps.py: "_plank" gives belt_straight_plank.glb whose
    parts are belt_straight_plank_frame and belt_straight_plank_tread, so world asks <file>_frame as for the wood belt)."""
    return {base + suffix: build(base + suffix) for base, build in PIECES}


def materials(folder):
    palette, slats = oak.write_pictures(folder)
    if "oak" not in bpy.data.materials:
        oak.material("oak", palette)
    band = band_image(folder)
    m = bpy.data.materials.get("oak_tread") or oak.material("oak_tread", band)
    tex = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
    tex.image = band
    return m


def make(name, shapes, mat):
    piv = {s.name: BELT_PADDLE for s in shapes if s.name == name + "_paddle"}
    return assemble(shapes, mat, piv, {})


def export(folder):
    os.makedirs(folder, exist_ok=True)
    materials(tempfile.mkdtemp(prefix="belts_"))   # the palette pictures stay out of the game folder (content owns them by name)
    band_image(folder)
    mat = bpy.data.materials["oak"]
    for name, shapes in build_all().items():
        obs = make(name, shapes, mat)
        oak.export(os.path.join(folder, name + ".glb"), obs)
        ys = [(o.matrix_world @ Vector(c)).y for o in obs for c in o.bound_box]
        print(name, "tris", tris(obs), "z size", round(max(ys) - min(ys), 3))
        for o in obs:
            bpy.data.objects.remove(o)


if os.environ.get("BELTS_EXPORT"):
    export(os.environ["BELTS_EXPORT"])
