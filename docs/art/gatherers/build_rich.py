"""The lumber camp and the mine at the ballista's level of detail (card FTT-401, his words 27 Nov: "When art built the
ballista, it did an incredible work, a lot of details, animations. Why does it get so stupid to make a sawmill with a
stupid axe going up and down?"), after his reference pictures (docs/art/reference/his-lumber-reference,
his-stone-reference, his-mine-junction-reference). Built with the oak kit (build_oak.py shapes and palette).

The building stands BESIDE its resource (on a tile touching one of its four sides); the work happens at the building.
Footprint 2 by 2, origin its middle at the ground, the belt leaves at the front (-z) edge, x 0, at belt height TOP. Game
axes: x right, y up, z forward (north). His change of 28 Nov (his file hollowtide-play/new-buildings.blend): the tool
swings FORWARD, toward the camera, and strikes in front of the building; a cut tree stump instead of a log; the crane
and its hook are gone for good.

Lumber camp, the story: the big axe on its stand at the right swings forward and down onto a stump standing in front;
the split piece hops up the ramp to the belt; a log rolls up onto the pile on the crate. Parts:
  lumber_camp_frame  the braced plank crate, the log pile, the axe's stand, the ramps, a stack of split wood (still)
  lumber_camp_axe    the big axe, pivot AXE_AXLE, swings about its own x: 0 is the blow, the haft level pointing
                     forward (-z) and the blade (square to the haft) down on the stump; AXE_UP raises it up and back
  lumber_camp_chop   the stump being chopped (bark, roots, the rings on its cut top), pivot CHOP_AT (its middle)
  lumber_camp_slide  a split piece, pivot SLIDE_FROM: move it along SLIDE_FROM -> SLIDE_TO onto the belt
  lumber_camp_roll   the top log of the pile, pivot ROLL_AT (its middle), at rest on the pile: roll it in from ROLL_FROM
Mine, the story: the big pick, on a stand as the axe, swings forward and breaks the rock lying in front; the ore goes
into the bin; the bin tips its load onto the belt. What it mines shows: the chunk, the ore, the bin's load and the heaps
on the crates come once per item a rock node gives (ORES: stone, iron_ore, coal, copper, silver), and world shows the
ones of the nearest node and hides the others. Parts:
  mine_frame          the crates, the pick's stand, the bin's cradle (still)
  mine_hammer         the big pick (name kept), pivot PICK_AXLE, about its own x: 0 is the blow, the point (square to
                      the haft) on the chunk; PICK_UP raises it up and back
  mine_chunk_<item>   the rock on the ground in front, pivot CHUNK_AT
  mine_ore_<item>     a few lumps, pivot ORE_FROM: move them along ORE_FROM -> ORE_TO into the bin
  mine_heap_<item>    the stones heaped on the two crates, pivot the origin (still)
  mine_bin            the bin, pivot BIN_HINGE (its front bottom edge), tips about local x: BIN_TIP pours it onto the belt
  mine_load_<item>    child of the bin, its load of stones
All the numbers are printed when the script runs.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/gatherers/build_rich.py
Env: RICH_PICS = pictures folder (default docs/art/gatherers/pics-rich3); RICH_EXPORT = a folder to write the .glb files.
"""
import math
import os
import random

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
os.environ["GATHERERS_SHOTS"] = "none"
os.environ.pop("GATHERERS_EXPORT", None)
exec(open(REPO + "/docs/art/gatherers/build_gatherers.py").read(), globals())   # the stage, the oak shapes, trees, rocks

DECK = 1.0                      # the crate's top deck (his reference: the crate is the main shape)
CRATE = (-0.85, 0.45, -0.15, 0.85)   # x0, x1, z0, z1 of the crate (the right strip is the axe's)
LOG_R = 0.14
PILE_X = (CRATE[0] + CRATE[1]) / 2   # the pile sits in the middle of the crate
FRONT_Z = -0.62                 # the line in front where the stump and the rock stand, struck by the tools
TOOL_X = 0.74                   # the axe swings in this plane, square to x (his 28 Nov change: toward the camera)
STUMP_R, STUMP_H = 0.21, 0.44
CHOP_AT = (TOOL_X, STUMP_H / 2, FRONT_Z)   # the stump's middle
BLADE = 0.58                    # the axe head's reach from the haft to the edge, square to the haft
AXE_AXLE = (TOOL_X, STUMP_H + BLADE, 0.22)   # on a stand behind the stump: at the blow the haft lies level pointing
                                             # forward and the blade, square to it, comes straight down on the stump
