"""The three belt blocks drawn so the model explains the block (Yassine, 18 Nov). Each stands on one belt tile with the belt
running through it along +z (the way items go), its tread the belts' own moving band.

belt_gate.glb: a small gatehouse over the belt: two posts, a lintel, and a striped boom hinged on the left post.
- belt_gate_bar (empty, the hinge at x -0.45, y 0.62): world swings it up about z (75 degrees) when open
- belt_gate_bar_shut (red and white stripes) and belt_gate_bar_open (green and white): world shows one
- belt_gate_lamp_shut (red) and belt_gate_lamp_open (green) on the hinge post's top: world shows one

belt_filter.glb: the belt with a chute on each side and a sign frame on a post.
- belt_filter_chute_left / _right: a short slide down off the belt to that side; world shows the one on the arrow's side
- belt_filter_arrow (at the middle, pointing +z): world turns it to the chosen side, as today
- belt_filter_picture (empty, the middle of the sign frame at the far end, facing -z): world puts the chosen item's picture there

watcher.glb: a short post beside the tile with a lantern eye leaning out over the tile it watches (+z).
- watcher_lamp (empty, the lantern), watcher_lamp_on (lit) and watcher_lamp_off (dark): world shows one

Run in Blender after build_wood_set.py (NO_BUILD = True).
"""
import math
import os

BT = oak.TOP


def belt_bed(name):
    """The straight belt piece under a block: its frame and its moving tread, renamed for the block. The plank deck of
    docs/art/belts/build_belts.py when that is loaded (round 2, 18 Nov), else content's oak straight."""
    frame, tr = build_straight(name) if "deck_tread" in globals() else oak.build_straight(name)
    return [frame, tr]


def stripes(s, x0, x1, y, z, thick, colours, n=6):
    w = (x1 - x0) / n
    for k in range(n):
        s.box((x0 + w * (k + 0.5), y, z), (w + 0.002, thick, thick), colours[k % 2], chamfer=0.0)


# ---------------------------------------------------------------- the gate

G = "belt_gate"
G_HINGE = (-0.45, 0.62, 0.0)


def gate():
    frame, tread = belt_bed(G)
    for sx in (-1.0, 1.0):          # two posts outside the rails, on stone footings, and the lintel over the belt
        frame.box((sx * 0.56, 0.06, 0.0), (0.2, 0.12, 0.24), "stone", chamfer=0.02)
        frame.box((sx * 0.56, 0.52, 0.0), (0.12, 0.84, 0.14), "frame", chamfer=0.015)
        frame.beam((sx * 0.56, 0.12, -0.24), (sx * 0.56, 0.5, -0.06), 0.045, "frame")
        frame.beam((sx * 0.56, 0.12, 0.24), (sx * 0.56, 0.5, 0.06), 0.045, "frame")
    frame.box((0.0, 0.98, 0.0), (1.32, 0.12, 0.18), "table", chamfer=0.015)
    frame.box((0.0, 1.06, 0.0), (1.2, 0.05, 0.22), "peg", chamfer=0.01)
    for sx in (-1.0, 1.0):
        lash(frame, (sx * 0.56, 0.92, 0.0), 0.09, 0.05)
    frame.box((0.56, 0.62, 0.0), (0.16, 0.08, 0.16), "peg", chamfer=0.01)        # the rest the boom drops onto
    frame.cyl((-0.5, G_HINGE[1], 0.0), (-0.62, G_HINGE[1], 0.0), 0.04, "iron_dark", sides=8, chamfer=0.0)
    # a painted board on the lintel's front: a stop hand
    frame.box((0.0, 0.98, -0.1), (0.3, 0.1, 0.01), "plank", chamfer=0.0)
    frame.box((0.0, 0.98, -0.106), (0.12, 0.07, 0.004), "pot_red", chamfer=0.0)
    shut, opened = Shape(G + "_bar_shut"), Shape(G + "_bar_open")
    for s, col in ((shut, "pot_red"), (opened, "leaf")):     # built from the hinge along +x
        s.cyl((-0.02, 0.0, 0.0), (0.06, 0.0, 0.0), 0.06, "iron_dark", sides=8, chamfer=0.0)
        stripes(s, 0.04, 1.02, 0.0, 0.0, 0.07, (col, "petal_white"), n=6)
        s.box((1.04, 0.0, 0.0), (0.04, 0.09, 0.09), "iron_dark", chamfer=0.0)
    ls, lo = Shape(G + "_lamp_shut"), Shape(G + "_lamp_open")
    for s, col in ((ls, "pot_red"), (lo, "leaf")):
        s.lathe((0.0, 0.0, 0.0), (0.0, 0.06, 0.0), [(0, 0.07), (1, 0.07)], "iron_dark", sides=8, smooth=False)
        s.lathe((0.0, 0.06, 0.0), (0.0, 0.2, 0.0), [(0, 0.06), (0.6, 0.065), (1, 0.0)], col, sides=8, smooth=False)
    shapes = [frame, tread, shut, opened, ls, lo]
    piv = {G + "_bar": G_HINGE, G + "_bar_shut": G_HINGE, G + "_bar_open": G_HINGE, G + "_lamp_shut": (-0.56, 1.085, 0.0),
           G + "_lamp_open": (-0.56, 1.085, 0.0)}
    ch = {G + "_bar_shut": G + "_bar", G + "_bar_open": G + "_bar"}
    return shapes, piv, ch, [G + "_bar"]


