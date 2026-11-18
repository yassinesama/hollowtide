"""The belts at high detail (feel, 18 Nov, Yassine through design: "I want them to look good"), in the ballista's wood set:
a proper timber frame on short legs, capped side rails, roller hubs, iron plates where tiles meet, a slatted band whose
chevrons move with it. Same files, part names and sizes as content's oak belts (Art/Models/oak/build_oak.py), so world's
BeltRenderer and junction wiring take them as they are:

  belt_straight, belt_turn_from_right, belt_turn_from_left, belt_bridge, belt_water_straight, belt_water_turn_from_right,
  belt_water_turn_from_left: two meshes each, <file>_frame (palette) and <file>_tread (the band)
  belt_end: one mesh, belt_end (the end roller)
  belt_junction, belt_overflow: content's part names (hub, arm_<side>, arm_<side>_in / _out, arrow_<side>_<way>, paddle,
  the overflow's plate)
  belt_band.png: the band's picture. One repeat a tile along V (items flow toward +V), 4 slats and one chevron pointing
  the way of travel. U runs across the band.

Rules kept from content's set: the tile is 1 m, the band's top at TOP 0.24, 0.9 wide, a straight frame exactly 1 m long
along z (world measures it to fit), origin the tile's middle, belt along +z.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/build_belts.py
Env: BELTS_EXPORT = a folder for the glbs and belt_band.png (none: pictures only); BELTS_JOB = shots (default) or none.
"""
import math
import os
import random
import subprocess
import sys
import tempfile

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"
PICS = REPO + "/docs/playtest/2026-11-18-belts/"

if "oak" not in globals():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    NO_BUILD = True
    for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py"):
        exec(open(W + f).read(), globals())
TOP, HALF, WIDTH, FORK = oak.TOP, oak.HALF, oak.WIDTH, oak.FORK
SLATS = 4                       # slats on the band a tile

# ---------------------------------------------------------------- the band's picture

BAND_W, BAND_H = 32, 128


def band_pixels():
    """4 slats a tile, each with a dark seam and two grain lines, and a chevron pointing +V across the band."""
    C = oak.COLOURS
    slat, seam, grain, mark = C["slat"], C["peg"], C["cut"], C["clay_dark"]
    px = []
    for y in range(BAND_H):
        v = (y + 0.5) / BAND_H
        k = y % (BAND_H // SLATS)
        for x in range(BAND_W):
            u = (x + 0.5) / BAND_W
            c = seam if k < 3 else (grain if k in (11, 21) and 0.08 < u < 0.92 else slat)
            # the chevron: two strokes meeting at the middle, apex toward +V, between v 0.45 and 0.8
            d = abs(u - 0.5)
            apex = 0.78 - d * 0.55
            if 0.12 < u < 0.88 and apex - 0.1 < v < apex:
                c = mark
            px += [c[0], c[1], c[2], 1.0]
    return px


def band_image(folder):
    img = bpy.data.images.new("belt_band", BAND_W, BAND_H, alpha=False)
    img.pixels = band_pixels()
    img.filepath_raw = os.path.join(folder, "belt_band.png")
    img.file_format = "PNG"
    img.save()
    return img


# ---------------------------------------------------------------- shared pieces along a path

def sub(path, u0, u1):
    """The part of a path from u0 to u1, as a path of its own."""
    return lambda u: path(u0 + (u1 - u0) * u)


def at(path, u, x, y):
    """The point x right of the line, y up, at u along the path; and the way along there."""
    p, along = path(u)
    side = (along[2], 0.0, -along[0])
    return (p[0] + side[0] * x, p[1] + y, p[2] + side[2] * x), along, side


RAIL_IN, RAIL_OUT = 0.355, 0.45      # a side rail runs from 0.355 to 0.45 off the middle
RAIL_LOW, RAIL_TOP = 0.11, TOP + 0.045


def frame_along(s, path, seg, ends=(True, True), hubs=(0.25, 0.75)):
    """The timber frame along a path: two capped side rails, the bed under the band, roller hubs on the outsides, iron
    plates with bolts at the ends where the next tile's plate meets this one."""
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * RAIL_IN, sign * RAIL_OUT))
        s.sweep(path, seg, a, b, RAIL_LOW, RAIL_TOP - 0.02, "frame", chamfer=0.0)
        c0, c1 = sorted((sign * (RAIL_IN - 0.012), sign * (RAIL_OUT + 0.012)))
        s.sweep(path, seg, c0, c1, RAIL_TOP - 0.02, RAIL_TOP, "peg", chamfer=0.008)     # the cap along the top
    s.sweep(path, seg, -RAIL_IN, RAIL_IN, RAIL_LOW + 0.04, TOP - 0.012, "seam", chamfer=0.0)   # the bed the band runs on
    for u in hubs:                                   # the rollers' axle ends, on the rails' outsides
        for sign in (-1.0, 1.0):
            p0, along, side = at(path, u, sign * RAIL_OUT, TOP - 0.075)
            p1 = (p0[0] + side[0] * sign * 0.03, p0[1], p0[2] + side[2] * sign * 0.03)
            s.cyl(p0, p1, 0.052, "iron_dark", sides=8, chamfer=0.0)
            p2 = (p1[0] + side[0] * sign * 0.018, p1[1], p1[2] + side[2] * sign * 0.018)
            s.cyl(p1, p2, 0.02, "iron", sides=6, chamfer=0.0)
    for u0, u1, keep in ((0.0, 0.07, ends[0]), (0.93, 1.0, ends[1])):   # the joint plates, half a plate each side of a join
        if not keep:
            continue
        for sign in (-1.0, 1.0):
            a, b = sorted((sign * RAIL_OUT, sign * (RAIL_OUT + 0.014)))
            s.sweep(sub(path, u0, u1), 1, a, b, RAIL_LOW + 0.01, RAIL_TOP - 0.03, "iron_dark", chamfer=0.0)
            for y in (RAIL_LOW + 0.04, RAIL_TOP - 0.06):
                p0, _, side = at(path, (u0 + u1) / 2, sign * (RAIL_OUT + 0.014), y)
                p1 = (p0[0] + side[0] * sign * 0.012, p0[1], p0[2] + side[2] * sign * 0.012)
                s.cyl(p0, p1, 0.014, "iron", sides=6, chamfer=0.0)