AXE_UP = 110.0                  # about its own x: raised up and back over its stand, 0 is the blade on the stump
POST_W = 0.21                   # the stand's two posts stand this far either side of the tool's plane
SLIDE_FROM = (0.44, 0.11, -0.7)
SLIDE_TO = (0.0, TOP + 0.08, -0.92)
ROLL_AT = (PILE_X - LOG_R * 1.025, DECK + 0.03 + LOG_R + 2 * LOG_R * 1.75, 0.35)
ROLL_FROM = (-0.95, DECK + 0.1, 0.35)   # up the ramp on the left

CHUNK_R = 0.23                  # his 28 Nov change: the rock a bit bigger
PICK_X = 0.6
CHUNK_AT = (PICK_X, CHUNK_R * 0.85, FRONT_Z - 0.04)   # the rock on the ground in front
SPIKE = 0.62                    # the pick's point, square to the haft
PICK_AXLE = (PICK_X, CHUNK_AT[1] + CHUNK_R * 0.8 + SPIKE, 0.16)   # as the axe: level haft at the blow
PICK_UP = 110.0                 # about its own x: raised up and back, 0 is the point on the rock
ORE_FROM = (CHUNK_AT[0] - 0.14, CHUNK_AT[1] + 0.05, CHUNK_AT[2])
BIN_HINGE = (-0.25, 0.38, -0.5)   # the bin's front bottom edge; it tips forward (-z) onto the belt
# What the mine mines shows: the chunk, the falling ore, the bin's load and the heaps on the crates come in one part per
# item the node gives (content/nodes.json), named <mine>_chunk_<item> and so on; world shows the one of the nearest node.
# The two colours of each (the oak palette).
ORES = {"stone": ("cut_stone", "cut_stone_dark"), "iron_ore": ("rust", "stone_dark"), "coal": ("coal", "coal_light"),
        "copper": ("copper", "clay"), "silver": ("silver", "iron")}
BIN_TIP = 70.0
ORE_TO = (-0.25, 0.95, -0.25)


def boards_x(s, x0, x1, z, y0, y1, colour="table", t=0.05, n=None):
    """Horizontal boards across x at depth z, from y0 to y1, with seams."""
    n = n or max(2, round((y1 - y0) / 0.19))
    h = (y1 - y0) / n
    for k in range(n):
        s.box(((x0 + x1) / 2, y0 + h * (k + 0.5), z), (x1 - x0, h - 0.022, t), colour, chamfer=0.012)


def boards_z(s, z0, z1, x, y0, y1, colour="table", t=0.05, n=None):
    n = n or max(2, round((y1 - y0) / 0.19))
    h = (y1 - y0) / n
    for k in range(n):
        s.box((x, y0 + h * (k + 0.5), (z0 + z1) / 2), (t, h - 0.022, z1 - z0), colour, chamfer=0.012)


def xbrace(s, a, b, c, d, colour="frame", t=0.055):
    s.beam(a, b, t, colour)
    s.beam(c, d, t, colour)
    m = tuple((a[i] + b[i]) / 2 for i in range(3))
    s.cyl((m[0], m[1] - 0.04, m[2]), (m[0], m[1] + 0.04, m[2]), t * 1.25, "rope", sides=6, chamfer=0.0)


# The four steps (the game reads file, file_plank, file_stone, file_iron): the BUILDING takes the step's material
# (belt_steps.py FRAME maps, plus the deck slats); the GOODS (logs, chocks, chips, stones, a bucket) and the tools stay as
# they are, so the stone step is still a lumber camp full of wood.
SLATS = {"wood": {}, "plank": {"slat": "plank"}, "stone": {"slat": "cut_stone"}, "iron": {"slat": "iron"}}


def stepped(shape, step):
    """Give the building's own shape the step's colours."""
    m = {**FRAME[step], **SLATS[step]}
    shape.colour = [m.get(c, c) for c in shape.colour]
    return shape


def with_goods(s, g, step):
    """The building's shape in the step's colours with its goods (kept as they are) merged in."""
    stepped(s, step)
    s.merge(g, (0.0, 0.0, 0.0))
    return s


def log(s, a, b, r=LOG_R, colour="bark"):
    s.cyl(a, b, r, colour, sides=8, chamfer=0.02, cap_colour="cut")


