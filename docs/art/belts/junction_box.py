"""The junction pieces as a raised box over an open passage (27 Nov, card FTT-409 junction-look). His words with his picture
docs/art/reference/his-mine-junction-reference-2026-11-27.png: "the junction should be more visible like this. I still want
the materials to pass seamlessly, no teleport, disappearing." A wooden box on four corner posts, its lid painted with the
direction arrows (red in, blue out, as in his picture), and under it the belt at belt height, open on all four sides so an
item is seen riding in, across and out.

Exec'd after build_belts.py (and build_belt_blocks.py for the gate and the filter): it replaces build_junction,
build_overflow, gate and filt with box versions. EVERY PART NAME AND JOINT WORLD USES STAYS AS IT WAS, so world needs no
change to draw them:
  belt_junction, belt_overflow (and their _plank, _stone, _iron copies): <file>_hub (now the box too), _arm_<n|e|s|w>,
    _arm_<side>_in / _out (treads), _arrow_<side>_in / _out (now on the lid's top, red in, blue out), _paddle (at
    BELT_PADDLE, under the box); the overflow's _plate (its gold arrow, now on the lid at the south edge).
  belt_gate: _frame, _tread, the boom's hinge empty _bar with _bar_shut / _bar_open (moved to the box's south mouth,
    swinging up in front of the lid), _lamp_shut / _lamp_open (on the lid's corner over the hinge).
  belt_filter: _frame, _tread, _chute_left / _chute_right, _arrow (now lying on the lid's top, turn it about y as before),
    _picture (an empty in front of a board standing on the lid's north edge, facing -z).
The passage: open from the band (0.24) to the box's lid (LID_LOW, 0.8) on every side between the corner posts (x and z
within +-POST_AT minus half a post): an item (at most 0.42 tall, 0.5 wide) rides through without touching anything.
"""
import math

POST_AT = 0.455          # the corner posts' middles, x and z
POST_W = 0.08
LID_LOW = 0.8            # the lid's underside: clear of an item riding (top 0.66)
LID_TOP = 0.9
# 29 Nov (his play, FTT-409 again): the arrows were big flat red and blue plates; his picture has small thin arrows gathered round
# the lid's middle, muted, and a dark passage under the lid. Muted colours from the shared palette (no new colour: every model
# shares one palette picture in the game).
ARROW_IN, ARROW_OUT = "rust", "pot_teal"
ARROW_AT = 0.2           # an arrow's middle from the lid's middle
ARROW_HEAD, ARROW_SHAFT = 0.095, 0.085   # head length (and width), shaft length


def box_over(s, gate_side=None):
    """The box: four corner posts from the ground with stone feet, knee braces under the lid in each side's plane (clear of
    the passage), the lid (a rim of beams and plank boards across, iron corner plates, a brass boss in the middle)."""
    for cx in (-1.0, 1.0):
        for cz in (-1.0, 1.0):
            x, z = cx * POST_AT, cz * POST_AT
            s.box((x, 0.04, z), (POST_W + 0.05, 0.08, POST_W + 0.05), "stone", chamfer=0.016)
            s.box((x, (0.08 + LID_LOW) / 2, z), (POST_W, LID_LOW - 0.08, POST_W), "frame", chamfer=0.016)
            s.box((x, 0.5, z), (POST_W + 0.014, 0.04, POST_W + 0.014), "iron_dark", chamfer=0.004)
            s.beam((x, LID_LOW - 0.16, z), (x - cx * 0.16, LID_LOW + 0.005, z), 0.04, "frame")          # braces, x side
            s.beam((x, LID_LOW - 0.16, z), (x, LID_LOW + 0.005, z - cz * 0.16), 0.04, "frame")          # z side
    h = POST_AT + POST_W / 2 + 0.01
    for sx in (-1.0, 1.0):                         # the lid's rim beams
        s.box((sx * (h - 0.04), LID_LOW + 0.035, 0.0), (0.08, 0.07, 2 * h), "table", chamfer=0.014)
        s.box((0.0, LID_LOW + 0.035, sx * (h - 0.04)), (2 * h, 0.07, 0.08), "table", chamfer=0.014)
    n = 6
    for k in range(n):                             # the boards across the top
        x = -h + 0.04 + (k + 0.5) * (2 * h - 0.08) / n
        s.box((x, LID_TOP - 0.015, 0.0), ((2 * h - 0.08) / n - 0.01, 0.03, 2 * h - 0.06), "cut" if k % 2 else "table", chamfer=0.006)     # both take the step's colours
    for cx in (-1.0, 1.0):
        for cz in (-1.0, 1.0):
            s.box((cx * (h - 0.05), LID_TOP + 0.002, cz * (h - 0.05)), (0.1, 0.008, 0.1), "iron_dark", chamfer=0.0)
            s.cyl((cx * (h - 0.05), LID_TOP, cz * (h - 0.05)), (cx * (h - 0.05), LID_TOP + 0.02, cz * (h - 0.05)), 0.015, "iron", sides=6, chamfer=0.0)
    s.cyl((0.0, LID_TOP - 0.005, 0.0), (0.0, LID_TOP + 0.012, 0.0), 0.035, "iron_dark", sides=10, chamfer=0.004)
    inner = POST_AT - POST_W / 2                   # the dark passage: a soot ceiling under the lid and a short dark skirt inside
    s.box((0.0, LID_LOW - 0.004, 0.0), (2 * inner, 0.008, 2 * inner), "coal", chamfer=0.0)
    for sx in (-1.0, 1.0):                         # top of the skirt 0.8, bottom 0.74: an item's top rides at 0.66
        s.box((sx * (inner - 0.006), LID_LOW - 0.03, 0.0), (0.012, 0.06, 2 * inner), "coal", chamfer=0.0)
        s.box((0.0, LID_LOW - 0.03, sx * (inner - 0.006)), (2 * inner, 0.06, 0.012), "coal", chamfer=0.0)


