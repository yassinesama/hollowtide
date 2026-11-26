#!/usr/bin/env python3
"""Sketches for card FTT-282 (gather-machines): gatherers and refiners as machines, no workers walking.

Second round, after his picks of 26 Nov: the lumber machine fishes trees, the mine is the nodding pick, the
sawmill and the mason are 2 by 1 tiles with the belt running through them, the combiner becomes a fletcher
(an arrow maker) that shows which arrow it makes.

Writes moving drawings (SVG, they play when opened in a browser), one still picture of each
(PNG, for the board) and one page that shows them all. Run:

    python3 docs/design/gather_machines.py

Design proposals only: nothing here is read by the game.
"""
import math
import os
import subprocess
import sys

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "gather-machines")
W, H, GROUND = 1000, 600, 440
INK, TEXT, GOLD, PANEL = "#16181a", "#f4efe6", "#f2c14e", "#14181b"
SKY, HILL, GRASS, GRASS_D = "#24333d", "#2c4038", "#3f5d36", "#2b4226"
WOOD, WOOD_D, WOOD_L = "#b07a45", "#74492a", "#d9b382"
IRON, IRON_L, STONE, STONE_D = "#66727e", "#9aa7b3", "#8f918b", "#6c6e69"
ROPE, LEAF, LEAF_D, BELT = "#e0c890", "#4a9a43", "#357a33", "#3a3f45"
PLATE, BRASS, COPPER = "#20262b", "#d6a53a", "#c9792b"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


# ---- small shapes -------------------------------------------------------------------------

def n(v):
    return f"{v:.1f}".rstrip("0").rstrip(".")


def box(x, y, w, h, fill, rx=4, sw=3):
    return f'<rect x="{n(x)}" y="{n(y)}" width="{n(w)}" height="{n(h)}" rx="{rx}" fill="{fill}" stroke="{INK}" stroke-width="{sw}"/>'


def line(x1, y1, x2, y2, color=INK, w=3, dash=None, extra=""):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    return (f'<line x1="{n(x1)}" y1="{n(y1)}" x2="{n(x2)}" y2="{n(y2)}" stroke="{color}" stroke-width="{w}" '
            f'stroke-linecap="round"{d}>{extra}</line>')


def circ(cx, cy, r, fill, sw=3, extra=""):
    return f'<circle cx="{n(cx)}" cy="{n(cy)}" r="{n(r)}" fill="{fill}" stroke="{INK}" stroke-width="{sw}">{extra}</circle>'


def poly(points, fill, sw=3):
    pts = " ".join(f"{n(x)},{n(y)}" for x, y in points)
    return f'<polygon points="{pts}" fill="{fill}" stroke="{INK}" stroke-width="{sw}" stroke-linejoin="round"/>'


def text(x, y, s, size=20, fill=TEXT, anchor="start", bold=False):
    b = ' font-weight="bold"' if bold else ""
    return f'<text x="{n(x)}" y="{n(y)}" font-size="{size}" fill="{fill}" text-anchor="{anchor}"{b}>{s}</text>'


def badge(x, y, number):
    return circ(x, y, 15, GOLD, 2) + text(x, y + 7, str(number), 20, INK, "middle", True)


def at(x, y, inner):
    return f'<g transform="translate({n(x)},{n(y)})">{inner}</g>'


def tree_shape(s=1.0):
    """A tree with its foot at 0,0."""
    return (box(-9 * s, -58 * s, 18 * s, 58 * s, WOOD_D, 2) + circ(-24 * s, -66 * s, 25 * s, LEAF_D)
            + circ(24 * s, -66 * s, 25 * s, LEAF_D) + circ(0, -84 * s, 32 * s, LEAF))


def stump(x, y):
    return (box(x - 11, y - 16, 22, 16, WOOD_D, 2)
            + f'<ellipse cx="{n(x)}" cy="{n(y - 16)}" rx="11" ry="4" fill="{WOOD_L}" stroke="{INK}" stroke-width="2"/>')


def log_shape(length=40):
    return (box(-length / 2, -8, length, 16, WOOD, 8)
            + f'<ellipse cx="{n(length / 2 - 3)}" cy="0" rx="4" ry="7" fill="{WOOD_L}" stroke="{INK}" stroke-width="2"/>')


def chunk_shape(color=STONE, r=10):
    return poly([(-r, 2), (-r * 0.4, -r), (r * 0.7, -r * 0.7), (r, r * 0.3), (r * 0.2, r), (-r * 0.7, r * 0.8)], color, 2)


# ---- motion: every moving part is a loop of keys (time 0..1, numbers) ------------------------

def lerp(p, q, f):
    return tuple(a + (b - a) * f for a, b in zip(p, q))


def phase(keys, shift):
    """The same loop, started `shift` of a turn later, so a still picture shows a telling moment."""
    if not shift:
        return keys
    start = None
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t0 <= shift <= t1:
            start = v0 if t1 == t0 else lerp(v0, v1, (shift - t0) / (t1 - t0))
            break
    out = [(0.0, start)]
    out += [(t - shift, v) for t, v in keys if t > shift]
    out += [(t + 1 - shift, v) for t, v in keys[1:] if t < shift]
    out.append((1.0, start))
    return out


