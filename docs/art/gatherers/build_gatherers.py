"""The lumber camp and the mine as a scaffold over their resource (card FTT-395, his words 27 Nov: the camp and the mine are
built ON their resource, "I imagine an axe big because it represents the thing (not the fishing thing). Have it go up and
down, smash." The resource "gets smaller as it has less hp: 3 sizes, one from full to 75%, then 75 to 25%, and under 25%
the smallest." The camp has a small hook that now and then pulls the next full tree onto the spot.)

Files (Art/Feel/gatherers), each in the four steps named as the game's steps (file, file_plank, file_stone, file_iron):
  lumber_camp   a 2 by 2 scaffold standing over the tree on its node, the big axe its main part, a small crane on a corner
                post with the hook. Parts:
                  lumber_camp_frame   the scaffold, the chute, the crane's post (still)
                  lumber_camp_axe     the big axe, hung from the top of the front left (-x, -z) corner, pivot AXE_HINGE;
                                      the part rests yawed AXE_YAW (45) about y so its own +x points at the trunk, and
                                      turns about ITS OWN z. As exported it is DOWN, its edge in the trunk at CUT_Y (the
                                      same for the three tree sizes). AXE_UP (-110) swings it out over the corner; it
                                      smashes back in to 0.
                  lumber_camp_turn    the crane's arm, pivot TURN_AT, turns about y (at 0 the arm points +x)
                  lumber_camp_reel    child of the turn, pivot REEL_AT, spins about its own axle (z of the turn)
                  lumber_camp_rope    child of the turn, pivot ROPE_AT (the arm's tip), hangs down -y, ROPE_LONG long at
                                      scale 1: stretch it along y to reach
                  lumber_camp_hook    child of the turn, pivot HOOK_AT (the rope's end)
  mine          the same scaffold over the rock on its node, a big pick on a hinge. Parts:
                  mine_frame          the scaffold and the chute (still)
                  mine_hammer         the big pick (name kept), hung from the -x top beam, pivot PICK_HINGE, turns
                                      about z. As exported its point is on the top of the SMALL rock. PICK_DOWN: the turn
                                      per rock size where it meets the rock (printed when the script runs; plus = higher,
                                      for the bigger rocks); PICK_UP (+75)
                                      raises it over the top of the scaffold; it smashes back down.
Things fall from the cut into the chute at the -z side and leave the footprint at (0, TOP, -1), on a belt's line.

Trees and rocks in three sizes, the same foot (Art/Feel/trees, Art/Feel/rocks):
  tree_leafy, tree_leafy_b, tree_leafy_c, tree_conifer: the full tree is the existing file; <file>_mid and <file>_small are
  the same tree shorter and narrower, with fresh axe cuts on the -x side of the trunk. Same part names with the size in the
  file name (tree_leafy_mid_trunk, tree_leafy_mid_clump_0 .. 15; tree_conifer_mid_trunk, _leaves_full, _leaves_thin), so
  the season code reads them as it reads the full tree. Draw them at the FULL tree's scale (game height of the full tree
  / its model height), not each fitted to a height, or the small one grows back to full height.
  rock_node, rock_node_mid, rock_node_small: one rock for every ore, pale grey with near white veins, so the node's tint
  (Looks.json nodes colour) shows the ore. Modelled at game size for a node under a 2 by 2 mine (full 1.6 wide, 1.0 tall):
  draw at scale 1.

Origin of every file: the middle of the footprint (the node) at the ground; y up; game axes (x right, z forward).

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/gatherers/build_gatherers.py
Env: GATHERERS_EXPORT = a scratch folder (writes gatherers/, trees/, rocks/ under it); GATHERERS_PICS = pictures folder
(default docs/playtest/2026-11-27-scaffolds); GATHERERS_SHOTS = any of "game camp mine sizes steps" (default all).
"""
import math
import os
import random

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"

