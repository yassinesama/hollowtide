"""The lumber camp and the mine at the ballista's level of detail (card FTT-401, his words 27 Nov: "When art built the
ballista, it did an incredible work, a lot of details, animations. Why does it get so stupid to make a sawmill with a
stupid axe going up and down?"), after his reference pictures (docs/art/reference/his-lumber-reference,
his-stone-reference, his-mine-junction-reference). Built with the oak kit (build_oak.py shapes and palette).

The building stands BESIDE its resource (on a tile touching one of its four sides). A crane on a turning mast faces the
resource and pulls it in; the work happens at the building. Footprint 2 by 2, origin its middle at the ground, the belt
leaves at the front (-z) edge, x 0, at belt height TOP. Game axes: x right, y up, z forward (north).

Lumber camp, the story: the hook pulls the next log from the tree beside; the big axe, hung low on its stand, chops
the log lying on the ground in front of the camp; the chopped piece hops up the ramp to the belt; a log rolls up onto
the pile on the crate. Parts:
  lumber_camp_frame  the braced plank crate, the log pile, the axe's stand, the ramp, the crane's post (still)
  lumber_camp_axe    the big axe, pivot AXE_AXLE, swings about its own z (square to the game camera): 0 is the blow, the
                     haft level and the blade (square to the haft) down on the log; AXE_UP (minus) raises it up
  lumber_camp_chop   the log on the ground being chopped, pivot CHOP_AT (its middle)
  lumber_camp_slide  a chopped piece, pivot SLIDE_FROM: move it along SLIDE_FROM -> SLIDE_TO onto the belt
  lumber_camp_roll   the top log of the pile, pivot ROLL_AT (its middle), at rest on the pile: roll it in from ROLL_FROM
  lumber_camp_turn   the crane's mast head and boom, pivot TURN_AT, turns about y: turn its +x to face the resource
  lumber_camp_reel   child of turn, the drum, pivot REEL_AT (turn frame), spins about local z
  lumber_camp_rope   child of turn, pivot ROPE_AT (the boom's tip, turn frame), hangs -y ROPE_LONG at scale 1
  lumber_camp_hook   child of turn, pivot HOOK_AT (turn frame, the rope's end)
Mine, the story: the winch hooks a chunk from the rock beside; the big pick, hung low as the axe, breaks the chunk lying
on the ground in front; the ore goes into the bin; the bin tips its load onto the belt. What it mines shows: the chunk,
the ore, the bin's load and the heaps on the crates come once per item a rock node gives (ORES: stone, iron_ore, coal,
copper, silver), and world shows the ones of the nearest node and hides the others. Parts:
  mine_frame          the crates, the pick's stand, the bin's cradle, the winch's post (still)
  mine_hammer         the big pick (name kept), pivot PICK_AXLE, about its own z: 0 is the blow, the point (square to
                      the haft) on the chunk; PICK_UP (minus) raises it
  mine_chunk_<item>   the chunk on the ground, pivot CHUNK_AT
  mine_ore_<item>     a few lumps, pivot ORE_FROM: move them along ORE_FROM -> ORE_TO into the bin
  mine_heap_<item>    the stones heaped on the two crates, pivot the origin (still)
  mine_bin            the bin, pivot BIN_HINGE (its front bottom edge), tips about local x: BIN_TIP pours it onto the belt
  mine_load_<item>    child of the bin, its load of stones
  mine_turn, mine_reel, mine_rope, mine_hook   the winch, as the camp's crane
All the numbers are printed when the script runs.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/gatherers/build_rich.py
Env: RICH_PICS = pictures folder (default docs/art/gatherers/pics-rich2); RICH_EXPORT = a folder to write the .glb files.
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
CRATE = (-0.85, 0.58, -0.15, 0.85)   # x0, x1, z0, z1 of the crate
LOG_R = 0.14
PILE_X = (-0.85 + 0.58) / 2      # the pile sits in the middle of the crate
FRONT_Z = -0.66                 # the line in front of the crate where the log and the chunk lie on the ground
CHOP_AT = (-0.4, LOG_R + 0.04, FRONT_Z)   # the log being chopped, lying across x on two chocks
BLADE = 0.58                    # the axe head's reach from the haft to the edge, square to the haft (his note 1)
AXE_AXLE = (0.5, CHOP_AT[1] + LOG_R + BLADE, FRONT_Z)   # low on a stand: at the blow the haft lies level and the
                                             # blade, square to it, comes straight down on the log; it swings in
                                             # x and y, square to the game camera
AXE_UP = -110.0                 # about its own z: raised up over its stand (minus), 0 is the blade on the log
SLIDE_FROM = (0.08, LOG_R + 0.04, FRONT_Z)
SLIDE_TO = (0.0, TOP + 0.08, -0.92)
ROLL_AT = (PILE_X - LOG_R * 1.025, DECK + 0.03 + LOG_R + 2 * LOG_R * 1.75, 0.35)
ROLL_FROM = (0.75, DECK + 0.1, 0.35)
TURN_AT = (0.8, 2.1, 0.75)     # the crane's mast top, back right corner
BOOM = 1.25
REEL_AT = (-0.25, -0.35, 0.0)   # in the turn's frame
ROPE_AT = (BOOM, -0.06, 0.0)
ROPE_LONG = 0.7
HOOK_AT = (BOOM, -0.06 - ROPE_LONG, 0.0)

CHUNK_R = 0.17
CHUNK_AT = (-0.62, CHUNK_R * 0.85, FRONT_Z - 0.04)   # the chunk on the ground in front (his note 2)
SPIKE = 0.62                    # the pick's point, square to the haft
PICK_AXLE = (0.32, CHUNK_AT[1] + CHUNK_R * 0.8 + SPIKE, FRONT_Z - 0.04)   # as the axe: level haft at the blow
PICK_UP = -110.0                # about its own z: raised up over its stand (minus), 0 is the point on the chunk
ORE_FROM = (CHUNK_AT[0] + 0.12, CHUNK_AT[1] + 0.05, CHUNK_AT[2])
BIN_HINGE = (-0.25, 0.38, -0.5)   # the bin's front bottom edge; it tips forward (-z) onto the belt
# What the mine mines shows (his note 3): the chunk, the falling ore, the bin's load and the heaps on the crates come in
# one part per item the node gives (content/nodes.json), named <mine>_chunk_<item> and so on; world shows the one of the
# nearest node. The two colours of each (the oak palette).
ORES = {"stone": ("cut_stone", "cut_stone_dark"), "iron_ore": ("rust", "stone_dark"), "coal": ("coal", "coal_light"),
        "copper": ("copper", "clay"), "silver": ("silver", "iron")}
BIN_TIP = 70.0
ORE_TO = (-0.25, 0.95, -0.25)
W_TURN_AT = (0.78, 2.1, 0.78)   # the winch's mast top, back right corner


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


def crane_parts(name, step_colour="frame"):
    """The crane's moving parts, built about their pivots: the boom on the mast head, the drum, the rope, the hook."""
    t = Shape(name + "_turn")
    t.cyl((0.0, -0.12, 0.0), (0.0, 0.06, 0.0), 0.13, "iron_dark", sides=8, chamfer=0.01)     # the mast cap
    t.beam((-0.45, 0.0, 0.0), (BOOM + 0.08, 0.0, 0.0), 0.11, step_colour)                   # the boom
    t.beam((0.0, 0.42, 0.0), (BOOM * 0.75, 0.02, 0.0), 0.04, "rope")                        # its stay
    t.beam((0.0, 0.0, 0.0), (0.0, 0.45, 0.0), 0.06, "frame")
    t.box((-0.52, -0.05, 0.0), (0.22, 0.22, 0.22), "stone", chamfer=0.03)                   # counterweight
    t.cyl((BOOM, -0.06, -0.06), (BOOM, -0.06, 0.06), 0.06, "peg", sides=8, chamfer=0.0)   # the pulley
    for z in (-0.08, 0.08):
        t.box((REEL_AT[0], REEL_AT[1] / 2, z), (0.05, -REEL_AT[1] + 0.1, 0.03), "frame", chamfer=0.005)
    r = Shape(name + "_reel")
    r.cyl((0.0, 0.0, -0.07), (0.0, 0.0, 0.07), 0.065, "rope", sides=10, chamfer=0.0)
    for z in (-0.075, 0.075):
        r.cyl((0.0, 0.0, z - 0.01), (0.0, 0.0, z + 0.01), 0.11, "frame", sides=10, chamfer=0.0)
    for k in range(4):                                     # the crank's spokes
        a = k * math.pi / 2
        r.cyl((0.0, 0.0, 0.1), (0.14 * math.cos(a), 0.14 * math.sin(a), 0.1), 0.016, "peg", sides=4, chamfer=0.0)
    rope = Shape(name + "_rope")
    rope.cyl((0.0, 0.0, 0.0), (0.0, -ROPE_LONG, 0.0), 0.017, "rope", sides=6, chamfer=0.0)
    h = Shape(name + "_hook")
    h.box((0.0, -0.05, 0.0), (0.1, 0.1, 0.1), "iron_dark", chamfer=0.015)
    h.beam((0.0, -0.1, 0.0), (0.0, -0.3, 0.0), 0.045, "iron")
    h.beam((0.0, -0.3, 0.0), (0.14, -0.25, 0.0), 0.045, "iron")
    h.beam((0.14, -0.25, 0.0), (0.15, -0.15, 0.0), 0.045, "iron")
    shapes = [t, r, rope, h]
    return shapes