def crate(s, x0, x1, z0, z1, top, braces=True, colour="table"):
    """A sturdy plank crate as in his references: corner posts, board walls, a cross brace on each face, iron corner
    straps with rivets, a plank lid with seams."""
    t = 0.09
    for x in (x0 + t / 2, x1 - t / 2):
        for z in (z0 + t / 2, z1 - t / 2):
            s.box((x, top / 2, z), (t, top, t), "frame", chamfer=0.02)
            for y in (0.16, top - 0.14):
                s.box((x, y, z), (t + 0.03, 0.05, t + 0.03), "iron_dark", chamfer=0.008)
            s.box((x, top + 0.02, z), (t + 0.01, 0.04, t + 0.01), "cut", chamfer=0.01)
    boards_x(s, x0 + t, x1 - t, z0 + 0.03, 0.05, top - 0.04, colour)
    boards_x(s, x0 + t, x1 - t, z1 - 0.03, 0.05, top - 0.04, colour)
    boards_z(s, z0 + t, z1 - t, x0 + 0.03, 0.05, top - 0.04, colour)
    boards_z(s, z0 + t, z1 - t, x1 - 0.03, 0.05, top - 0.04, colour)
    if braces:
        o = 0.012
        xbrace(s, (x0 + t, 0.1, z0 - o), (x1 - t, top - 0.08, z0 - o), (x0 + t, top - 0.08, z0 - o), (x1 - t, 0.1, z0 - o))
        xbrace(s, (x0 - o, 0.1, z0 + t), (x0 - o, top - 0.08, z1 - t), (x0 - o, top - 0.08, z0 + t), (x0 - o, 0.1, z1 - t))
        xbrace(s, (x1 + o, 0.1, z0 + t), (x1 + o, top - 0.08, z1 - t), (x1 + o, top - 0.08, z0 + t), (x1 + o, 0.1, z1 - t))
    for x in (x0 + 0.02, x1 - 0.02):                       # rim beams round the lid
        s.box((x, top, (z0 + z1) / 2), (0.07, 0.07, z1 - z0), "frame", chamfer=0.015)
    for z in (z0 + 0.02, z1 - 0.02):
        s.box(((x0 + x1) / 2, top, z), (x1 - x0, 0.07, 0.07), "frame", chamfer=0.015)


def stand(s, axle, back=True):
    """The tool's stand: two posts either side of the tool's plane (POST_W), the axle pin through them along x, a strut
    raking forward under each and, when there is room, one behind, a tie beam low between them."""
    x, y, z = axle
    for sx in (-1.0, 1.0):
        px = x + sx * POST_W
        s.box((px, 0.06, z), (0.24, 0.12, 0.26), "stone", chamfer=0.03)
        s.box((px, (y + 0.16) / 2, z), (0.1, y + 0.16, 0.1), "frame", chamfer=0.02)
        s.beam((px, 0.0, z - 0.4), (px, y - 0.42, z), 0.05, "frame")
        if back:
            s.beam((px, 0.0, z + 0.3), (px, y - 0.5, z), 0.05, "frame")
        s.box((px, y, z), (0.14, 0.17, 0.17), "iron_dark", chamfer=0.01)
        s.box((px, y + 0.15, z), (0.13, 0.05, 0.13), "cut", chamfer=0.01)
        s.cyl((px, y - 0.2, z), (px, y - 0.12, z), 0.075, "rope", sides=6, chamfer=0.0)
    s.box((x, 0.32, z), (2 * POST_W, 0.08, 0.08), "frame", chamfer=0.012)
    s.cyl((x - POST_W - 0.07, y, z), (x + POST_W + 0.07, y, z), 0.035, "iron_dark", sides=8, chamfer=0.0)


def tool_frame(axle, target, depth):
    """A tool hung on an axle along x whose striking point (depth past the haft's end, square to it) must sit on
    target, in front of it (-z). The tool is drawn as the scaffold's were, in a flat (u, v) plane with u the way
    forward reversed (u = z) and v up, then stood in its plane by forward(): the haft's direction d and the striking
    direction n, both in (u, v), and the haft's length (swing_parts, the scaffold script)."""
    (ex, ey), h, m = swing_parts(target[2] - axle[2], target[1] - axle[1], depth, True)
    return h, m, math.hypot(ex, ey)


def forward(shape):
    """Stands a tool drawn in the flat (u, v, w) plane into its plane square to x: u becomes z (the target in front, at
    minus u, comes to minus z) and w becomes minus x. A turn, not a mirror, so the faces keep their outside."""
    shape.v = [(-w, v, u) for u, v, w in shape.v]
    return shape


# ---------------------------------------------------------------- the lumber camp