# The trees' own builders (docs/art/trees/build_trees.py), read up to its pictures part so nothing runs.
_src = open(W + "trees/build_trees.py").read()
exec(_src[:_src.index("# ---------------------------------------------------------------- the season pictures")], globals())
TREE_FILES = dict(FILES)
# The step colours, the camera, labels and plain items (docs/art/belts/belt_steps.py), lent without its pictures.
_keep = {k: os.environ.pop(k, None) for k in ("STEPS_EXPORT", "STEPS_SHOTS")}
os.environ["STEPS_SHOTS"] = "none"
exec(open(W + "belts/belt_steps.py").read(), globals())
for k, v in _keep.items():
    os.environ.pop(k, None)
    if v is not None:
        os.environ[k] = v

HALF2 = 1.0                     # the footprint: 2 by 2 tiles
POST = 0.9                      # the corner posts
TALL = 3.2                      # the scaffold's top frame: the axe and the pick hang from it
LEDGER = 1.65                   # the middle ring of beams
CUT_Y = 0.7                     # where the axe bites the trunk (game height, every tree size)
TRUNK_FACE = 0.17               # the trunk's face at the cut, from the middle, in game metres (full tree at game scale)
AXE_REACH = 1.2                 # the hinge, from the middle along the diagonal to the front left (-x, -z) corner, at the top
AXE_HINGE = (-AXE_REACH / math.sqrt(2), TALL - 0.1, -AXE_REACH / math.sqrt(2))
AXE_YAW = 45.0                  # the axe part is turned this much about y, so its own +x points from its corner to the trunk
AXE_UP = -110.0                 # about its own z: swung out over the front left corner (minus); 0 is in the trunk
AXE_BLADE = (1.5, 0.85)         # the blade: long along the handle, deep from the handle to the edge
TURN_AT = (POST, TALL + 0.55, POST)
REEL_AT = (0.2, -0.12, 0.0)     # in the turn's frame
ROPE_AT = (0.85, -0.02, 0.0)
ROPE_LONG = 0.45
HOOK_AT = (0.85, -0.02 - ROPE_LONG, 0.0)
PICK_HINGE = (-0.85, TALL - 0.12, 0.0)   # on the -x top beam; the pick hangs from it and swings in x (square to the game camera)
PICK_SPIKE = 0.85                        # the head's point, past the handle's end
PICK_UP = 75.0                           # raised up over the top (plus); 0 is the point on the top of the full rock
ROCKS = {"": (1.6, 1.0, 1.0), "_mid": (1.3, 0.75, 0.8), "_small": (0.95, 0.5, 0.6)}   # size: wide, tall, depth share
TREE_SIZES = {"_mid": (0.72, 0.85), "_small": (0.45, 0.7)}                           # size: height and width factors
GAME_TREE = {"tree_conifer": 3.8}                                                    # the game's drawn height (WorldGame.Nodes)
LEAFY_GAME = 3.4


def frame_box(s, a, b, colour="frame", t=0.09):
    """A beam between two points (game metres), square, any slant."""
    s.beam(a, b, t, colour)


# ---------------------------------------------------------------- the scaffold, shared by both