def crane_pivots(name, at):
    piv = {name + "_turn": at}
    kids = {}
    for part, p in (("_reel", REEL_AT), ("_rope", ROPE_AT), ("_hook", HOOK_AT)):
        piv[name + part] = tuple(at[i] + p[i] for i in range(3))
        kids[name + part] = name + "_turn"
    return piv, kids


def mast(s, at, top):
    """The crane's mast: a stout post on a pad with four raking struts, lashings, a ladder of pegs."""
    x, z = at[0], at[2]
    s.box((x, 0.06, z), (0.34, 0.12, 0.34), "stone", chamfer=0.03)
    s.cyl((x, 0.1, z), (x, top - 0.1, z), 0.11, "bark", sides=8, chamfer=0.0)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        s.beam((x + 0.42 * math.cos(a), 0.05, z + 0.42 * math.sin(a)), (x, 0.95, z), 0.05, "frame")
    for y in (0.95, top - 0.4):
        s.cyl((x, y - 0.05, z), (x, y + 0.05, z), 0.105, "rope", sides=8, chamfer=0.0)
    for k in range(6):
        y = 0.45 + k * 0.3
        s.cyl((x - 0.12, y, z), (x + 0.12, y, z), 0.02, "peg", sides=4, chamfer=0.0)


def stand(s, axle):
    """The tool's stand: a post behind the axle (+z) with a raking strut, a bearing block reaching forward over the
    tool, the axle pin along z."""
    x, y, z = axle
    pz = z + 0.32
    s.box((x, 0.06, pz), (0.26, 0.12, 0.26), "stone", chamfer=0.03)
    s.box((x, (y + 0.2) / 2, pz), (0.11, y + 0.2, 0.11), "frame", chamfer=0.02)
    s.beam((x, 0.0, pz + 0.4), (x, y - 0.45, pz), 0.055, "frame")
    s.beam((x - 0.35, 0.0, pz), (x, y - 0.6, pz), 0.05, "frame")
    s.box((x, y + 0.12, z + 0.15), (0.12, 0.1, 0.42), "frame", chamfer=0.015)
    s.box((x, y + 0.2, pz), (0.16, 0.05, 0.16), "cut", chamfer=0.01)
    s.box((x, y + 0.02, z + 0.12), (0.16, 0.14, 0.12), "iron_dark", chamfer=0.01)
    s.cyl((x, y, z - 0.08), (x, y, z + 0.2), 0.05, "iron_dark", sides=8, chamfer=0.0)
    s.cyl((x, y + 0.15, pz - 0.06), (x, y + 0.15, pz + 0.06), 0.08, "rope", sides=6, chamfer=0.0)