# ---------------------------------------------------------------- the filter

F = "belt_filter"


def chute(name, side):
    """A short slide off the belt's side (+x when side is 1), boards and low walls, sloping down to the ground."""
    c = Shape(name)
    x0, x1 = side * 0.46, side * 0.95
    a, b = BT, 0.08                 # the slide's top at the tread, its foot near the ground
    w = 0.4
    for k in range(4):              # the slide's boards, stepping down
        u0, u1 = k / 4, (k + 1) / 4
        xm = x0 + (x1 - x0) * (u0 + u1) / 2
        y = a + (b - a) * (u0 + u1) / 2
        c.box((xm, y - 0.02, 0.0), (abs(x1 - x0) / 4 + 0.01, 0.04, w), "table" if k % 2 else "plank", chamfer=0.006)
    for sz in (-1.0, 1.0):          # its low walls
        c.beam((x0, a + 0.06, sz * (w / 2 + 0.02)), (x1, b + 0.06, sz * (w / 2 + 0.02)), 0.04, "frame")
    c.cyl((x1, 0.0, -0.2), (x1, b, -0.2), 0.03, "frame", sides=5, chamfer=0.0)
    c.cyl((x1, 0.0, 0.2), (x1, b, 0.2), 0.03, "frame", sides=5, chamfer=0.0)
    return c


def filt():
    frame, tread = belt_bed(F)
    # the sign: a post at the far left corner (+z), an arm over the belt, a framed board hanging from it facing the camera (-z), behind the arrow
    frame.box((-0.52, 0.06, 0.42), (0.18, 0.12, 0.18), "stone", chamfer=0.02)
    frame.box((-0.52, 0.86, 0.42), (0.09, 1.52, 0.09), "frame", chamfer=0.01)
    frame.beam((-0.52, 1.52, 0.42), (0.0, 1.52, 0.42), 0.06, "frame")
    frame.beam((-0.52, 1.32, 0.42), (-0.3, 1.52, 0.42), 0.04, "frame")
    for sx in (-1.0, 1.0):
        frame.cyl((sx * 0.18, 1.52, 0.42), (sx * 0.2, 1.43, 0.42), 0.008, "rope", sides=4, chamfer=0.0)
    frame.box((0.0, 1.24, 0.42), (0.44, 0.38, 0.03), "plank", chamfer=0.006)       # the board, high, clear of the belt
    for y in (1.05, 1.43):
        frame.box((0.0, y, 0.405), (0.48, 0.04, 0.03), "frame", chamfer=0.0)
    for sx in (-1.0, 1.0):
        frame.box((sx * 0.22, 1.24, 0.405), (0.04, 0.42, 0.03), "frame", chamfer=0.0)
    # a yellow funnel lip on the tread's two sides, where the chosen item turns off
    for sx in (-1.0, 1.0):
        frame.box((sx * 0.45, BT + 0.06, 0.0), (0.03, 0.04, 0.42), "gold", chamfer=0.0)
    arrow = Shape(F + "_arrow")     # a painted yellow arrow on a small plate over the middle, pointing +z
    arrow.box((0.0, 0.0, 0.0), (0.34, 0.02, 0.34), "gold_rim", chamfer=0.004)
    oak.arrow_mark(arrow, 0.0, 0.0, 0.0, 1.0, 0.3, 0.26, 0.011, "gold")
    shapes = [frame, tread, chute(F + "_chute_left", -1.0), chute(F + "_chute_right", 1.0), arrow]
    piv = {F + "_arrow": (0.0, BT + 0.4, 0.0), F + "_picture": (0.0, 1.24, 0.39), F + "_chute_left": (0.0, 0.0, 0.0),
           F + "_chute_right": (0.0, 0.0, 0.0)}
    return shapes, piv, {}, [F + "_picture"]