def scaffold(s, step, hinge_y, crane=False, corner_hinge=None):
    """Four corner posts on pads, a sill on three sides (the -z side stays open for the chute), a ring of beams at LEDGER
    and one at TALL, cross braces on the +x and +z sides, and the bearing beam on the -x side at hinge_y."""
    pad = "stone" if step != "stone" else "stone_dark"
    for cx in (-POST, POST):
        for cz in (-POST, POST):
            top = TURN_AT[1] - 0.05 if crane and cx > 0 and cz > 0 else TALL + 0.05
            s.box((cx, top / 2, cz), (0.11, top, 0.11), "bark" if step == "wood" else "frame", chamfer=0.02)
            foot = 0.35 if step == "stone" else 0.06
            s.box((cx, foot / 2, cz), (0.2, foot, 0.2), pad, chamfer=0.02)
            if step == "iron":
                for y in (LEDGER, TALL):
                    s.box((cx, y, cz), (0.14, 0.12, 0.14), "iron_dark", chamfer=0.0)
            elif step == "wood":
                for y in (LEDGER, TALL):
                    s.cyl((cx, y - 0.06, cz), (cx, y + 0.06, cz), 0.075, "rope", sides=8, chamfer=0.0)   # lashings
    for y in (LEDGER, TALL):
        for a, b in (((-POST, y, -POST), (POST, y, -POST)), ((-POST, y, POST), (POST, y, POST)),
                     ((-POST, y, -POST), (-POST, y, POST)), ((POST, y, -POST), (POST, y, POST))):
            frame_box(s, a, b, "frame", 0.08)
    for a, b in (((-POST, 0.12, POST), (POST, 0.12, POST)), ((-POST, 0.12, -POST), (-POST, 0.12, POST)), ((POST, 0.12, -POST), (POST, 0.12, POST))):
        frame_box(s, a, b, "frame", 0.09)
    for x0, x1, z0, z1 in ((POST, POST, -POST, POST), (-POST, POST, POST, POST)):   # cross braces, +x and +z sides
        frame_box(s, (x0, 0.18, z0), (x1, LEDGER - 0.08, z1), "bark", 0.05)
        frame_box(s, (x0, LEDGER - 0.08, z0), (x1, 0.18, z1), "bark", 0.05)
    if corner_hinge is False:
        pass
    elif corner_hinge is None:
        frame_box(s, (-POST, hinge_y, -POST), (-POST, hinge_y, POST), "frame", 0.12)   # the bearing beam
        for z in (-0.12, 0.12):
            s.box((-POST + 0.02, hinge_y, z), (0.16, 0.2, 0.05), "iron_dark", chamfer=0.0)
    else:                                                  # two short beams from the corner's neighbours carry the pin
        hx, hy, hz = corner_hinge                          # an iron bracket from the corner post's top
        s.box((hx, hy, hz), (0.22, 0.26, 0.22), "iron_dark", chamfer=0.02)
        for a in ((-POST, hy, -0.4), (-0.4, hy, -POST)):
            frame_box(s, a, (hx, hy, hz), "frame", 0.12)
    if step == "plank":                                   # a plank walk on the +z side at the ledger
        s.box((0.0, LEDGER + 0.06, POST - 0.18), (2 * POST, 0.04, 0.34), "table", chamfer=0.006)
    if step == "iron":
        for z in (-POST, POST):
            frame_box(s, (-POST, TALL - 0.35, z), (POST, TALL - 0.35, z), "iron_dark", 0.04)


def chute(s):
    """Where the cut wood or ore falls and slides out: a trough from the foot of the resource to the -z edge, on a belt's
    line and height."""
    path = oak.straight(-HALF2, -0.25)
    side_beams(s, path, 1)
    s.box((0.0, TOP - 0.01, -0.62), (0.8, 0.02, 0.74), "table", chamfer=0.004)
    s.box((0.0, (TOP + 0.02) / 2, -0.25), (0.8, TOP + 0.02, 0.06), "frame", chamfer=0.01)   # the back stop


# ---------------------------------------------------------------- the axe

def swing_parts(sx, sy, depth, plus):
    """A tool hung at the origin whose striking end (depth past the handle's end, square to the handle) must sit on the
    point (sx, sy): returns the handle's end E, the handle's direction h and the striking direction m. plus: the strike
    turns the tool the plus way about z (else the minus way)."""
    m = (0.0, -1.0)
    for _ in range(30):
        ex, ey = sx - m[0] * depth, sy - m[1] * depth
        L = math.hypot(ex, ey)
        h = (ex / L, ey / L)
        m = (-h[1], h[0]) if plus else (h[1], -h[0])
    return (ex, ey), h, m


def axe_parts():
    """The axe hangs from the top corner: its edge's middle on the trunk at the cut height, swinging in the plus way."""
    return swing_parts(AXE_REACH - TRUNK_FACE, CUT_Y - AXE_HINGE[1], AXE_BLADE[1], True)