def build_camp_frame(name, step="wood"):
    s = Shape(name + "_frame")
    g = Shape(name + "_goods")                             # what stays wood at every step
    x0, x1, z0, z1 = CRATE
    crate(s, x0, x1, z0, z1, DECK)
    for k in range(5):                                     # the deck's planks
        x = x0 + 0.14 + k * (x1 - x0 - 0.28) / 4
        s.box((x, DECK + 0.025, (z0 + z1) / 2), (0.25, 0.03, z1 - z0 - 0.1), "slat", chamfer=0.01)
    # the log pile on the deck: logs along z, sawn ends to the camera, a 4 / 3 pyramid, the top slot left for _roll
    for row, n in ((0, 4), (1, 3), (2, 0)):
        for k in range(n):
            x = PILE_X + (k - (n - 1) / 2) * LOG_R * 2.05
            y = DECK + 0.03 + LOG_R + row * LOG_R * 1.75
            log(g, (x, y, z0 + 0.12), (x, y, z1 - 0.1))
    for x in (PILE_X - 0.6, PILE_X + 0.6):                 # the stakes that hold the pile, roped across
        for z in (z0 + 0.15, z1 - 0.15):
            s.box((x, DECK + 0.4, z), (0.1, 0.76, 0.1), "frame", chamfer=0.02)
            s.cyl((x, DECK + 0.76, z), (x, DECK + 0.82, z), 0.065, "cut", sides=6, chamfer=0.0)
        s.cyl((x, DECK + 0.64, z0 + 0.15), (x, DECK + 0.64, z1 - 0.15), 0.022, "rope", sides=5, chamfer=0.0)
    s.cyl((PILE_X - 0.6, DECK + 0.64, z0 + 0.15), (PILE_X + 0.6, DECK + 0.64, z0 + 0.15), 0.022, "rope", sides=5, chamfer=0.0)
    # the ramp the rolled log comes up, on the left (-x) side
    for z in (0.2, 0.5):
        s.beam((x0, DECK + 0.02, z), (x0 - 0.15, 0.0, z), 0.05, "frame")
    # the chopping place in front of the stand: chips and a pale cut patch round the stump
    cx, cy, cz = CHOP_AT
    rng = random.Random(3)
    for k in range(10):
        a, d = rng.uniform(0, 6.28), rng.uniform(0.28, 0.42)
        g.box((cx + d * math.cos(a) * 0.6, 0.015, cz + d * math.sin(a)), (0.08, 0.025, 0.04), "cut", chamfer=0.005, turn=a)
    g.box((cx, 0.004, cz), (0.5, 0.008, 0.6), "cut", chamfer=0.0)
    stand(s, AXE_AXLE)
    s.beam((SLIDE_FROM[0] + 0.04, 0.02, SLIDE_FROM[2]), (SLIDE_TO[0] + 0.1, SLIDE_TO[1] - 0.06, SLIDE_TO[2] + 0.06), 0.12, "table")
    # split wood: a stack in front on the left and one behind the stand on the right
    for row, xs in ((0, (-0.53, -0.35, -0.17)), (1, (-0.44, -0.26))):
        for x in xs:
            log(g, (x, 0.085 + row * 0.15, -0.85), (x, 0.085 + row * 0.15, -0.45), r=0.085)
    for row, xs in ((0, (0.6, 0.78)), (1, (0.69,))):
        for x in xs:
            log(g, (x, 0.085 + row * 0.15, 0.58), (x, 0.085 + row * 0.15, 0.92), r=0.085)
    # small things: a coil of rope, a bucket, a saw hung on the crate
    s.cyl((-0.65, DECK + 0.03, 0.6), (-0.65, DECK + 0.1, 0.6), 0.15, "rope", sides=10, chamfer=0.02)
    g.lathe((-0.8, 0.0, -0.82), (-0.8, 0.3, -0.82), [(0, 0.12), (1, 0.15)], "table", sides=8, smooth=False)
    g.cyl((-0.8, 0.2, -0.82), (-0.8, 0.24, -0.82), 0.15, "iron_dark", sides=8, chamfer=0.0)
    s.prism([(-0.3, 0.3), (0.3, 0.3), (0.3, 0.42), (-0.3, 0.38)], -0.2, -0.19, "iron")   # the saw blade on the front
    s.box((-0.36, 0.36, -0.195), (0.12, 0.08, 0.03), "frame", chamfer=0.005)
    return with_goods(s, g, step)