def lid_arrow(s, side, coming_in, y=LID_TOP + 0.004):
    """A small thin painted arrow near the lid's middle on a side's line: pointing in (rust) or out (teal), a head on a shaft."""
    dx, dz = JUNCTION_SIDES[side]
    sgn = -1.0 if coming_in else 1.0
    fx, fz = dx * sgn, dz * sgn
    colour = ARROW_IN if coming_in else ARROW_OUT
    total = ARROW_HEAD + ARROW_SHAFT
    bx, bz = dx * ARROW_AT - fx * total / 2, dz * ARROW_AT - fz * total / 2
    sx_, sz_ = bx + fx * ARROW_SHAFT / 2, bz + fz * ARROW_SHAFT / 2
    s.box((sx_, y + 0.004, sz_), (abs(fx) * ARROW_SHAFT + abs(fz) * 0.022, 0.008, abs(fz) * ARROW_SHAFT + abs(fx) * 0.022), colour, chamfer=0.0)
    hx, hz = bx + fx * (ARROW_SHAFT + ARROW_HEAD / 2), bz + fz * (ARROW_SHAFT + ARROW_HEAD / 2)
    oak.arrow_mark(s, hx, hz, fx, fz, ARROW_HEAD, ARROW_HEAD * 0.95, y, colour)


def build_junction(name):
    """The plank hub and the four arms as before (world shows the arms a belt meets), the box over the hub, the arrows on
    the lid, the paddle under it."""
    hub = Shape(name + "_hub")
    h = FORK / 2 + 0.06
    hub.box((0.0, (BEAM_LOW + TOP - 0.01) / 2, 0.0), (2 * h, TOP - 0.01 - BEAM_LOW, 2 * h), "peg", chamfer=0.01)
    for k in range(5):
        z = -h + (k + 0.5) * 2 * h / 5
        hub.box((0.0, TOP - 0.005, z), (2 * h - 0.04, 0.03, 2 * h / 5 - 0.02), "coal_light" if k % 2 else "coal", chamfer=0.006)   # 29 Nov: the dark passage of his picture
    box_over(hub)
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
            lid_arrow(mark, side, coming_in)
            shapes.append(mark)
    paddle = Shape(name + "_paddle")
    paddle.cyl((0.0, 0.0, 0.0), (0.0, 0.22, 0.0), 0.045, "frame", sides=8, chamfer=0.012)
    paddle.lathe((0.0, 0.22, 0.0), (0.0, 0.26, 0.0), [(0, 0.055), (1, 0.03)], "iron_dark", sides=8, smooth=False)
    paddle.box((0.0, 0.09, 0.12), (0.04, 0.14, 0.2), "table", chamfer=0.014)
    paddle.box((0.0, 0.09, 0.215), (0.05, 0.15, 0.02), "iron_dark", chamfer=0.0)
    shapes.append(paddle)
    return shapes


def build_overflow(name):
    shapes = build_junction(name)
    plate = Shape(name + "_plate")                  # the side it feeds first: a small brass plate and thin arrow by the lid's south edge
    y = LID_TOP + 0.006
    plate.box((0.0, y, -0.32), (0.14, 0.01, 0.12), "gold_rim", chamfer=0.003)
    oak.arrow_mark(plate, 0.0, -0.32, 0.0, -1.0, 0.09, 0.085, y + 0.006, "sand_ochre")
    shapes.append(plate)
    return shapes


def block_base(name):
    """A gate's or a filter's floor: the hub and the four arms' beams and beds (a belt may meet any side), the band along z
    (from north to south, the way out) as the block's one moving tread."""
    frame = Shape(name + "_frame")
    h = FORK / 2 + 0.06
    frame.box((0.0, (BEAM_LOW + TOP - 0.01) / 2, 0.0), (2 * h, TOP - 0.01 - BEAM_LOW, 2 * h), "peg", chamfer=0.01)
    for side, direction in JUNCTION_SIDES.items():
        side_beams(frame, oak.arm_path(direction, True), 1)
    for z in (-0.3, 0.3):
        frame.cyl((-0.5, 0.045, z), (0.5, 0.045, z), 0.052, "bark", sides=7, chamfer=0.0, cap_colour="cut")
    tread = deck_tread(name + "_tread", oak.straight(), 1)
    return frame, tread