def build_axe(name):
    """The big axe, built about its hinge in its own frame (+x toward the trunk, it swings about its z), DOWN: a thick
    handle, a heavy iron head, a broad blade whose bright edge is in the trunk."""
    s = Shape(name)
    (ex, ey), h, m = axe_parts()
    s.cyl((0.0, 0.0, -0.16), (0.0, 0.0, 0.16), 0.09, "iron_dark", sides=8, chamfer=0.0)        # the hinge pin
    s.cyl((-h[0] * 0.15, -h[1] * 0.15, 0.0), (ex + h[0] * 0.12, ey + h[1] * 0.12, 0.0), 0.09, "frame", sides=8, chamfer=0.015)
    for k in (0.3, 0.6):                                   # iron bands on the handle
        bx, by = ex * k, ey * k
        s.cyl((bx - h[0] * 0.04, by - h[1] * 0.04, 0.0), (bx + h[0] * 0.04, by + h[1] * 0.04, 0.0), 0.1, "iron_dark", sides=8, chamfer=0.0)
    lo, hi = AXE_BLADE[0] / 2, AXE_BLADE[1]
    def at(a, b):                                          # a along the handle from E, b toward the edge
        return (ex + h[0] * a + m[0] * b, ey + h[1] * a + m[1] * b)
    s.prism([at(-0.22, -0.14), at(0.22, -0.14), at(0.22, 0.1), at(-0.22, 0.1)], -0.13, 0.13, "iron_dark")   # the eye
    s.prism([at(-0.22, 0.1), at(0.22, 0.1), at(lo, hi - 0.07), at(-lo, hi - 0.07)], -0.07, 0.07, "iron")       # the blade
    s.prism([at(-lo, hi - 0.07), at(lo, hi - 0.07), at(lo, hi), at(-lo, hi)], -0.04, 0.04, "silver")          # the edge
    s.prism([at(-0.16, -0.14), at(0.16, -0.14), at(0.11, -0.36), at(-0.11, -0.36)], -0.12, 0.12, "iron_dark")  # the poll
    return s


# ---------------------------------------------------------------- the crane and hook

def build_turn(name):
    s = Shape(name)
    s.cyl((0.0, -0.05, 0.0), (0.0, 0.05, 0.0), 0.09, "iron_dark", sides=8, chamfer=0.0)
    s.beam((-0.15, 0.0, 0.0), (ROPE_AT[0] + 0.04, ROPE_AT[1], 0.0), 0.07, "frame")
    s.box((-0.2, -0.02, 0.0), (0.14, 0.14, 0.14), "stone", chamfer=0.015)                       # counterweight
    for z in (-0.06, 0.06):
        s.box((REEL_AT[0], REEL_AT[1] + 0.04, z), (0.05, 0.1, 0.02), "iron_dark", chamfer=0.0)
    return s


def build_reel(name):
    s = Shape(name)
    s.cyl((0.0, 0.0, -0.05), (0.0, 0.0, 0.05), 0.05, "rope", sides=10, chamfer=0.0)
    for z in (-0.05, 0.05):
        s.cyl((0.0, 0.0, z - 0.008), (0.0, 0.0, z + 0.008), 0.075, "frame", sides=10, chamfer=0.0)
    s.beam((0.0, 0.0, 0.07), (0.0, 0.09, 0.07), 0.015, "iron_dark")                               # the crank
    return s


def build_rope(name):
    s = Shape(name)
    s.cyl((0.0, 0.0, 0.0), (0.0, -ROPE_LONG, 0.0), 0.012, "rope", sides=5, chamfer=0.0)
    return s


def build_hook(name):
    s = Shape(name)
    s.box((0.0, -0.03, 0.0), (0.05, 0.06, 0.05), "iron_dark", chamfer=0.0)
    s.beam((0.0, -0.06, 0.0), (0.0, -0.16, 0.0), 0.02, "iron")
    s.beam((0.0, -0.16, 0.0), (0.07, -0.13, 0.0), 0.02, "iron")
    s.beam((0.07, -0.13, 0.0), (0.08, -0.08, 0.0), 0.02, "iron")
    return s