def stump(chop):
    """A cut tree's bottom standing about its middle: a flared trunk in bark with ridges, roots reaching into the
    ground, the pale cut top with its year rings and the notch the axe made."""
    r, h = STUMP_R, STUMP_H
    b, top = -h / 2, h / 2
    chop.lathe((0.0, b, 0.0), (0.0, top - 0.01, 0.0), [(0, r * 1.28), (0.14, r * 1.06), (0.35, r), (1, r * 0.97)], "bark",
               sides=10, smooth=False)
    for k in range(5):                                     # roots
        a = 0.4 + k * 2 * math.pi / 5
        c, n = math.cos(a), math.sin(a)
        chop.beam((c * r * 0.8, b + 0.13, n * r * 0.8), (c * (r + 0.17), b + 0.0, n * (r + 0.17)), 0.075, "bark")
    for k in range(12):                                    # bark ridges, a little proud
        a = k * 2 * math.pi / 12
        chop.box((math.cos(a) * r * 0.98, b + h * 0.56, math.sin(a) * r * 0.98), (0.03, h * 0.72, 0.035), "clay_dark",
                 chamfer=0.0, turn=-a)
    chop.cyl((0.0, top - 0.02, 0.0), (0.0, top, 0.0), r * 0.97, "clay_dark", sides=10, chamfer=0.0)   # the bark's rim
    for k, (share, colour) in enumerate(((0.88, "cut"), (0.68, "table"), (0.6, "cut"), (0.4, "table"), (0.32, "cut"),
                                         (0.12, "table"))):
        chop.cyl((0.0, top, 0.0), (0.0, top + 0.004 * (k + 1), 0.0), r * share, colour, sides=12, chamfer=0.0)
    chop.box((0.0, top + 0.02, 0.0), (0.035, 0.03, r * 1.3), "clay_dark", chamfer=0.0)   # the axe's notch, along z


def build_camp_parts(name):
    axe = Shape(name + "_axe")                             # about its axle; 0 is DOWN, the edge on the stump
    d, n, L = tool_frame(AXE_AXLE, (CHOP_AT[0], STUMP_H, CHOP_AT[2]), BLADE)
    P = lambda along, side, z=0.0: (d[0] * along + n[0] * side, d[1] * along + n[1] * side, z)
    axe.cyl((0.0, 0.0, -0.13), (0.0, 0.0, 0.13), 0.075, "iron_dark", sides=8, chamfer=0.0)    # the axle hub
    axe.cyl(P(-0.15, 0.0), P(L + 0.12, 0.0), 0.06, "frame", sides=8, chamfer=0.012)           # the haft
    axe.cyl(P(-0.2, 0.0), P(-0.14, 0.0), 0.075, "cut", sides=8, chamfer=0.0)
    for f in (0.3, 0.55):
        axe.cyl(P(L * f - 0.03, 0.0), P(L * f + 0.03, 0.0), 0.072, "rope", sides=8, chamfer=0.0)
    def at(a, b):
        p = P(L + a, b)
        return (p[0], p[1])
    # the head, square to the haft, drawn from small convex pieces (the prism helper fills convex outlines only):
    # the eye round the haft, a short poll behind, a narrow neck, then a blade flaring to a curved bright edge whose
    # middle sits on the stump at the blow
    axe.prism([at(-0.12, -0.09), at(0.12, -0.09), at(0.12, 0.12), at(-0.12, 0.12)], -0.1, 0.1, "iron_dark")
    axe.prism([at(-0.07, -0.09), at(0.07, -0.09), at(0.05, -0.17), at(-0.05, -0.17)], -0.08, 0.08, "iron_dark")
    axe.prism([at(-0.09, 0.12), at(0.09, 0.12), at(0.1, 0.27), at(-0.1, 0.27)], -0.06, 0.06, "iron")
    edge = [(-0.3 + 0.6 * k / 8, BLADE - 0.08 * (2 * k / 8 - 1) ** 2) for k in range(9)]
    ring = [(-0.1, 0.27)] + [(a, b - 0.07) for a, b in edge] + [(0.1, 0.27)]
    for (a0, b0), (a1, b1) in zip(ring, ring[1:]):        # the blade, a fan of triangles from the neck
        axe.prism([at(0.0, 0.25), at(a0, b0), at(a1, b1)], -0.05, 0.05, "iron")
    for (a0, b0), (a1, b1) in zip(edge, edge[1:]):        # the bright edge, a strip of quads
        axe.prism([at(a0, b0 - 0.07), at(a1, b1 - 0.07), at(a1, b1), at(a0, b0)], -0.03, 0.03, "silver")
    forward(axe)
    chop = Shape(name + "_chop")
    stump(chop)
    slide = Shape(name + "_slide")                         # a split piece
    log(slide, (-0.18, 0.0, 0.0), (0.18, 0.0, 0.0), r=0.085)
    roll = Shape(name + "_roll")
    log(roll, (0.0, 0.0, -0.45), (0.0, 0.0, 0.42))
    return [axe, chop, slide, roll], d


def build_lumber_camp(name="lumber_camp", step="wood"):
    frame = build_camp_frame(name, step)
    parts, d = build_camp_parts(name)
    piv = {name + "_axe": AXE_AXLE, name + "_chop": CHOP_AT, name + "_slide": SLIDE_FROM, name + "_roll": ROLL_AT}
    return [frame] + parts, piv, {}


# ---------------------------------------------------------------- the mine