def tool_frame(axle, target, depth):
    """A tool hung on an axle along z whose striking point (depth past the haft's end, square to it) must sit on
    target, striking the plus way (counter clockwise seen from the south camera, x right and y up): the haft's direction
    d and the striking direction n, both in (x, y), and the haft's length (swing_parts, the scaffold script)."""
    (ex, ey), h, m = swing_parts(target[0] - axle[0], target[1] - axle[1], depth, True)
    return h, m, math.hypot(ex, ey)


# ---------------------------------------------------------------- the lumber camp

def build_camp_frame(name, step="wood"):
    s = Shape(name + "_frame")
    g = Shape(name + "_goods")                             # what stays wood at every step
    x0, x1, z0, z1 = CRATE
    crate(s, x0, x1, z0, z1, DECK)
    for k in range(6):                                     # the deck's planks
        x = x0 + 0.14 + k * (x1 - x0 - 0.28) / 5
        s.box((x, DECK + 0.025, (z0 + z1) / 2), (0.25, 0.03, z1 - z0 - 0.1), "slat", chamfer=0.01)
    # the log pile on the deck: logs along z, sawn ends to the camera, a 4 / 3 pyramid, the top slot left for _roll
    for row, n in ((0, 4), (1, 3), (2, 0)):
        for k in range(n):
            x = PILE_X + (k - (n - 1) / 2) * LOG_R * 2.05
            y = DECK + 0.03 + LOG_R + row * LOG_R * 1.75
            log(g, (x, y, z0 + 0.12), (x, y, z1 - 0.1))
    for x in (PILE_X - 0.64, PILE_X + 0.64):               # the stakes that hold the pile, roped across
        for z in (z0 + 0.15, z1 - 0.15):
            s.box((x, DECK + 0.4, z), (0.1, 0.76, 0.1), "frame", chamfer=0.02)
            s.cyl((x, DECK + 0.76, z), (x, DECK + 0.82, z), 0.065, "cut", sides=6, chamfer=0.0)
        s.cyl((x, DECK + 0.64, z0 + 0.15), (x, DECK + 0.64, z1 - 0.15), 0.022, "rope", sides=5, chamfer=0.0)
    s.cyl((PILE_X - 0.64, DECK + 0.64, z0 + 0.15), (PILE_X + 0.64, DECK + 0.64, z0 + 0.15), 0.022, "rope", sides=5, chamfer=0.0)
    # the ramp the rolled log comes up, on the +x side
    s.beam((0.85, DECK + 0.02, 0.2), (1.0, 0.0, 0.2), 0.05, "frame")
    s.beam((0.85, DECK + 0.02, 0.5), (1.0, 0.0, 0.5), 0.05, "frame")
    # the chopping place in front: two chocks under the log, chips and a pale cut round about, a short ramp to the belt
    cx, cy, cz = CHOP_AT
    for dx in (-0.25, 0.22):
        g.box((cx + dx, 0.04, cz), (0.12, 0.08, 0.3), "bark", chamfer=0.02)
    rng = random.Random(3)
    for k in range(9):
        a, d = rng.uniform(0, 6.28), rng.uniform(0.3, 0.55)
        g.box((cx + d * math.cos(a), 0.015, cz + d * math.sin(a) * 0.6), (0.08, 0.025, 0.04), "cut", chamfer=0.005, turn=a)
    g.box((cx - 0.1, 0.004, cz), (0.9, 0.008, 0.45), "cut", chamfer=0.0)
    stand(s, AXE_AXLE)
    s.beam((SLIDE_FROM[0] + 0.05, 0.02, SLIDE_FROM[2] + 0.02), (SLIDE_TO[0] + 0.1, SLIDE_TO[1] - 0.06, SLIDE_TO[2] + 0.06), 0.12, "table")
    # small things: a coil of rope, a bucket, a saw hung on the crate, wood chips
    s.cyl((-0.65, DECK + 0.03, 0.6), (-0.65, DECK + 0.1, 0.6), 0.15, "rope", sides=10, chamfer=0.02)
    g.lathe((0.3, 0.0, -0.75), (0.3, 0.3, -0.75), [(0, 0.12), (1, 0.15)], "table", sides=8, smooth=False)
    g.cyl((0.3, 0.2, -0.75), (0.3, 0.24, -0.75), 0.15, "iron_dark", sides=8, chamfer=0.0)
    s.prism([(-0.3, 0.3), (0.3, 0.3), (0.3, 0.42), (-0.3, 0.38)], -0.2, -0.19, "iron")   # the saw blade on the front
    s.box((-0.36, 0.36, -0.195), (0.12, 0.08, 0.03), "frame", chamfer=0.005)
    mast(s, TURN_AT, TURN_AT[1])
    return with_goods(s, g, step)