def build_lumber_camp(name, step):
    frame = Shape(name + "_frame")
    scaffold(frame, step, AXE_HINGE[1], crane=True, corner_hinge=AXE_HINGE)
    chute(frame)
    shapes = [frame, build_axe(name + "_axe"), build_turn(name + "_turn"), build_reel(name + "_reel"), build_rope(name + "_rope"), build_hook(name + "_hook")]
    piv = {name + "_axe": AXE_HINGE, name + "_turn": TURN_AT, name + "_reel": REEL_AT, name + "_rope": ROPE_AT, name + "_hook": HOOK_AT}
    kids = {name + "_reel": name + "_turn", name + "_rope": name + "_turn", name + "_hook": name + "_turn"}
    for k in kids:                                         # a child's pivot is given in the world frame for assemble
        piv[k] = tuple(TURN_AT[i] + piv[k][i] for i in range(3))
    return shapes, piv, kids


# ---------------------------------------------------------------- the pick

def pick_parts():
    """The pick hangs from the -x top beam: its point on the middle of the SMALL rock's top (the lowest it ever reaches),
    smashing down the minus way; the bigger rocks stop it earlier on the same swing."""
    return swing_parts(-PICK_HINGE[0], ROCKS["_small"][1] - PICK_HINGE[1], PICK_SPIKE, False)


def build_pick(name):
    """The big pick, built about its hinge, its point on the top of the small rock: a long banded handle, a heavy iron
    head at its end, the point toward the rock and a back fluke."""
    s = Shape(name)
    (ex, ey), h, m = pick_parts()
    s.cyl((0.0, 0.0, -0.16), (0.0, 0.0, 0.16), 0.09, "iron_dark", sides=8, chamfer=0.0)
    s.cyl((-h[0] * 0.15, -h[1] * 0.15, 0.0), (ex + h[0] * 0.15, ey + h[1] * 0.15, 0.0), 0.085, "frame", sides=8, chamfer=0.015)
    for k in (0.35, 0.7):
        s.cyl((ex * k - h[0] * 0.04, ey * k - h[1] * 0.04, 0.0), (ex * k + h[0] * 0.04, ey * k + h[1] * 0.04, 0.0), 0.1, "iron_dark", sides=8, chamfer=0.0)
    def at(a, b):                                          # a along the handle from E, b toward the point
        return (ex + h[0] * a + m[0] * b, ey + h[1] * a + m[1] * b)
    P = PICK_SPIKE
    s.prism([at(-0.2, -0.2), at(0.2, -0.2), at(0.2, 0.2), at(-0.2, 0.2)], -0.17, 0.17, "iron_dark")
    s.prism([at(-0.17, 0.14), at(0.17, 0.14), at(0.04, P - 0.05), at(0.0, P), at(-0.04, P - 0.05)], -0.13, 0.13, "iron")
    s.prism([at(-0.09, P - 0.24), at(0.1, P - 0.24), at(0.0, P)], -0.14, 0.14, "silver")
    s.prism([at(-0.17, -0.14), at(0.17, -0.14), at(0.05, -0.6), at(-0.14, -0.62)], -0.11, 0.11, "iron")
    return s


def pick_hit(size):
    """Degrees about z where the pick's point first touches a rock of this size, coming down from PICK_UP (0 for the small
    rock, plus for the bigger ones, which stop it higher). The rock is taken as a half ellipse in x and y, as wide as its middle lump."""
    wide, tall, _ = ROCKS[size]
    a, b = wide * 0.42, tall
    (ex, ey), h, m = pick_parts()
    tx, ty = ex + m[0] * PICK_SPIKE, ey + m[1] * PICK_SPIKE
    for k in range(int(PICK_UP * 10), -900, -1):
        t = math.radians(k / 10)
        x = PICK_HINGE[0] + tx * math.cos(t) - ty * math.sin(t)
        y = PICK_HINGE[1] + tx * math.sin(t) + ty * math.cos(t)
        if y >= 0 and (x / a) ** 2 + (y / b) ** 2 <= 1.0:
            return round(k / 10 + 0.1, 1)
    return 0.0