def times(keys):
    return ";".join(f"{t:.4f}" for t, _ in keys)


def move(keys, dur, inner, shift=0.0):
    """A group that travels through (x, y) keys."""
    k = phase(keys, shift)
    vals = ";".join(f"{n(v[0])},{n(v[1])}" for _, v in k)
    return (f'<g transform="translate({n(k[0][1][0])},{n(k[0][1][1])})"><animateTransform attributeName="transform" '
            f'type="translate" values="{vals}" keyTimes="{times(k)}" dur="{dur}s" repeatCount="indefinite"/>{inner}</g>')


def turn(keys, dur, inner, shift=0.0):
    """A group that turns about its own origin through (angle,) keys."""
    k = phase(keys, shift)
    vals = ";".join(n(v[0]) for _, v in k)
    return (f'<g transform="rotate({n(k[0][1][0])})"><animateTransform attributeName="transform" type="rotate" '
            f'values="{vals}" keyTimes="{times(k)}" dur="{dur}s" repeatCount="indefinite"/>{inner}</g>')


def number(attr, keys, dur, shift=0.0):
    """One number that changes: returns its first value and the tag that animates it."""
    k = phase(keys, shift)
    vals = ";".join(n(v[0]) for _, v in k)
    return k[0][1][0], f'<animate attributeName="{attr}" values="{vals}" keyTimes="{times(k)}" dur="{dur}s" repeatCount="indefinite"/>'


def fade(keys, dur, inner, shift=0.0):
    first, tag = number("opacity", keys, dur, shift)
    return f'<g opacity="{n(first)}">{tag}{inner}</g>'


def rope_to(x1, y1, keys, dur, shift=0.0, color=ROPE, w=4):
    """A rope from a fixed point to a point that travels through (x, y) keys."""
    x0, ax = number("x2", [(t, (v[0],)) for t, v in keys], dur, shift)
    y0, ay = number("y2", [(t, (v[1],)) for t, v in keys], dur, shift)
    return line(x1, y1, x0, y0, color, w, extra=ax + ay)


def gear(cx, cy, r, teeth, fill, secs, hole=PLATE):
    """A wheel that turns once in `secs` seconds (a negative number turns it the other way).

    Drawn like a watch wheel: cut out, with spokes, on the colour `hole` behind it. hole=None gives a full disc."""
    pts = []
    for i in range(teeth):
        base, step = 2 * math.pi * i / teeth, 2 * math.pi / teeth
        for frac, rad in ((0.0, r * 0.82), (0.2, r), (0.5, r), (0.7, r * 0.82)):
            pts.append((rad * math.cos(base + frac * step), rad * math.sin(base + frac * step)))
    body = poly(pts, fill)
    if hole and r >= 16:
        body += circ(0, 0, r * 0.62, hole, 2)
        for deg in (0, 60, 120):
            dx, dy = r * 0.62 * math.cos(math.radians(deg)), r * 0.62 * math.sin(math.radians(deg))
            body += line(-dx, -dy, dx, dy, fill, max(3, r * 0.15))
        body += circ(0, 0, r * 0.24, fill, 2)
    body += circ(0, 0, max(2.5, r * 0.09), INK, 0)
    keys = [(0, (0,)), (1, (360,))] if secs > 0 else [(0, (360,)), (1, (0,))]
    return at(cx, cy, turn(keys, abs(secs), body))


def balance(cx, cy, r, secs=0.8):
    """The little wheel of a watch that swings back and forth."""
    body = (f'<circle r="{n(r)}" fill="none" stroke="{BRASS}" stroke-width="4"/>' + line(-r, 0, r, 0, BRASS, 3)
            + circ(0, 0, 3, INK, 0))
    return at(cx, cy, turn([(0, (-110,)), (0.5, (110,)), (1, (-110,))], secs, body))


def plate(x, y, w, h):
    """The open face of a machine: a dark plate framed in brass, so the wheels read from far."""
    out = f'<rect x="{n(x)}" y="{n(y)}" width="{n(w)}" height="{n(h)}" rx="10" fill="{PLATE}" stroke="{BRASS}" stroke-width="6"/>'
    for px, py in ((x + 11, y + 11), (x + w - 11, y + 11), (x + 11, y + h - 11), (x + w - 11, y + h - 11)):
        out += circ(px, py, 3.5, BRASS, 1)
    return out


def train(x, y):
    """Three wheels that mesh and a balance wheel, the heart every machine shows. x, y: centre of the big wheel."""
    return (gear(x, y, 38, 12, BRASS, 4) + gear(x + 57, y, 25, 8, IRON_L, -2.67) + gear(x + 92, y - 20, 19, 6, COPPER, 2)
            + balance(x + 94, y + 22, 13))