def legs(s, path, u, reach=0.4):
    """A pair of short square legs under the rails on stone pads, a cross beam between them, a knee brace each side."""
    feet = []
    for sign in (-1.0, 1.0):
        top, along, side = at(path, u, sign * reach, RAIL_LOW)
        foot = (top[0], 0.0, top[2])
        s.box((foot[0], 0.02, foot[2]), (0.15, 0.04, 0.15), "stone", chamfer=0.01, turn=math.atan2(along[0], along[2]))
        s.box((foot[0], RAIL_LOW / 2 + 0.02, foot[2]), (0.08, RAIL_LOW - 0.02, 0.08), "frame", chamfer=0.008, turn=math.atan2(along[0], along[2]))
        feet.append((foot[0], RAIL_LOW - 0.03, foot[2]))
    s.beam(feet[0], feet[1], 0.06, "peg")


def tread_on(name, path, seg, v0=0.0, v1=1.0):
    return oak.tread(name, path, seg, v0, v1)


# ---------------------------------------------------------------- the belt files

def build_straight(name):
    frame = Shape(name + "_frame")
    frame_along(frame, oak.straight(), 1)
    legs(frame, oak.straight(), 0.5)
    return [frame, tread_on(name + "_tread", oak.straight(), 1)]


def build_turn(name, kind):
    path = oak.curve(kind)
    frame = Shape(name + "_frame")
    frame_along(frame, path, oak.SEG_TURN, hubs=(0.3, 0.7))
    legs(frame, path, 0.5, reach=0.36)
    return [frame, tread_on(name + "_tread", path, oak.SEG_TURN)]


def build_water(name, kind=None):
    path = oak.straight() if kind is None else oak.curve(kind)
    seg = 1 if kind is None else oak.SEG_TURN
    frame = Shape(name + "_frame")
    frame_along(frame, path, seg)
    p, along = path(0.5)
    oak.water_piles(frame, p, along, 0.4 if kind is None else 0.32)
    return [frame, tread_on(name + "_tread", path, seg)]