def stones(s, cx, cz, wide, deep, y, n, rng, size=0.11, colours=("cut_stone", "cut_stone_dark", "stone")):
    for k in range(n):
        x = cx + rng.uniform(-wide / 2 + size, wide / 2 - size)
        z = cz + rng.uniform(-deep / 2 + size, deep / 2 - size)
        s.lump((x, y + rng.uniform(0.0, 0.08), z), size * rng.uniform(0.8, 1.25), (1.0, 0.8, 1.0), rng.choice(colours), rng)


def build_mine_frame(name, step="wood"):
    s = Shape(name + "_frame")
    g = Shape(name + "_goods")                             # what stays as it is at every step
    rng = random.Random(11)
    crate(s, -0.85, 0.1, 0.05, 0.85, 0.95)                 # the store crate at the back, heaped with stones

    crate(s, 0.2, 0.85, 0.4, 0.85, 0.7, braces=False)      # a lower crate of ore at the back right

    ax, az = CHUNK_AT[0], CHUNK_AT[2]
    stand(s, PICK_AXLE, back=False)                        # no strut behind: the ore crate is there
    # the bin's cradle: two posts and the hinge pin at its front bottom, a stop beam behind
    hx, hy, hz = BIN_HINGE
    for dx in (-0.36, 0.36):
        s.box((hx + dx, hy / 2, hz), (0.08, hy, 0.08), "frame", chamfer=0.012)
        s.box((hx + dx, hy * 0.7, hz + 0.5), (0.08, hy * 1.4, 0.08), "frame", chamfer=0.012)
        s.cyl((hx + dx - 0.05, hy, hz), (hx + dx + 0.05, hy, hz), 0.05, "iron_dark", sides=8, chamfer=0.0)
    s.box((hx, 0.05, hz + 0.25), (0.8, 0.1, 0.6), "frame", chamfer=0.015)
    # the lip that guides the stones onto the belt
    s.box((hx + 0.1, TOP + 0.02, -0.92), (0.5, 0.04, 0.2), "table", chamfer=0.01)
    # small things: a shovel, a lantern post, a bucket, scattered stones
    s.beam((-0.8, 0.0, -0.2), (-0.62, 1.0, -0.05), 0.035, "frame")
    s.prism([(0.0, 0.0), (0.18, 0.0), (0.16, 0.24), (0.02, 0.24)], -0.84, -0.8, "iron")
    g.lathe((-0.78, 0.0, -0.82), (-0.78, 0.3, -0.82), [(0, 0.12), (1, 0.15)], "table", sides=8, smooth=False)
    g.cyl((-0.78, 0.22, -0.82), (-0.78, 0.26, -0.82), 0.15, "iron_dark", sides=8, chamfer=0.0)
    for k in range(8):                                     # chips round the rock
        a, d = rng.uniform(0, 6.28), rng.uniform(0.3, 0.42)
        g.lump((ax + d * math.cos(a) * 0.6, 0.03, az + d * math.sin(a)), 0.045, (1.0, 0.7, 1.0), "stone_dark", rng)
    g.box((ax, 0.004, az), (0.55, 0.008, 0.6), "stone_dark", chamfer=0.0)   # the dust patch round it
    return with_goods(s, g, step)