def belt(x, y, w, item, secs=4.0, count=3, to_left=True):
    """A belt with its top at y, carrying `item` along."""
    out = box(x, y, w, 16, BELT, 3)
    for i in range(int((w - 20) // 28) + 1):
        out += circ(x + 10 + i * 28, y + 8, 5, IRON_L, 2)
    a, b = (x + w - 20, y - 9), (x + 20, y - 9)
    if not to_left:
        a, b = b, a
    for i in range(count):
        out += move([(0, a), (0.999, b), (1, a)], secs, item, shift=i / count)
    return out


def curve(p0, p1, p2, t0, t1, steps=8):
    """Keys along a bent path from p0 to p2 (p1 pulls the bend), between times t0 and t1."""
    keys = []
    for i in range(steps + 1):
        f = i / steps
        x = (1 - f) ** 2 * p0[0] + 2 * (1 - f) * f * p1[0] + f * f * p2[0]
        y = (1 - f) ** 2 * p0[1] + 2 * (1 - f) * f * p1[1] + f * f * p2[1]
        keys.append((t0 + (t1 - t0) * f, (x, y)))
    return keys


def frame(title, steps, body, chip=None, top_view=False):
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" '
         f'font-family="Helvetica, Arial, sans-serif">']
    if top_view:
        s.append(f'<rect width="{W}" height="{H}" fill="{GRASS}"/>')
    else:
        s.append(f'<rect width="{W}" height="{H}" fill="{SKY}"/>')
        s.append(f'<path d="M0,{GROUND - 60} Q250,{GROUND - 130} 500,{GROUND - 70} T1000,{GROUND - 90} V{H} H0 Z" fill="{HILL}"/>')
        s.append(f'<rect y="{GROUND}" width="{W}" height="{H - GROUND}" fill="{GRASS}"/>')
        s.append(line(0, GROUND, W, GROUND, GRASS_D, 4))
    s.append(body)
    s.append(f'<rect width="{W}" height="54" fill="{PANEL}"/>')
    s.append(text(24, 37, title, 28, GOLD, bold=True))
    if chip:
        s.append(f'<rect x="806" y="11" width="170" height="32" rx="16" fill="{GOLD}"/>')
        s.append(text(891, 34, chip, 20, INK, "middle", True))
    s.append(f'<rect y="{H - 112}" width="{W}" height="112" fill="{PANEL}"/>')
    for i, step in enumerate(steps):
        s.append(badge(34, H - 92 + i * 34, i + 1))
        s.append(text(62, H - 85 + i * 34, step, 20))
    s.append("</svg>")
    return "\n".join(s)


def machine_base(x, w, h=90):
    """The open body every machine stands on: its wheels show, on two field stones."""
    stones = box(x + 14, GROUND - 10, 44, 12, STONE_D, 3) + box(x + w - 58, GROUND - 10, 44, 12, STONE_D, 3)
    return stones + plate(x, GROUND - h - 8, w, h) + train(x + 48, GROUND - 8 - h / 2)


# ---- the lumber machine: it fishes trees ----------------------------------------------------

def lumber_machine():
    dur, tip = 6.0, (372, 112)
    hook = [(0, (620, 150)), (0.12, (495, 314)), (0.64, (495, 314)), (0.80, (745, 336)), (0.86, (745, 336)), (1, (620, 150))]
    seen = [(0, (1,)), (0.5, (1,)), (0.62, (0,)), (0.80, (0,)), (0.82, (1,)), (1, (1,))]
    sway = [(0, (-6,)), (0.5, (6,)), (1, (-6,))]
    hanging = turn(sway, 0.9, at(0, 104, tree_shape(0.9))) + circ(0, 0, 6, IRON_L, 2)
    chop = [(0, (-55,)), (0.45, (-55,)), (0.6, (20,)), (0.75, (20,)), (1, (-55,))]
    arm = line(0, 0, 95, 0, WOOD_D, 9) + poly([(81, -8), (113, -18), (119, 24), (87, 10)], IRON_L) + circ(0, 0, 7, IRON)
    rod = f'M300,{GROUND - 98} Q296,190 {tip[0]},{tip[1]}'
    b = [at(800, GROUND, tree_shape(1.0)), at(885, GROUND, tree_shape(1.15)), at(950, GROUND, tree_shape(0.9)), stump(712, GROUND)]
    b.append(belt(20, GROUND - 16, 200, log_shape(34)))
    b.append(f'<path d="{rod}" fill="none" stroke="{INK}" stroke-width="14" stroke-linecap="round"/>')
    b.append(f'<path d="{rod}" fill="none" stroke="{WOOD_D}" stroke-width="8" stroke-linecap="round"/>')
    b.append(machine_base(210, 220))
    b.append(gear(402, GROUND - 53, 22, 8, BRASS, 1.5))                          # the reel
    b.append(gear(300, 300, 16, 6, BRASS, -1.5, SKY))                            # the crank on the rod
    b.append(box(424, GROUND - 136, 12, 40, WOOD_D))                            # the post the axe hangs on
    b.append(box(468, GROUND - 22, 56, 22, WOOD_D))                             # the chopping block
    b.append(rope_to(tip[0], tip[1], hook, dur, w=3))
    b.append(circ(tip[0], tip[1], 7, IRON_L, 2))
    b.append(move(hook, dur, fade(seen, dur, hanging)))
    b.append(at(430, GROUND - 124, turn(chop, 1.0, arm)))
    b.append(badge(760, 268, 1) + badge(668, 120, 2) + badge(566, 300, 3))
    return frame("Lumber machine: it fishes trees", [
        "It casts a line like a fishing rod and hooks a tree, anywhere in its circle.",
        "It reels the tree in through the air, over walls and towers.",
        "The axe eats it: one chop, one log. Tree finished: it casts again.",
    ], "".join(b), chip="your pick")


# ---- the mine machine: the nodding pick, one hit for one rock --------------------------------

def mine_machine():
    dur, shift = 6.0, 0.5
    nod = [(0, (13,)), (0.1, (13,)), (0.94, (-16,)), (1, (13,))]
    tail = [(0, (294, 181)), (0.1, (294, 181)), (0.94, (294, 256)), (1, (294, 181))]
    chip = [(0, (600, 338)), (0.12, (680, 290)), (0.25, (748, 420)), (0.99, (748, 420)), (1, (600, 338))]
    chip_seen = [(0, (1,)), (0.25, (1,)), (0.27, (0,)), (0.99, (0,)), (1, (1,))]
    beam = (line(-150, 0, 170, 0, WOOD, 14) + box(-172, -6, 44, 44, STONE)
            + poly([(158, -12), (186, -8), (180, 78), (170, 84), (164, 8)], IRON_L) + circ(0, 0, 9, IRON))
    b = [belt(735, GROUND - 16, 240, chunk_shape(STONE, 11), secs=18, count=3, to_left=False)]
    b.append(poly([(500, 440), (530, 385), (570, 345), (610, 340), (660, 372), (700, 440)], STONE))
    b.append(circ(545, 410, 6, COPPER, 2) + circ(655, 412, 5, "#b9c3cc", 2))
    b.append(rope_to(294, 356, tail, dur, shift))
    b.append(plate(196, 340, 150, 100))
    b.append(gear(294, 392, 40, 12, BRASS, dur) + gear(236, 392, 22, 6, IRON_L, -dur / 2) + balance(222, 362, 11))
    b.append(line(395, 440, 440, 215, WOOD_D, 12) + line(485, 440, 440, 215, WOOD_D, 12) + line(412, 360, 468, 360, WOOD_D, 8))
    b.append(at(440, 215, turn(nod, dur, beam, shift)))
    b.append(move(chip, dur, fade(chip_seen, dur, chunk_shape(STONE, 10), shift), shift))
    b.append(badge(170, 320, 1) + badge(652, 262, 2) + badge(726, 318, 3))
    return frame("Mine machine: the nodding pick", [
        "The wheels slowly wind the beam up: how high the pick is shows the progress.",
        "It lets go: one hit, one rock on the belt. Same machine on stone, coal, iron, copper, silver.",
        "An upgrade makes it hit faster: you see the rhythm and you hear it.",
    ], "".join(b), chip="your pick")


# ---- the sawmill and the mason: 2 by 1 tiles, the belt runs through --------------------------

def arrow_shape(tip, length=40):
    half = length / 2
    return (line(-half, 0, half - 6, 0, WOOD_L, 4) + poly([(half - 8, -6), (half + 4, 0), (half - 8, 6)], tip, 2)
            + line(-half, 0, -half - 6, -6, TEXT, 2) + line(-half, 0, -half - 6, 6, TEXT, 2))


def shell(cx, name, inside):
    """A 2 by 1 refiner seen from its long side: the belt tilts up to its mouth, runs through it on a raised bed
    and tilts down again. `inside` is what works and rides on the bed, seen through the slot."""
    bed = GROUND - 78                                                             # top of the raised bed
    out = (f'<rect x="{cx - 150}" y="{GROUND - 58}" width="300" height="58" fill="none" stroke="{TEXT}" stroke-width="2" '
           f'stroke-dasharray="7 8" opacity="0.6"/>')
    out += belt(cx - 245, GROUND - 16, 88, "", count=0) + belt(cx + 157, GROUND - 16, 88, "", count=0)
    out += f'<rect x="{cx - 100}" y="{GROUND - 112}" width="200" height="54" fill="{PLATE}"/>'       # the open slot
    for x1, y1, x2, y2 in ((cx - 160, GROUND - 8, cx - 100, bed + 8), (cx + 100, bed + 8, cx + 160, GROUND - 8)):
        out += line(x1, y1, x2, y2, INK, 20) + line(x1, y1, x2, y2, BELT, 14)                        # the belt tilts in and out
    out += box(cx - 100, bed, 200, 16, BELT, 3)
    for i in range(7):
        out += circ(cx - 90 + i * 30, bed + 8, 5, IRON_L, 2)
    out += inside
    out += box(cx - 100, GROUND - 150, 200, 38, WOOD) + line(cx - 96, GROUND - 131, cx + 96, GROUND - 131, WOOD_D, 2)
    out += box(cx - 100, GROUND - 58, 200, 58, WOOD)
    for dx, color, secs in ((-62, BRASS, 2.4), (0, IRON_L, -2.4), (62, COPPER, 2.4)):               # holes in the wall
        out += f'<circle cx="{cx + dx}" cy="{GROUND - 29}" r="24" fill="{PLATE}" stroke="{BRASS}" stroke-width="4"/>'
        out += gear(cx + dx, GROUND - 29, 19, 7, color, secs)
    out += f'<rect x="{cx - 100}" y="{GROUND - 112}" width="200" height="54" fill="none" stroke="{BRASS}" stroke-width="4"/>'
    out += line(cx - 100, GROUND + 14, cx + 100, GROUND + 14, TEXT, 3)
    out += line(cx - 100, GROUND + 7, cx - 100, GROUND + 21, TEXT, 3) + line(cx + 100, GROUND + 7, cx + 100, GROUND + 21, TEXT, 3)
    out += text(cx, GROUND + 38, name + ": 2 by 1 tiles", 17, GOLD, "middle", True)
    return out


def way_through(cx):
    """The places a piece passes: along the belt, up, through the machine on its bed, down, along the belt."""
    low, high = GROUND - 25, GROUND - 87
    return [(cx - 240, low), (cx - 160, low), (cx - 100, high), (cx, high), (cx + 100, high), (cx + 160, low), (cx + 240, low)]


def refiner(cx, name, raw, made, tool, raw_count=4, made_count=2):
    """A refiner that turns `raw_count` pieces into `made_count` at its middle."""
    a, b_, c, d, e, f, g = way_through(cx)
    inside = tool
    for i in range(raw_count):
        inside += move([(0, a), (0.30, b_), (0.62, c), (0.999, d), (1, a)], 4, raw, i / raw_count)
    for i in range(made_count):
        inside += move([(0, d), (0.38, e), (0.70, f), (0.999, g), (1, d)], 4, made, i / made_count)
    return shell(cx, name, inside)


def refiners():
    bed, per_piece = GROUND - 78, 2.0                                              # one plank or block every 2 s here
    dip = [(0, (250, bed - 79)), (0.15, (250, bed - 79)), (0.4, (250, bed - 112)), (0.8, (250, bed - 112)), (1, (250, bed - 79))]
    saw = move(dip, per_piece, gear(0, 0, 72, 30, IRON_L, 0.8, None))               # the blade comes down for each cut
    stamp_keys = [(0, (750, bed - 19)), (0.1, (750, bed - 19)), (0.9, (750, bed - 52)), (1, (750, bed - 19))]
    stamp = (box(-5, -150, 10, 120, WOOD_D) + box(-12, -160, 24, 12, IRON) + box(-18, -34, 36, 34, STONE)
             + box(-18, -22, 36, 9, IRON, 0))
    side = line(0, 0, 0, 24, WOOD_D, 7) + box(-10, 16, 20, 17, STONE) + circ(0, 0, 5, IRON, 2)
    from_left = [(0, (35,)), (0.84, (35,)), (0.92, (-25,)), (0.97, (35,)), (1, (35,))]            # hits just before the top one
    from_right = [(0, (-35,)), (0.04, (-35,)), (0.08, (25,)), (0.14, (-35,)), (1, (-35,))]        # and this one just after
    mason_tool = (move(stamp_keys, per_piece, stamp) + gear(786, GROUND - 172, 21, 7, BRASS, 2, SKY)
                  + at(705, bed - 40, turn(from_left, per_piece, side)) + at(795, bed - 40, turn(from_right, per_piece, side)))
    plank, slab = box(-18, -4, 36, 8, WOOD_L, 4, 2), box(-14, -5, 28, 10, "#b9bab4", 3, 2)
    body = (refiner(250, "Sawmill", log_shape(30), plank, saw)
            + refiner(750, "Mason", chunk_shape(STONE, 12), slab, mason_tool))
    body += badge(96, 318, 1) + badge(356, 196, 2) + badge(440, 330, 3)
    return frame("Sawmill and mason: the belt runs through", [
        "The last belt piece tilts up to the machine's mouth: you see every piece go in, get worked, come out.",
        "Sawmill: the blade comes down for each cut. Mason: three hammers, one on top, two on the sides.",
        "One cut, or one round of hammers, per piece: an upgrade is seen and heard. Dashed box: today's 3 tiles.",
    ], body)


# ---- the fletcher (today's combiner): it mounts arrows and shows which ones ------------------

ARROWS = [("stone", "#b9bab4"), ("iron", IRON), ("coal", "#e2622b"), ("silver", "#8fd3e8")]
ARROW_NAMES = {"stone": "stone arrows", "iron": "iron arrows", "coal": "fire arrows", "silver": "stun arrows"}


def along(points):
    """Keys that carry a piece along a broken line at one speed, then send it back to the start."""
    lengths = [math.hypot(q[0] - p[0], q[1] - p[1]) for p, q in zip(points, points[1:])]
    keys, done = [(0.0, points[0])], 0.0
    for length, point in zip(lengths, points[1:]):
        done += length
        keys.append((0.999 * done / sum(lengths), point))
    return keys + [(1.0, points[0])]


def when(keys, x):
    """The moment a piece moving through `keys` passes the place x."""
    for (t0, p), (t1, q) in zip(keys, keys[1:]):
        if p[0] <= x <= q[0] and q[0] > p[0]:
            return t0 + (t1 - t0) * (x - p[0]) / (q[0] - p[0])


def window(start, end):
    """Opacity keys: seen from `start` to `end` of the loop, hidden the rest."""
    if start <= 0:
        return [(0, (1,)), (end, (1,)), (end + 0.001, (0,)), (0.9995, (0,)), (1, (1,))]
    if end >= 0.999:
        return [(0, (0,)), (start, (0,)), (start + 0.001, (1,)), (0.9995, (1,)), (1, (0,))]
    return [(0, (0,)), (start, (0,)), (start + 0.001, (1,)), (end, (1,)), (end + 0.001, (0,)), (1, (0,))]


def in_step(moment, pieces):
    """The shift that makes a tool, acting once per piece, act when a piece reaches it at `moment` of the loop."""
    return (1 - moment * pieces) % 1


def arrow_stages(tip, keys, stick_x, join_x, feather_x):
    """What one piece of wood looks like along the line: log, stick, stick with its head, arrow."""
    stick = line(-17, 0, 17, 0, WOOD_L, 4)
    headed = stick + poly([(13, -6), (25, 0), (13, 6)], tip, 2)
    at_stick, at_join, at_feather = when(keys, stick_x), when(keys, join_x), when(keys, feather_x)
    return [(log_shape(30), 0, at_stick), (stick, at_stick, at_join), (headed, at_join, at_feather),
            (arrow_shape(tip), at_feather, 0.999)], at_join


def fletcher_simple():
    """The fletcher at its game size: wood and mineral come in, three small tools in a row, arrows come out."""
    cx, bed, dur, pieces, tip = 300, GROUND - 78, 6.0, 3, ARROWS[0][1]
    keys = along(way_through(cx))
    stages, at_join = arrow_stages(tip, keys, cx - 55, cx, cx + 55)
    press_keys = [(0, (cx, bed - 20)), (0.1, (cx, bed - 20)), (0.85, (cx, bed - 46)), (1, (cx, bed - 20))]
    press = box(-4, -74, 8, 62, IRON) + box(-13, -14, 26, 12, BRASS)
    inside = (gear(cx - 55, bed - 28, 22, 14, IRON_L, 0.6, None) + gear(cx + 55, bed - 26, 17, 8, TEXT, 1.0, None)
              + move(press_keys, dur / pieces, press, in_step(at_join, pieces)))
    for i in range(pieces):
        for shape, start, end in stages:
            inside += move(keys, dur, fade(window(start, end), dur, shape, i / pieces), i / pieces)
    drop = [(0, (cx, GROUND - 232)), (0.3, (cx, GROUND - 172)), (0.9995, (cx, GROUND - 172)), (1, (cx, GROUND - 232))]
    body = shell(cx, "Fletcher", inside)
    body += poly([(cx - 27, GROUND - 188), (cx + 27, GROUND - 188), (cx + 13, GROUND - 150), (cx - 13, GROUND - 150)], WOOD_D)
    body += move(drop, dur, fade(window(0, 0.3), dur, chunk_shape(tip, 10)))
    body += text(cx - 36, GROUND - 200, "mineral in, from the belt behind", 15, TEXT, "end")
    body += box(cx + 62, GROUND - 222, 8, 72, WOOD_D)
    body += at(cx + 66, GROUND - 236, f'<g transform="scale(3)">{arrow_shape(tip)}</g>')
    body += f'<rect x="610" y="84" width="368" height="330" rx="12" fill="{PANEL}" opacity="0.9"/>'
    body += text(630, 118, "The sign follows the mineral", 21, GOLD, bold=True)
    for i, (mineral, color) in enumerate(ARROWS):
        y = 170 + i * 66
        body += at(690, y, f'<g transform="scale(2)">{arrow_shape(color)}</g>')
        body += text(760, y - 4, "wood + " + mineral, 17, TEXT) + text(760, y + 18, ARROW_NAMES[mineral], 17, GOLD)
    body += badge(92, 318, 1) + badge(246, 268, 2) + badge(452, 196, 3)
    return frame("Fletcher A, simple: both come in, arrows come out", [
        "Wood rides in on the belt; the mineral drops in from the belt on the other side.",
        "Through the slot, three tools in a row: a blade, a press for the head, a wheel for the feathers.",
        "One press, one arrow. The big arrow on the roof is its sign: the tip shows which arrow it is making.",
    ], body, chip="my pick")


def fletcher_line():
    """The fletcher opened up: a small production line. Wood becomes sticks on the lower line, the mineral becomes
    heads on the upper line, a press joins them, a wheel adds the feathers."""
    dur, pieces, tip = 9.0, 3, ARROWS[0][1]
    bed, track = 350, 200                                                          # tops of the lower and upper line
    line_keys = along([(15, 415), (90, 415), (150, bed - 9), (850, bed - 9), (910, 415), (985, 415)])
    stages, at_join = arrow_stages(tip, line_keys, 300, 560, 730)
    at_stick = when(line_keys, 300)
    head = poly([(-6, -6), (6, 0), (-6, 6)], tip, 2)
    enters = at_stick - 0.12
    head_keys = [(0, (150, track - 9)), (enters, (150, track - 9)), (at_stick, (340, track - 9)),
                 (at_join - 0.05, (520, track - 9)), (at_join, (556, bed - 30)), (0.9995, (556, bed - 30)), (1, (150, track - 9))]

    b = [belt(10, GROUND - 16, 84, "", count=0), belt(906, GROUND - 16, 84, "", count=0)]
    b.append(plate(150, 110, 700, 330))
    for x1, y1, x2, y2 in ((90, GROUND - 8, 150, bed + 8), (850, bed + 8, 910, GROUND - 8)):
        b.append(line(x1, y1, x2, y2, INK, 20) + line(x1, y1, x2, y2, BELT, 14))
    b.append(box(150, bed, 700, 16, BELT, 3) + "".join(circ(165 + i * 30, bed + 8, 5, IRON_L, 2) for i in range(23)))
    b.append(box(150, track, 372, 12, BELT, 3) + line(524, track + 10, 552, bed - 44, WOOD_D, 8))
    b.append(gear(430, 404, 30, 10, BRASS, 4) + gear(476, 404, 20, 7, IRON_L, -2.8) + gear(512, 392, 19, 6, COPPER, 2.4)
             + balance(556, 408, 13))
    b.append(gear(300, bed - 36, 30, 16, IRON_L, 0.6, None))                       # station 1: the blade
    hammer = line(0, 0, -50, 0, WOOD_D, 8) + box(-64, -6, 26, 26, STONE) + circ(0, 0, 6, IRON, 2)
    strike = [(0, (-8,)), (0.08, (-8,)), (0.8, (28,)), (1, (-8,))]
    b.append(box(384, 150, 12, 50, WOOD_D) + at(390, 156, turn(strike, dur / pieces, hammer, in_step(at_stick, pieces))))
    press_keys = [(0, (560, bed - 24)), (0.1, (560, bed - 24)), (0.85, (560, bed - 58)), (1, (560, bed - 24))]
    press = box(-4, -92, 8, 80, IRON) + box(-13, -14, 26, 12, BRASS)
    b.append(move(press_keys, dur / pieces, press, in_step(at_join, pieces)))
    b.append(gear(730, bed - 36, 26, 9, TEXT, 1.0))                                # station 3: the feather wheel
    for i in range(pieces):
        shift = i / pieces
        for shape, start, end in stages:
            b.append(move(line_keys, dur, fade(window(start, end), dur, shape, shift), shift))
        b.append(move(head_keys, dur, fade(window(at_stick, at_join), dur, head, shift), shift))
    b.append(move(head_keys, dur, fade(window(enters, at_stick), dur, chunk_shape(tip, 11))))   # one mineral, three heads
    b.append(text(164, 142, "mineral in, from the other side", 15, TEXT) + text(480, track - 22, "mineral to heads", 16, TEXT))
    b.append(text(300, bed - 84, "wood to stick", 16, TEXT, "middle") + text(576, bed - 98, "head on", 16, TEXT))
    b.append(text(730, bed - 76, "feathers", 16, TEXT, "middle"))
    b.append(box(690, 78, 8, 34, WOOD_D) + at(640, 82, f'<g transform="scale(2.6)">{arrow_shape(tip)}</g>'))
    for i, (_, color) in enumerate(ARROWS):
        b.append(at(760 + i * 28, 84, poly([(-8, -9), (10, 0), (-8, 9)], color, 2)))
    b.append(text(876, 90, "its sign", 15, TEXT))
    b.append(badge(236, bed - 44, 1) + badge(440, 148, 2) + badge(796, bed - 44, 3))
    return frame("Fletcher B, the full line: two lines, four stations (opened up)", [
        "Lower line: wood rides in and a blade turns each piece into a stick.",
        "Upper line: a hammer turns one mineral into three heads; a press puts one on each stick.",
        "A wheel adds the feathers and the arrow rides out. The sign on the roof shows which arrow it is.",
    ], "".join(b))


# ---- the upgrade steps ---------------------------------------------------------------------

STEPS = [("Plain", WOOD_D, "x1"), ("Plank", WOOD, "x1.25"), ("Stone", STONE_D, "x1.5"), ("Iron", IRON, "x2")]
ROWS = [
    ("Lumber", "machine", "wood a minute", [
        ("one axe", "60", "a chop every 1 s", "45 wood"),
        ("a second axe", "75", "a chop every 0.8 s", "+ 20 wood, 15 planks"),
        ("stone base, cannot burn", "90", "a chop every 0.7 s", "+ 12 stone blocks"),
        ("iron blades, big flywheel", "120", "a chop every 0.5 s", "+ 20 iron"),
    ]),
    ("Mine", "machine", "rocks a minute", [
        ("one pick", "10", "a hit every 6 s", "35 wood, 5 planks"),
        ("plank beam, faster wheels", "12.5", "a hit every 4.8 s", "+ 15 wood, 10 planks"),
        ("stone weight, cannot burn", "15", "a hit every 4 s", "+ 12 stone blocks"),
        ("iron pick, big flywheel", "20", "a hit every 3 s", "+ 20 iron"),
    ]),
]


def upgrade_steps():
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" '
         f'font-family="Helvetica, Arial, sans-serif">', f'<rect width="{W}" height="{H}" fill="{PANEL}"/>']
    s.append(text(24, 40, "Upgrade steps: what you see, what you get, what you pay", 28, GOLD, bold=True))
    for c, (name, color, times_faster) in enumerate(STEPS):
        x = 190 + c * 200
        s.append(f'<rect x="{x}" y="62" width="190" height="46" rx="8" fill="{color}"/>')
        s.append(text(x + 14, 93, name, 24, TEXT, bold=True) + text(x + 176, 93, times_faster, 22, TEXT, "end", True))
    for r, (name, second, unit, cells) in enumerate(ROWS):
        y = 120 + r * 210
        s.append(text(24, y + 86, name, 28, TEXT, bold=True) + text(24, y + 116, second, 22, TEXT))
        for c, (see, out, rhythm, price) in enumerate(cells):
            x = 190 + c * 200
            s.append(f'<rect x="{x}" y="{y}" width="190" height="198" rx="8" fill="#232a30"/>')
            s.append(text(x + 95, y + 30, see, 15, TEXT, "middle"))
            s.append(text(x + 95, y + 98, out, 56, GOLD, "middle", True))
            s.append(text(x + 95, y + 122, unit, 16, TEXT, "middle"))
            s.append(text(x + 95, y + 150, rhythm, 16, GOLD, "middle"))
            s.append(text(x + 95, y + 182, price, 15, ROPE, "middle"))
    s.append(text(24, 562, "Today each has one step only: Stone, 8 stone blocks, more life, same speed.", 17, TEXT))
    s.append(text(24, 586, "These numbers are a proposal: the economy calculator must run them before they go in.", 17, ROPE))
    s.append("</svg>")
    return "\n".join(s)