def build_bridge(name):
    frame = Shape(name + "_frame")
    frame_along(frame, oak.over, oak.SEG_BRIDGE, hubs=(0.2, 0.5, 0.8))
    for z in (-oak.POST, oak.POST):                  # posts in the tile's corners, clear of a belt crossing under
        lift = oak.rise(z)
        for sign in (-1.0, 1.0):
            x = sign * 0.42
            frame.box((x, (lift + RAIL_LOW) / 2, z), (0.07, lift + RAIL_LOW, 0.05), "frame", chamfer=0.006)
            frame.box((x, 0.02, z), (0.12, 0.04, 0.09), "stone", chamfer=0.01)
    # a hand rail along each side over the high middle, on short posts from the rail caps
    hand = lambda u: (lambda q: ((q[0][0], q[0][1] + 0.16, q[0][2]), q[1]))(oak.over(0.2 + 0.6 * u))
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * 0.41, sign * 0.45))
        frame.sweep(hand, 8, a, b, RAIL_TOP, RAIL_TOP + 0.03, "table", chamfer=0.0)
        for u in (0.2, 0.5, 0.8):
            p, _, _ = at(oak.over, u, sign * 0.43, RAIL_TOP)
            frame.box((p[0], p[1] + 0.08, p[2]), (0.035, 0.16, 0.035), "frame", chamfer=0.0)
    return [frame, tread_on(name + "_tread", oak.over, oak.SEG_BRIDGE)]


def build_end(name):
    """The end roller at the +z edge of a tile: a drum across the band with iron bands, hubs on both sides, the rails
    rounded off round it."""
    s = Shape(name)
    r, z = 0.12, HALF - 0.13
    y = TOP + 0.02 - r
    s.cyl((-RAIL_IN + 0.01, y, z), (RAIL_IN - 0.01, y, z), r, "peg", sides=12, chamfer=0.02)
    for x in (-0.24, 0.0, 0.24):
        s.cyl((x - 0.02, y, z), (x + 0.02, y, z), r + 0.008, "iron_dark", sides=12, chamfer=0.0)
    for sign in (-1.0, 1.0):
        s.box((sign * (RAIL_IN + RAIL_OUT) / 2, (RAIL_LOW + RAIL_TOP) / 2, z + 0.03), (RAIL_OUT - RAIL_IN, RAIL_TOP - RAIL_LOW, 0.2), "frame", chamfer=0.01)
        s.cyl((sign * RAIL_OUT, y, z), (sign * (RAIL_OUT + 0.035), y, z), 0.06, "iron_dark", sides=8, chamfer=0.0)
        s.cyl((sign * (RAIL_OUT + 0.035), y, z), (sign * (RAIL_OUT + 0.055), y, z), 0.025, "iron", sides=6, chamfer=0.0)
    return [s]


JUNCTION_SIDES = {"n": (0.0, 1.0), "e": (1.0, 0.0), "s": (0.0, -1.0), "w": (-1.0, 0.0)}