def build_mine(name, step):
    frame = Shape(name + "_frame")
    scaffold(frame, step, PICK_HINGE[1])
    chute(frame)
    return [frame, build_pick(name + "_hammer")], {name + "_hammer": PICK_HINGE}, {}


PICK_DOWN = {k: pick_hit(k) for k in ROCKS}


# ---------------------------------------------------------------- the rocks and the tree sizes

def build_rock(name, size):
    """A big boulder of a few lumps, pale grey with near white veins (the tint shows the ore), its foot sunk a little."""
    wide, tall, depth = ROCKS[size]
    rng = random.Random(5)
    s = Shape(name)
    s.lump((0.0, tall * 0.42, 0.0), wide * 0.42, (1.0, tall / wide * 1.45, depth), "cut_stone", rng)
    s.lump((wide * 0.22, tall * 0.25, -wide * 0.12), wide * 0.27, (1.0, 0.9, 0.9), "cut_stone_dark", rng)
    s.lump((-wide * 0.25, tall * 0.2, wide * 0.1), wide * 0.24, (1.0, 0.85, 1.0), "cut_stone_dark", rng)
    for k in range(5):                                     # veins: small bright lumps on the surface
        a = 2 * math.pi * k / 5 + 0.4
        s.lump((math.cos(a) * wide * 0.3, tall * (0.35 + 0.1 * (k % 3)), math.sin(a) * wide * 0.3 * depth), wide * 0.07, (1.4, 0.6, 1.0), "petal_white", rng)
    return [s]


def sized_tree(file, size):
    """The tree in a smaller size: the same shapes, shorter and narrower about the foot, renamed, fresh cuts on the trunk."""
    f_h, f_w = TREE_SIZES[size]
    shapes = TREE_FILES[file]()
    out = []
    for sh in shapes:
        sh.v = [(x * f_w, y * f_h, z * f_w) for x, y, z in sh.v]
        sh.name = sh.name.replace(file, file + size, 1)
        out.append(sh)
    trunk = out[0]
    scale = (GAME_TREE.get(file, LEAFY_GAME)) / model_height(file)
    y = CUT_Y / scale
    for k, dy in enumerate((0.0, 0.07)):                   # pale cut wood where the axe has bitten
        trunk.prism([(-0.15 * f_w, y + dy - 0.05), (-0.05, y + dy), (-0.15 * f_w, y + dy + 0.05)], -0.07, 0.07, "cut")
    return out


_heights = {}


def model_height(file):
    if file not in _heights:
        _heights[file] = max(y for sh in TREE_FILES[file]() for _, y, _ in sh.v)
    return _heights[file]


TREE_KINDS = ("tree_leafy", "tree_leafy_b", "tree_leafy_c", "tree_conifer")


# ---------------------------------------------------------------- export

def settle(obs):
    """Parts that rest turned: the axe faces its corner's diagonal (kept in the file as the part's own rotation)."""
    for o in obs:
        if o.name.endswith("_axe"):
            o.rotation_euler[2] = math.radians(AXE_YAW)
    return obs


def export(root):
    for sub in ("gatherers", "trees", "rocks"):
        os.makedirs(os.path.join(root, sub), exist_ok=True)
    def out(sub, name, shapes, piv, kids):
        obs = settle(assemble(shapes, MAT, piv, kids))
        oak.export(os.path.join(root, sub, name + ".glb"), obs)
        print(name, "tris", tris(obs), "parts", " ".join(sorted(o.name for o in obs)))
        for o in obs:
            bpy.data.objects.remove(o)
    for step in STEPS:
        sfx = "" if step == "wood" else "_" + step
        for base, build in (("lumber_camp", build_lumber_camp), ("mine", build_mine)):
            shapes, piv, kids = build(base + sfx, step)
            out("gatherers", base + sfx, recolour(shapes, step), piv, kids)
    for file in TREE_KINDS:
        for size in TREE_SIZES:
            out("trees", file + size, sized_tree(file, size), {}, {})
    for size in ROCKS:
        out("rocks", "rock_node" + size, build_rock("rock_node" + size, size), {}, {})
    print("pick turn where it meets each rock size (degrees, plus is higher):", PICK_DOWN)
    print("axe hinge", AXE_HINGE, "up", AXE_UP, "handle end and blade", axe_parts())