def build_camp_parts(name):
    axe = Shape(name + "_axe")                             # about its axle; 0 is DOWN, the edge on the chopped log
    d, n, L = tool_frame(AXE_AXLE, (CHOP_AT[0], CHOP_AT[1] + LOG_R), BLADE)
    P = lambda along, side, z=0.0: (d[0] * along + n[0] * side, d[1] * along + n[1] * side, z)
    axe.cyl((0.0, 0.0, -0.1), (0.0, 0.0, 0.14), 0.075, "iron_dark", sides=8, chamfer=0.0)    # the axle hub
    axe.cyl(P(-0.15, 0.0), P(L + 0.12, 0.0), 0.06, "frame", sides=8, chamfer=0.012)           # the haft
    axe.cyl(P(-0.2, 0.0), P(-0.14, 0.0), 0.075, "cut", sides=8, chamfer=0.0)
    for f in (0.3, 0.55):
        axe.cyl(P(L * f - 0.03, 0.0), P(L * f + 0.03, 0.0), 0.072, "rope", sides=8, chamfer=0.0)
    # the head at the haft's end: the eye, a broad bearded blade whose bright edge is on the log, the poll behind
    def at(a, b):
        p = P(L + a, b)
        return (p[0], p[1])
    # the head, square to the haft, drawn from small convex pieces (the prism helper fills convex outlines only):
    # the eye round the haft, a short poll behind, a narrow neck, then a blade flaring to a curved bright edge whose
    # middle sits on the log at the blow
    axe.prism([at(-0.12, -0.09), at(0.12, -0.09), at(0.12, 0.12), at(-0.12, 0.12)], -0.1, 0.1, "iron_dark")
    axe.prism([at(-0.07, -0.09), at(0.07, -0.09), at(0.05, -0.17), at(-0.05, -0.17)], -0.08, 0.08, "iron_dark")
    axe.prism([at(-0.09, 0.12), at(0.09, 0.12), at(0.1, 0.27), at(-0.1, 0.27)], -0.06, 0.06, "iron")
    edge = [(-0.3 + 0.6 * k / 8, BLADE - 0.08 * (2 * k / 8 - 1) ** 2) for k in range(9)]
    ring = [(-0.1, 0.27)] + [(a, b - 0.07) for a, b in edge] + [(0.1, 0.27)]
    for (a0, b0), (a1, b1) in zip(ring, ring[1:]):        # the blade, a fan of triangles from the neck
        axe.prism([at(0.0, 0.25), at(a0, b0), at(a1, b1)], -0.05, 0.05, "iron")
    for (a0, b0), (a1, b1) in zip(edge, edge[1:]):        # the bright edge, a strip of quads
        axe.prism([at(a0, b0 - 0.07), at(a1, b1 - 0.07), at(a1, b1), at(a0, b0)], -0.03, 0.03, "silver")
    chop = Shape(name + "_chop")                           # the log on the ground, across x
    log(chop, (-0.42, 0.0, 0.0), (0.42, 0.0, 0.0))
    chop.box((0.0, LOG_R - 0.015, 0.0), (0.06, 0.04, 0.14), "cut", chamfer=0.0)   # the notch the axe made
    slide = Shape(name + "_slide")
    log(slide, (-0.2, 0.0, 0.0), (0.2, 0.0, 0.0), r=0.09)
    roll = Shape(name + "_roll")
    log(roll, (0.0, 0.0, -0.45), (0.0, 0.0, 0.42))
    return [axe, chop, slide, roll], d