def gate():
    """In on any side, out the south only. The boom across the south mouth: shut it stops the way out."""
    frame, tread = block_base(G)
    box_over(frame)
    for side in ("n", "e", "w"):
        lid_arrow(frame, side, True)
    lid_arrow(frame, "s", False)
    hinge = (-0.5, 0.6, -0.56)
    frame.box((hinge[0] - 0.02, 0.3, hinge[2]), (0.07, 0.6, 0.07), "frame", chamfer=0.012)       # the boom's post
    frame.box((0.56, 0.3, hinge[2]), (0.07, 0.56, 0.07), "frame", chamfer=0.012)                 # the rest post
    frame.box((0.56, 0.6, hinge[2]), (0.12, 0.05, 0.12), "peg", chamfer=0.01)
    frame.cyl((hinge[0] - 0.06, hinge[1], hinge[2]), (hinge[0] + 0.02, hinge[1], hinge[2]), 0.04, "iron_dark", sides=8, chamfer=0.0)
    frame.box((0.0, LID_LOW + 0.035, -0.53), (0.3, 0.08, 0.012), "plank", chamfer=0.0)          # a stop hand on the lid's front
    frame.box((0.0, LID_LOW + 0.035, -0.537), (0.12, 0.05, 0.004), "pot_red", chamfer=0.0)
    shut, opened = Shape(G + "_bar_shut"), Shape(G + "_bar_open")
    for s, col in ((shut, "pot_red"), (opened, "leaf")):     # built from the hinge along +x
        s.cyl((-0.02, 0.0, 0.0), (0.06, 0.0, 0.0), 0.06, "iron_dark", sides=8, chamfer=0.0)
        stripes(s, 0.04, 1.04, 0.0, 0.0, 0.07, (col, "petal_white"), n=6)
        s.box((1.06, 0.0, 0.0), (0.04, 0.09, 0.09), "iron_dark", chamfer=0.0)
    ls, lo = Shape(G + "_lamp_shut"), Shape(G + "_lamp_open")
    for s, col in ((ls, "pot_red"), (lo, "leaf")):
        s.lathe((0.0, 0.0, 0.0), (0.0, 0.06, 0.0), [(0, 0.07), (1, 0.07)], "iron_dark", sides=8, smooth=False)
        s.lathe((0.0, 0.06, 0.0), (0.0, 0.2, 0.0), [(0, 0.06), (0.6, 0.065), (1, 0.0)], col, sides=8, smooth=False)
    lamp = (-0.38, LID_TOP + 0.01, -0.38)
    shapes = [frame, tread, shut, opened, ls, lo]
    piv = {G + "_bar": hinge, G + "_bar_shut": hinge, G + "_bar_open": hinge, G + "_lamp_shut": lamp, G + "_lamp_open": lamp}
    ch = {G + "_bar_shut": G + "_bar", G + "_bar_open": G + "_bar"}
    return shapes, piv, ch, [G + "_bar"]


def filt():
    """The picked thing turns out at the yellow arrow (world turns it), everything else goes straight on to the south. The
    arrow lies on the lid; the picture of the picked thing stands on a board on the lid's north edge."""
    frame, tread = block_base(F)
    box_over(frame)
    for side in ("n", "e", "w"):
        lid_arrow(frame, side, True)
    lid_arrow(frame, "s", False)
    bz = 0.42
    for sx in (-1.0, 1.0):                          # the board's two legs on the lid
        frame.box((sx * 0.22, LID_TOP + 0.2, bz), (0.04, 0.4, 0.04), "frame", chamfer=0.008)
    frame.box((0.0, LID_TOP + 0.24, bz), (0.42, 0.3, 0.03), "plank", chamfer=0.006)
    for y in (LID_TOP + 0.09, LID_TOP + 0.39):
        frame.box((0.0, y, bz - 0.015), (0.46, 0.035, 0.03), "frame", chamfer=0.0)
    for sx in (-1.0, 1.0):                          # a yellow funnel lip where the picked thing turns off
        frame.box((sx * 0.45, BT + 0.06, 0.0), (0.03, 0.04, 0.42), "gold", chamfer=0.0)
    arrow = Shape(F + "_arrow")                     # a yellow arrow on a small plate, pointing +z; world turns it about y
    arrow.box((0.0, 0.0, 0.0), (0.16, 0.012, 0.16), "gold_rim", chamfer=0.003)     # 29 Nov: small and muted, as the lid's arrows
    oak.arrow_mark(arrow, 0.0, 0.0, 0.0, 1.0, 0.12, 0.1, 0.007, "sand_ochre")
    shapes = [frame, tread, chute(F + "_chute_left", -1.0), chute(F + "_chute_right", 1.0), arrow]
    piv = {F + "_arrow": (0.0, LID_TOP + 0.03, -0.05), F + "_picture": (0.0, LID_TOP + 0.24, bz - 0.03),
           F + "_chute_left": (0.0, 0.0, 0.0), F + "_chute_right": (0.0, 0.0, 0.0)}
    return shapes, piv, {}, [F + "_picture"]


BLOCKS[G], BLOCKS[F] = gate, filt