# ---------------------------------------------------------------- the pictures

def place(shapes, piv, kids, at, step="wood", turn=None, scale=1.0):
    """Put a model's shapes at game point at; turn: {part name ending: (blender axis index, degrees)}."""
    count[0] += 1
    obs = settle(assemble(shapes, MAT, piv, kids))
    holder = bpy.data.objects.new("p%d" % count[0], None)
    bpy.context.scene.collection.objects.link(holder)
    holder.location = Vector(game_to_blender(at))
    holder.scale = (scale, scale, scale)
    for o in obs:
        base = o.name
        o.name = "p%d_%s" % (count[0], base)
        if o.data is not None:
            o.data.name = o.name
        for end, (axis, deg) in (turn or {}).items():
            if base.endswith(end):
                o.rotation_euler[axis] += math.radians(deg)
        if o.parent is None:
            o.parent = holder
    return obs


LEAF_MAT = {}


def tint_leaves(obs, colour=(0.3, 0.62, 0.22)):
    """The game tints the near white leaves green: the pictures do too."""
    m = LEAF_MAT.get(colour)
    if m is None:
        m = bpy.data.materials["oak"].copy()
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        mix = m.node_tree.nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[7].default_value = (*colour, 1.0)
        tex = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
        m.node_tree.links.new(tex.outputs["Color"], mix.inputs[6])
        m.node_tree.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        LEAF_MAT[colour] = m
    for o in obs:
        if o.data is not None and ("_clump_" in o.name or "_leaves" in o.name):
            o.data.materials[0] = m


def tree(file, size, x, z):
    shapes = TREE_FILES[file]() if size == "" else sized_tree(file, size)
    obs = place(shapes, {}, {}, (x, 0.0, z), scale=GAME_TREE.get(file, LEAFY_GAME) / model_height(file))
    tint_leaves(obs)
    return obs


def rock(size, x, z, colour):
    obs = place(build_rock("rock", size), {}, {}, (x, 0.0, z))
    tint_leaves(obs, colour)                               # the whole rock takes the node's tint
    for o in obs:
        if o.data is not None:
            o.data.materials[0] = LEAF_MAT[colour]
    return obs


def camp(step, x, z, up=False):
    s = "" if step == "wood" else "_" + step
    shapes, piv, kids = build_lumber_camp("lumber_camp" + s, step)
    return place(recolour(shapes, step), piv, kids, (x, 0.0, z), turn={"_axe": (1, AXE_UP)} if up else None)   # Blender y turns as the game z does here


def mine(step, x, z, up=False, size=""):
    s = "" if step == "wood" else "_" + step
    shapes, piv, kids = build_mine("mine" + s, step)
    deg = PICK_UP if up else PICK_DOWN[size]
    return place(recolour(shapes, step), piv, kids, (x, 0.0, z), turn={"_hammer": (1, deg)})


def belt_out(x, z, n=2):
    for k in range(n):
        place(build_straight("belt_straight"), {}, {}, (x, 0.0, z - 1.5 - k))


SIDES = (("south", 0.0), ("east", 90.0), ("north", 180.0), ("west", 270.0))
IRON = (0.48, 0.3, 0.2)