def build_junction(name):
    """Content's junction with the same parts: a timber hub with a turntable, an arm frame to each side's edge, and for each
    side a tread and an arrow for in and for out (world shows the set that matches)."""
    hub = Shape(name + "_hub")
    h = FORK / 2
    hub.box((0.0, (RAIL_LOW + TOP - 0.012) / 2, 0.0), (FORK + 0.04, TOP - 0.012 - RAIL_LOW, FORK + 0.04), "frame", chamfer=0.01)
    hub.lathe((0.0, TOP - 0.03, 0.0), (0.0, TOP + 0.004, 0.0), [(0, h - 0.02), (1, h - 0.02)], "iron_dark", sides=16, smooth=False)   # the turntable's rim
    hub.lathe((0.0, TOP + 0.004, 0.0), (0.0, TOP + 0.008, 0.0), [(0, h - 0.05), (1, h - 0.05)], "slat", sides=16, smooth=False)
    for k in range(4):                               # planks on the turntable and iron corner brackets on the hub
        a = math.pi / 4 + k * math.pi / 2
        hub.beam((0.0, TOP + 0.01, 0.0), ((h - 0.06) * math.sin(a), TOP + 0.01, (h - 0.06) * math.cos(a)), 0.02, "seam")
        cx, cz = (h + 0.02) * (1 if k in (0, 1) else -1), (h + 0.02) * (1 if k in (0, 3) else -1)
        hub.box((cx, TOP - 0.01, cz), (0.08, 0.05, 0.08), "iron_dark", chamfer=0.0)
        hub.box((cx, RAIL_LOW / 2, cz), (0.08, RAIL_LOW, 0.08), "frame", chamfer=0.006)
        hub.box((cx, 0.02, cz), (0.13, 0.04, 0.13), "stone", chamfer=0.01)
    shapes = [hub]
    for side, direction in JUNCTION_SIDES.items():
        arm = Shape(f"{name}_arm_{side}")
        frame_along(arm, oak.arm_path(direction, True), 1, ends=(True, False), hubs=(0.5,))
        shapes.append(arm)
        for way, coming_in in (("in", True), ("out", False)):
            path = oak.arm_path(direction, coming_in)
            v0, v1 = (0.0, 0.25) if coming_in else (0.75, 1.0)
            shapes.append(oak.tread(f"{name}_arm_{side}_{way}", path, 1, v0, v1))
            mark = Shape(f"{name}_arrow_{side}_{way}")
            p, along = path(0.5)
            oak.arrow_mark(mark, p[0], p[2], along[0], along[2], 0.16, 0.2, TOP + 0.002, "gold")
            shapes.append(mark)
    paddle = Shape(name + "_paddle")                 # in the middle of the turntable, lying along +z; turn it about y
    paddle.cyl((0.0, 0.0, 0.0), (0.0, 0.2, 0.0), 0.045, "peg", sides=8, chamfer=0.01)
    paddle.lathe((0.0, 0.2, 0.0), (0.0, 0.25, 0.0), [(0, 0.06), (1, 0.0)], "iron_dark", sides=8, smooth=False)
    paddle.box((0.0, 0.08, 0.12), (0.035, 0.13, 0.2), "table", chamfer=0.01)
    paddle.box((0.0, 0.08, 0.215), (0.045, 0.14, 0.02), "iron_dark", chamfer=0.0)
    shapes.append(paddle)
    return shapes


def build_overflow(name):
    shapes = build_junction(name)
    plate = Shape(name + "_plate")
    edge, y = FORK / 2, TOP + 0.012
    plate.box((0.0, y + 0.012, -edge + 0.1), (0.42, 0.024, 0.19), "gold_rim", chamfer=0.006)
    oak.arrow_mark(plate, 0.0, -edge + 0.1, 0.0, -1.0, 0.16, 0.34, y + 0.025, "gold")
    shapes.append(plate)
    return shapes


PIVOTS = {"belt_junction_paddle": (0.0, TOP, 0.0), "belt_overflow_paddle": (0.0, TOP, 0.0)}


def build_all():
    return {
        "belt_straight": build_straight("belt_straight"),
        "belt_turn_from_right": build_turn("belt_turn_from_right", "right"),
        "belt_turn_from_left": build_turn("belt_turn_from_left", "left"),
        "belt_bridge": build_bridge("belt_bridge"),
        "belt_water_straight": build_water("belt_water_straight"),
        "belt_water_turn_from_right": build_water("belt_water_turn_from_right", "right"),
        "belt_water_turn_from_left": build_water("belt_water_turn_from_left", "left"),
        "belt_end": build_end("belt_end"),
        "belt_junction": build_junction("belt_junction"),
        "belt_overflow": build_overflow("belt_overflow"),
    }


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
    piv = {k: v for k, v in PIVOTS.items() if k.startswith(name + "_")}
    obs = assemble(shapes, mat, piv, {})
    return obs


def export(folder):
    os.makedirs(folder, exist_ok=True)
    materials(tempfile.mkdtemp(prefix="belts_"))   # the palette pictures stay out of the game folder (content owns them by name)
    band_image(folder)
    mat = bpy.data.materials["oak"]
    for name, shapes in build_all().items():
        obs = make(name, shapes, mat)
        oak.export(os.path.join(folder, name + ".glb"), obs)
        print(name, "tris", tris(obs), "z size", round(max((o.matrix_world @ Vector(c)).y for o in obs for c in o.bound_box) - min((o.matrix_world @ Vector(c)).y for o in obs for c in o.bound_box), 3))
        for o in obs:
            bpy.data.objects.remove(o)


if os.environ.get("BELTS_EXPORT"):
    export(os.environ["BELTS_EXPORT"])