def build_mine_parts(name, step="wood"):
    pick = Shape(name + "_hammer")                         # about its axle; 0 is DOWN, the point on the rock
    d, n, L = tool_frame(PICK_AXLE, (CHUNK_AT[0], CHUNK_AT[1] + CHUNK_R * 0.8, CHUNK_AT[2]), SPIKE)
    n = (-n[0], -n[1])                                     # the point is drawn along -n below
    P = lambda along, side, z=0.0: (d[0] * along + n[0] * side, d[1] * along + n[1] * side, z)
    head = L
    pick.cyl((0.0, 0.0, -0.13), (0.0, 0.0, 0.13), 0.075, "iron_dark", sides=8, chamfer=0.0)
    pick.cyl(P(-0.15, 0.0), P(L + 0.1, 0.0), 0.06, "frame", sides=8, chamfer=0.012)
    for f in (0.3, 0.55):
        pick.cyl(P(L * f - 0.03, 0.0), P(L * f + 0.03, 0.0), 0.072, "rope", sides=8, chamfer=0.0)
    def at(a, b):
        p = P(head + a, b)
        return (p[0], p[1])
    # the head across the haft's end: a long curved point that reaches the chunk, a shorter flat fluke behind
    pick.prism([at(-0.13, -0.12), at(0.13, -0.12), at(0.13, 0.12), at(-0.13, 0.12)], -0.11, 0.11, "iron_dark")
    pick.prism([at(-0.1, -0.1), at(0.08, -0.1), at(0.16, -0.45), at(0.14, -0.62), at(0.02, -0.45)], -0.07, 0.07, "iron")
    pick.prism([at(0.16, -0.45), at(0.2, -0.6), at(0.14, -0.62)], -0.05, 0.05, "silver")
    pick.prism([at(-0.1, 0.1), at(0.08, 0.1), at(0.05, 0.42), at(-0.06, 0.44)], -0.06, 0.06, "iron")
    forward(pick)
    rng = random.Random(5)
    kinds = []
    for item, (c0, c1) in ORES.items():                    # one of each per item, all at their pivot; world shows one
        chunk = Shape(name + "_chunk_" + item)
        k = CHUNK_R / 0.17
        chunk.lump((0.0, 0.0, 0.0), CHUNK_R, (1.0, 0.85, 1.15), c0, random.Random(5))
        chunk.lump((0.05 * k, 0.06 * k, 0.09 * k), 0.08 * k, (1.0, 0.8, 1.0), c1, random.Random(6))
        chunk.lump((-0.06 * k, -0.02 * k, -0.08 * k), 0.07 * k, (1.0, 0.8, 1.0), c1, random.Random(7))
        chunk.lump((0.1 * k, -0.05 * k, -0.06 * k), 0.06 * k, (1.0, 0.8, 1.0), c0, random.Random(9))
        ore = Shape(name + "_ore_" + item)
        for k in range(3):
            ore.lump((0.08 * k - 0.08, 0.0, 0.05 * (k % 2)), 0.06, (1.0, 0.8, 1.0), (c0, c1)[k % 2], random.Random(8 + k))
        heap = Shape(name + "_heap_" + item)               # the stones heaped on the two crates
        r = random.Random(11)
        stones(heap, -0.375, 0.45, 0.85, 0.7, 0.95, 16, r, 0.15, (c0, c1))
        stones(heap, -0.375, 0.45, 0.5, 0.4, 1.08, 5, r, 0.13, (c0, c1))
        stones(heap, 0.525, 0.625, 0.55, 0.4, 0.7, 6, r, 0.11, (c0, c1))
        stones(heap, -0.78, -0.82, 0.2, 0.2, 0.28, 3, r, 0.06, (c0, c1))   # a few in the bucket
        load = Shape(name + "_load_" + item)               # child of the bin, built about its hinge
        stones(load, 0.0, 0.25, 0.56, 0.4, 0.37, 8, random.Random(12), 0.1, (c0, c1))
        kinds += [chunk, ore, heap, load]
    b = Shape(name + "_bin")                               # built about its hinge: the box sits behind the hinge (+z)
    w, deep, high = 0.66, 0.5, 0.42
    b.box((0.0, 0.03, deep / 2), (w, 0.06, deep), "frame", chamfer=0.01)
    for sx in (-1.0, 1.0):
        b.box((sx * (w / 2 - 0.025), high / 2, deep / 2), (0.05, high, deep), "table", chamfer=0.01)
        b.box((sx * (w / 2 + 0.01), high * 0.55, deep / 2), (0.02, 0.05, deep + 0.02), "iron_dark", chamfer=0.0)
    b.box((0.0, high / 2, 0.025), (w, high, 0.05), "table", chamfer=0.01)
    b.box((0.0, high / 2, deep - 0.025), (w, high, 0.05), "table", chamfer=0.01)
    for z in (0.025, deep - 0.025):
        b.box((0.0, high - 0.03, z), (w + 0.02, 0.06, 0.07), "frame", chamfer=0.01)
    b.beam((0.0, high + 0.25, deep / 2), (0.0, high, deep - 0.02), 0.03, "frame")        # a handle to tip it by
    stepped(b, step)                                       # the bin is the building's; its load is a part per item
    return [pick, b] + kinds


def build_mine(name="mine", step="wood"):
    frame = build_mine_frame(name, step)
    parts = build_mine_parts(name, step)
    piv = {name + "_hammer": PICK_AXLE, name + "_bin": BIN_HINGE}
    kids = {}
    for item in ORES:
        piv.update({name + "_chunk_" + item: CHUNK_AT, name + "_ore_" + item: ORE_FROM, name + "_heap_" + item: (0.0, 0.0, 0.0),
                    name + "_load_" + item: BIN_HINGE})
        kids[name + "_load_" + item] = name + "_bin"
    return [frame] + parts, piv, kids


# ---------------------------------------------------------------- pictures and export

def show(shapes, piv, kids, at, turn=None, ore="stone"):
    """Stand a built model at game point at (its colours are already the step's), showing only the parts of one ore."""
    obs = place(shapes, piv, kids, at, turn=turn)
    for o in obs:
        for part in ("_chunk_", "_ore_", "_heap_", "_load_"):
            if part in o.name and not o.name.endswith(part + ore):
                o.hide_render = True
                o.hide_set(True)
    return obs