def shots(pics, which):
    ground(SUMMER)
    if "camp" in which:
        for pose, up in (("down", False), ("up", True)):
            tree("tree_leafy", "", 0.0, 0.0)
            camp("wood", 0.0, 0.0, up)
            tree("tree_leafy_b", "", 3.0, 2.5)
            tree("tree_conifer", "", -3.0, 3.0)
            belt_out(0.0, 0.0)
            thing("log", (0.0, TOP, -0.7))
            for side, yaw in SIDES:
                game_camera(game_to_blender((0.0, 1.4, 0.0)), 11.0, yaw)
                shoot(pics + "lumber_camp_%s_%s.png" % (pose, side))
            clear()
    if "mine" in which:
        for pose, up in (("down", False), ("up", True)):
            rock("", 0.0, 0.0, IRON)
            mine("wood", 0.0, 0.0, up)
            belt_out(0.0, 0.0)
            for side, yaw in SIDES:
                game_camera(game_to_blender((0.0, 1.1, 0.0)), 10.0, yaw)
                shoot(pics + "mine_%s_%s.png" % (pose, side))
            clear()
        for i, size in enumerate(ROCKS):                   # the pick down on each rock size
            x = -3.0 + 3.0 * i
            rock(size, x, 0.0, IRON)
            mine("wood", x, 0.0, size=size)
        game_camera(game_to_blender((0.0, 1.0, 0.0)), 15.0, 0.0)
        shoot(pics + "mine_pick_on_each_size.png")
        clear()
    if "game" in which:                                    # both at the game camera's own distances (CameraRig: 40 at the start)
        for pose, up in (("down", False), ("up", True)):
            tree("tree_leafy", "", -2.5, 0.0)
            camp("wood", -2.5, 0.0, up)
            belt_out(-2.5, 0.0, 3)
            rock("", 2.5, 0.0, IRON)
            mine("wood", 2.5, 0.0, up)
            belt_out(2.5, 0.0, 3)
            for k, (tx, tz, f) in enumerate(((-5.5, 2.5, "tree_leafy_b"), (-5.6, 4.2, "tree_leafy_c"), (-1.0, 3.2, "tree_conifer"), (0.2, 4.6, "tree_leafy"),
                                             (5.6, 3.0, "tree_conifer"), (-6.5, 0.8, "tree_leafy"))):
                tree(f, "", tx, tz)
            for dist in (30.0, 40.0):
                game_camera(game_to_blender((0.0, 1.0, 0.0)), dist, 0.0)
                shoot(pics + "game_%d_%s.png" % (dist, pose))
            clear()

        for i, file in enumerate(TREE_KINDS):
            for j, size in enumerate(("", "_mid", "_small")):
                tree(file, size, -4.5 + 3.0 * i + 0.9 * j - 0.9, 2.0)
        colours = {"quarry": (1.0, 1.0, 1.0), "iron": IRON, "coal": (0.25, 0.25, 0.28), "copper": (0.75, 0.45, 0.25), "silver": (0.8, 0.82, 0.86)}
        for i, (kind, colour) in enumerate(colours.items()):
            for j, size in enumerate(ROCKS):
                rock(size, -6.0 + 3.0 * i + 1.0 * (j - 1) * 1.0, -2.5 + 0.0 * j, colour)
        game_camera(game_to_blender((0.0, 1.0, 0.0)), 20.0, 0.0)
        shoot(pics + "sizes.png")
        clear()
    if "steps" in which:
        for i, step in enumerate(STEPS):
            x = -4.5 + 3.0 * i
            tree("tree_leafy", "", x, 2.0)
            camp(step, x, 2.0)
            rock("", x, -2.0, IRON)
            mine(step, x, -2.0)
            label(step, x + 0.9, -4.2)
        game_camera(game_to_blender((0.0, 1.0, 0.0)), 20.0, 0.0)
        shoot(pics + "steps.png")
        clear()


def thing(kind, at):
    x, y, z = at
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.07, depth=0.32, location=Vector(game_to_blender((x, y + 0.075, z))))
    o = bpy.context.object
    o.rotation_euler = (0.0, math.radians(90), 0.0)
    o.data.materials.append(item_material("log", C["bark"]))
    return o


if os.environ.get("GATHERERS_EXPORT"):
    export(os.environ["GATHERERS_EXPORT"])
_which = os.environ.get("GATHERERS_SHOTS", "game camp mine sizes steps").split()
if _which and _which != ["none"]:
    _pics = os.environ.get("GATHERERS_PICS", REPO + "/docs/playtest/2026-11-27-scaffolds") + "/"
    os.makedirs(_pics, exist_ok=True)
    shots(_pics, _which)