def build_lumber_camp(name="lumber_camp", step="wood"):
    frame = build_camp_frame(name, step)
    parts, d = build_camp_parts(name)
    piv = {name + "_axe": AXE_AXLE, name + "_chop": CHOP_AT, name + "_slide": SLIDE_FROM, name + "_roll": ROLL_AT}
    cp, kids = crane_pivots(name, TURN_AT)
    piv.update(cp)
    return [frame] + parts + crane(name, step), piv, kids


def crane(name, step):
    """The crane's parts, its boom and drum in the step's colours (the rope and hook as they are)."""
    shapes = crane_parts(name)
    for sh in shapes[:2]:
        stepped(sh, step)
    return shapes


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

    crate(s, 0.2, 0.85, 0.12, 0.55, 0.7, braces=False)     # a lower crate of ore on the right

    ax, az = CHUNK_AT[0], CHUNK_AT[2]
    stand(s, PICK_AXLE)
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
    g.lathe((0.8, 0.0, -0.82), (0.8, 0.3, -0.82), [(0, 0.12), (1, 0.15)], "table", sides=8, smooth=False)
    g.cyl((0.8, 0.22, -0.82), (0.8, 0.26, -0.82), 0.15, "iron_dark", sides=8, chamfer=0.0)
    for k in range(6):                                     # chips round the chunk
        a, d = rng.uniform(0, 6.28), rng.uniform(0.25, 0.42)
        g.lump((ax + d * math.cos(a), 0.03, az + d * math.sin(a) * 0.6), 0.045, (1.0, 0.7, 1.0), "stone_dark", rng)
    mast(s, W_TURN_AT, W_TURN_AT[1])
    return with_goods(s, g, step)