# ---------------------------------------------------------------- the watcher

WA = "watcher"
WA_LAMP = (0.0, 0.88, -0.08)


def watcher():
    t = Shape(WA + "_frame")        # its own tile: a stone base, a post, a bracket leaning out toward +z
    t.box((0.0, 0.08, -0.25), (0.42, 0.16, 0.42), "stone", chamfer=0.03)
    t.box((0.0, 0.18, -0.25), (0.34, 0.06, 0.34), "stone_dark", chamfer=0.02)
    t.cyl((0.0, 0.2, -0.25), (0.0, 1.1, -0.25), 0.06, "frame", sides=7, chamfer=0.0)
    t.beam((0.0, 0.62, -0.25), (0.0, 0.88, -0.08), 0.04, "frame")
    t.beam((0.0, 1.06, -0.25), (0.0, 1.06, -0.08), 0.045, "frame")
    t.lathe((0.0, 1.1, -0.25), (0.0, 1.18, -0.25), [(0, 0.08), (1, 0.0)], "peg", sides=7, smooth=False)
    lash(t, (0.0, 0.9, -0.25), 0.08, 0.05)
    # the lantern's iron housing hanging under the bracket, a short brow over its front: it looks at +z
    t.cyl((0.0, 1.06, -0.08), (0.0, 1.03, -0.08), 0.01, "iron_dark", sides=4, chamfer=0.0)
    t.box((0.0, 1.02, -0.08), (0.3, 0.035, 0.3), "iron_dark", chamfer=0.0)
    t.box((0.0, 0.74, -0.08), (0.3, 0.035, 0.3), "iron_dark", chamfer=0.0)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            t.box((sx * 0.135, 0.88, -0.08 + sz * 0.135), (0.035, 0.26, 0.035), "iron_dark", chamfer=0.0)
    t.lathe((0.0, 1.04, -0.08), (0.0, 1.14, -0.08), [(0, 0.16), (1, 0.03)], "iron_dark", sides=4, smooth=False, angle=math.pi / 4)
    t.prism([(-0.15, 1.04), (0.15, 1.04), (0.13, 1.0), (-0.13, 1.0)], 0.07, 0.13, "iron_dark")   # a short brow over the eye
    on, off = Shape(WA + "_lamp_on"), Shape(WA + "_lamp_off")
    for s, glass, pupil in ((on, "flame_light", "flame"), (off, "coal_light", "coal")):
        s.box((0.0, 0.0, 0.0), (0.28, 0.25, 0.28), glass, chamfer=0.0)
        s.lathe((0.0, 0.0, 0.11), (0.0, 0.0, 0.14), [(0, 0.07), (1, 0.07)], pupil, sides=8, smooth=False)   # the eye's pupil on the front
    shapes = [t, on, off]
    piv = {WA + "_lamp": WA_LAMP, WA + "_lamp_on": WA_LAMP, WA + "_lamp_off": WA_LAMP}
    ch = {WA + "_lamp_on": WA + "_lamp", WA + "_lamp_off": WA + "_lamp"}
    return shapes, piv, ch, [WA + "_lamp"]


BLOCKS = {G: gate, F: filt, WA: watcher}


def build_block(kind, export_dir=None):
    shapes, piv, ch, empties = BLOCKS[kind]()
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    if export_dir:
        oak.export(os.path.join(export_dir, kind + ".glb"), obs)
    print(kind, "tris", tris(obs))
    return obs, piv, ch