SKETCHES = [
    ("lumber-machine", lumber_machine, "Lumber machine: it fishes trees (your pick)"),
    ("mine-machine", mine_machine, "Mine machine: the nodding pick, one hit for one rock (your pick)"),
    ("sawmill-and-mason", refiners, "Sawmill and mason: 2 by 1 tiles, the belt runs through"),
    ("fletcher", fletcher_simple, "Fletcher A, simple: wood and mineral come in, three tools in a row, arrows come out (my pick)"),
    ("fletcher-line", fletcher_line, "Fletcher B, the full line: wood to sticks below, mineral to heads above, joined, feathered"),
    ("upgrade-steps", upgrade_steps, "Upgrade steps"),
]


def page():
    cards = "\n".join(f'<figure><img src="{name}.svg" alt="{title}"><figcaption>{title}</figcaption></figure>'
                      for name, _, title in SKETCHES)
    return f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><title>Gather machines: proposals</title>
<style>
body {{ background: #101315; color: {TEXT}; font-family: Helvetica, Arial, sans-serif; margin: 24px; }}
h1 {{ color: {GOLD}; margin: 0 0 6px; }}
p {{ margin: 0 0 18px; font-size: 18px; }}
main {{ display: grid; grid-template-columns: repeat(auto-fit, minmax(560px, 1fr)); gap: 18px; }}
figure {{ margin: 0; }} img {{ width: 100%; border-radius: 10px; display: block; }}
figcaption {{ padding: 6px 2px; font-size: 17px; }}
</style></head><body>
<h1>Gather machines: proposals</h1>
<p>Your idea of 26 Nov, second round after your picks: the lumber machine fishes its trees, the mine is the nodding pick with one hit for one rock, the sawmill and the mason are 2 by 1 tiles with the belt running through them, the combiner becomes a fletcher
(an arrow maker) that shows which arrow it makes. The drawings move.</p>
<main>
{cards}
</main></body></html>
"""


def main():
    os.makedirs(os.path.join(OUT, "png"), exist_ok=True)
    for name, draw, _ in SKETCHES:
        with open(os.path.join(OUT, name + ".svg"), "w") as f:
            f.write(draw() + "\n")
    with open(os.path.join(OUT, "index.html"), "w") as f:
        f.write(page())
    if "--no-png" in sys.argv:
        return
    for name, _, _ in SKETCHES:
        svg, png = os.path.join(OUT, name + ".svg"), os.path.join(OUT, "png", name + ".png")
        subprocess.run([CHROME, "--headless", "--hide-scrollbars", "--force-device-scale-factor=2",
                        f"--window-size={W},{H}", f"--screenshot={png}", "file://" + svg],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        print(png)


if __name__ == "__main__":
    main()