def build_mine_parts(name, step="wood"):
    pick = Shape(name + "_hammer")                         # about its axle; 0 is DOWN, the point on the chunk
    d, n, L = tool_frame(PICK_AXLE, (CHUNK_AT[0], CHUNK_AT[1] + CHUNK_R * 0.8), SPIKE)
    n = (-n[0], -n[1])                                     # the point is drawn along -n below
    P = lambda along, side, z=0.0: (d[0] * along + n[0] * side, d[1] * along + n[1] * side, z)
    head = L
    pick.cyl((0.0, 0.0, -0.1), (0.0, 0.0, 0.14), 0.075, "iron_dark", sides=8, chamfer=0.0)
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
    rng = random.Random(5)
    kinds = []
    for item, (c0, c1) in ORES.items():                    # one of each per item, all at their pivot; world shows one
        chunk = Shape(name + "_chunk_" + item)
        chunk.lump((0.0, 0.0, 0.0), CHUNK_R, (1.15, 0.85, 1.0), c0, random.Random(5))
        chunk.lump((0.09, 0.06, 0.05), 0.08, (1.0, 0.8, 1.0), c1, random.Random(6))
        chunk.lump((-0.08, -0.02, -0.06), 0.07, (1.0, 0.8, 1.0), c1, random.Random(7))
        ore = Shape(name + "_ore_" + item)
        for k in range(3):
            ore.lump((0.08 * k - 0.08, 0.0, 0.05 * (k % 2)), 0.06, (1.0, 0.8, 1.0), (c0, c1)[k % 2], random.Random(8 + k))
        heap = Shape(name + "_heap_" + item)               # the stones heaped on the two crates
        r = random.Random(11)
        stones(heap, -0.375, 0.45, 0.85, 0.7, 0.95, 16, r, 0.15, (c0, c1))
        stones(heap, -0.375, 0.45, 0.5, 0.4, 1.08, 5, r, 0.13, (c0, c1))
        stones(heap, 0.525, 0.335, 0.55, 0.35, 0.7, 6, r, 0.11, (c0, c1))
        stones(heap, 0.8, -0.82, 0.2, 0.2, 0.28, 3, r, 0.06, (c0, c1))   # a few in the bucket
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
    cp, kids = crane_pivots(name, W_TURN_AT)
    piv.update(cp)
    for item in ORES:
        piv.update({name + "_chunk_" + item: CHUNK_AT, name + "_ore_" + item: ORE_FROM, name + "_heap_" + item: (0.0, 0.0, 0.0),
                    name + "_load_" + item: BIN_HINGE})
        kids[name + "_load_" + item] = name + "_bin"
    return [frame] + parts + crane(name, step), piv, kids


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
          "roll", ROLL_FROM, "->", ROLL_AT, "turn", TURN_AT, "reel", REEL_AT, "rope", ROPE_AT, ROPE_LONG, "hook", HOOK_AT)
    print("mine: pick axle", PICK_AXLE, "up", PICK_UP, "chunk", CHUNK_AT, "ore", ORE_FROM, "->", ORE_TO, "bin hinge",
          BIN_HINGE, "tip", BIN_TIP, "turn", W_TURN_AT)