def numbers():
    print("lumber_camp: axe axle", AXE_AXLE, "up", AXE_UP, "chop", CHOP_AT, "slide", SLIDE_FROM, "->", SLIDE_TO,
          "roll", ROLL_FROM, "->", ROLL_AT)
    print("mine: pick axle", PICK_AXLE, "up", PICK_UP, "chunk", CHUNK_AT, "ore", ORE_FROM, "->", ORE_TO, "bin hinge",
          BIN_HINGE, "tip", BIN_TIP)


def pictures(pics):
    """Four sides of each at rest (the tool down) and at work (the tool raised, the bin tipped), and the game camera."""
    os.makedirs(pics, exist_ok=True)
    ground(SUMMER)
    for pose, turn in (("rest", None), ("work", {"_axe": (0, AXE_UP)})):   # game x is Blender's -x, a mirror
        show(*build_lumber_camp(), (0.0, 0.0, 0.0), turn=turn)
        for side, yaw in SIDES:                            # the four sides with nothing in the way (the proof rule)
            game_camera(game_to_blender((0.0, 0.8, 0.0)), 8.5, yaw)
            shoot(pics + "lumber_camp_%s_%s.png" % (pose, side))
        tree("tree_conifer", "", -2.0, 0.0)                # the game camera with the trees it stands beside
        tree("tree_conifer", "", -3.0, 1.8)
        tree("tree_leafy", "", -1.6, 2.6)
        game_camera(game_to_blender((-0.4, 1.0, 0.0)), 30.0, 0.0)
        shoot(pics + "lumber_camp_%s_game_30.png" % pose)
        clear()
    for pose, turn in (("rest", None), ("work", {"_hammer": (0, PICK_UP), "_bin": (0, -BIN_TIP)})):
        show(*build_mine(), (0.0, 0.0, 0.0), turn=turn)
        for side, yaw in SIDES:
            game_camera(game_to_blender((0.0, 0.8, 0.0)), 8.5, yaw)
            shoot(pics + "mine_%s_%s.png" % (pose, side))
        rock("", 2.0, 0.0, (1.0, 1.0, 1.0))
        game_camera(game_to_blender((0.4, 1.0, 0.0)), 30.0, 0.0)
        shoot(pics + "mine_%s_game_30.png" % pose)
        clear()
    for i, item in enumerate(ORES):                        # what the mine mines shows: one mine per item, its rock tinted
        x = -6.4 + 3.2 * i
        tint = {"stone": (1.0, 1.0, 1.0), "iron_ore": (0.48, 0.3, 0.2), "coal": (0.25, 0.25, 0.28), "copper": (0.75, 0.45, 0.25),
                "silver": (0.8, 0.82, 0.86)}[item]
        rock("_mid", x + 1.7, 0.0, tint)
        show(*build_mine(), (x, 0.0, 0.0), ore=item)
        label(item.replace("_", " "), x, -1.8)
    game_camera(game_to_blender((0.0, 1.0, 0.0)), 17.0, 0.0)
    shoot(pics + "ores.png")
    clear()
    for i, step in enumerate(STEPS):                       # the four steps side by side, camps behind, mines in front
        x = -4.8 + 3.2 * i
        tree("tree_conifer", "", x - 2.0, 2.4)
        show(*build_lumber_camp("lumber_camp", step), (x, 0.0, 2.4))
        rock("", x + 1.6, -1.6, (1.0, 1.0, 1.0))
        show(*build_mine("mine", step), (x - 0.4, 0.0, -1.6))
        label(step, x, -3.4)
    game_camera(game_to_blender((0.0, 1.0, 0.4)), 17.0, 0.0)
    shoot(pics + "steps.png")
    clear()


numbers()
if os.environ.get("RICH_EXPORT"):
    root = os.environ["RICH_EXPORT"]
    os.makedirs(root, exist_ok=True)
    for step in STEPS:                                     # file, file_plank, file_stone, file_iron
        sfx = "" if step == "wood" else "_" + step
        for base, build in (("lumber_camp", build_lumber_camp), ("mine", build_mine)):
            shapes, piv, kids = build(base + sfx, step)
            obs = assemble(shapes, MAT, piv, kids)
            oak.export(os.path.join(root, base + sfx + ".glb"), obs)
            print(base + sfx, "tris", tris(obs), "parts", " ".join(sorted(o.name for o in obs)))
            for o in obs:
                bpy.data.objects.remove(o)
pictures(os.environ.get("RICH_PICS", REPO + "/docs/art/gatherers/pics-rich3") + "/")