def pictures(pics):
    """Four sides of each at rest (the tool down) and at work (the tool raised, the bin tipped), and the game camera."""
    os.makedirs(pics, exist_ok=True)
    ground(SUMMER)
    camp_turn = {"_turn": (2, 180.0)}                      # face the tree on the -x side (Blender z is game y)
    for pose, turn in (("rest", camp_turn), ("work", {**camp_turn, "_axe": (1, AXE_UP)})):
        tree("tree_conifer", "", -2.0, 0.0)
        tree("tree_conifer", "", -3.0, 1.8)
        tree("tree_leafy", "", -1.6, 2.6)
        show(*build_lumber_camp(), (0.0, 0.0, 0.0), turn=turn)
        for side, yaw in SIDES:
            game_camera(game_to_blender((-0.4, 1.0, 0.0)), 8.5, yaw)
            shoot(pics + "lumber_camp_%s_%s.png" % (pose, side))
        game_camera(game_to_blender((-0.4, 1.0, 0.0)), 30.0, 0.0)
        shoot(pics + "lumber_camp_%s_game_30.png" % pose)
        clear()
    for pose, turn in (("rest", None), ("work", {"_hammer": (1, PICK_UP), "_bin": (0, -BIN_TIP)})):
        rock("", 2.0, 0.0, (1.0, 1.0, 1.0))
        show(*build_mine(), (0.0, 0.0, 0.0), turn=turn)
        for side, yaw in SIDES:
            game_camera(game_to_blender((0.4, 1.0, 0.0)), 8.5, yaw)
            shoot(pics + "mine_%s_%s.png" % (pose, side))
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
        show(*build_lumber_camp("lumber_camp", step), (x, 0.0, 2.4), turn={"_turn": (2, 180.0)})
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
pictures(os.environ.get("RICH_PICS", REPO + "/docs/art/gatherers/pics-rich2") + "/")
