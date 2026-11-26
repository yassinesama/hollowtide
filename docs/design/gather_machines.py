#!/usr/bin/env python3
"""Sketches for card FTT-282 (gather-machines): gatherers as machines, no workers walking.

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
    for i in range(int(w // 28) + 1):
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


def frame(title, steps, body, pick=False, top_view=False):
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
    if pick:
        s.append(f'<rect x="806" y="11" width="170" height="32" rx="16" fill="{GOLD}"/>')
        s.append(text(891, 34, "my pick", 20, INK, "middle", True))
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


# ---- the lumber machine, three ways --------------------------------------------------------

def lumber_tree_eater():
    dur = 6.0
    hook = [(0, (620, 150)), (0.12, (495, 314)), (0.64, (495, 314)), (0.80, (745, 336)), (0.86, (745, 336)), (1, (620, 150))]
    seen = [(0, (1,)), (0.5, (1,)), (0.62, (0,)), (0.80, (0,)), (0.82, (1,)), (1, (1,))]
    sway = [(0, (-6,)), (0.5, (6,)), (1, (-6,))]
    hanging = turn(sway, 0.9, at(0, 104, tree_shape(0.9))) + circ(0, 0, 6, IRON_L, 2)
    chop = [(0, (-55,)), (0.45, (-55,)), (0.6, (20,)), (0.75, (20,)), (1, (-55,))]
    arm = line(0, 0, 95, 0, WOOD_D, 9) + poly([(81, -8), (113, -18), (119, 24), (87, 10)], IRON_L) + circ(0, 0, 7, IRON)
    b = [at(800, GROUND, tree_shape(1.0)), at(885, GROUND, tree_shape(1.15)), at(950, GROUND, tree_shape(0.9)), stump(712, GROUND)]
    b.append(belt(20, GROUND - 16, 200, log_shape(34)))
    b.append(box(296, 118, 14, GROUND - 98 - 118, WOOD_D))                      # the mast
    b.append(line(303, 250, 250, GROUND - 98, WOOD_D, 6) + line(303, 250, 356, GROUND - 98, WOOD_D, 6))
    b.append(line(402, GROUND - 73, 303, 112, ROPE, 4))                         # chain from the drum up to the pulley
    b.append(machine_base(210, 220))
    b.append(circ(402, GROUND - 53, 20, ROPE) + circ(402, GROUND - 53, 5, INK, 0))
    b.append(box(424, GROUND - 136, 12, 40, WOOD_D))                            # the post the axe hangs on
    b.append(box(468, GROUND - 22, 56, 22, WOOD_D))                             # the chopping block
    b.append(rope_to(303, 112, hook, dur))
    b.append(circ(303, 112, 14, IRON_L))
    b.append(move(hook, dur, fade(seen, dur, hanging)))
    b.append(at(430, GROUND - 124, turn(chop, 1.0, arm)))
    b.append(badge(760, 268, 1) + badge(668, 120, 2) + badge(566, 300, 3))
    return frame("Lumber A: the tree eater", [
        "A chain flies out and hooks a tree, anywhere in the camp's circle.",
        "The tree is hauled through the air, over walls and towers.",
        "The swinging axe eats it at the machine: one chop, one log on the belt.",
    ], "".join(b), pick=True)


def lumber_axe_flinger():
    dur = 5.0
    out_arc = curve((330, 225), (560, 40), (740, 402), 0.0, 0.28)
    back_arc = curve((740, 402), (560, 290), (360, 330), 0.42, 0.85)
    path = out_arc + back_arc + [(1, (330, 225))]
    spin = [(0, (0,)), (0.28, (1080,)), (0.42, (1080,)), (0.85, (360,)), (1, (360,))]
    with_log = [(0, (0,)), (0.41, (0,)), (0.42, (1,)), (0.85, (1,)), (0.87, (0,)), (1, (0,))]
    arm_keys = [(0, (35,)), (0.1, (35,)), (0.8, (-40,)), (0.97, (-40,)), (1, (35,))]
    shift = 0.14
    axe = line(-22, 0, 14, 0, WOOD_D, 7) + poly([(8, -14), (26, -10), (26, 12), (8, 6)], IRON_L)
    arm = line(0, 0, 0, -120, WOOD_D, 10) + poly([(-16, -128), (16, -128), (10, -112), (-10, -112)], WOOD) + circ(0, 0, 8, IRON)
    b = [at(770, GROUND, tree_shape(1.1)), at(868, GROUND, tree_shape(0.95)), at(942, GROUND, tree_shape(0.85)), stump(690, GROUND)]
    b.append(poly([(760, 394), (771, 402), (760, 410)], WOOD_L, 2))               # the notch the axe leaves
    b.append(f'<path d="M350,{GROUND - 60} Q620,90 868,330" fill="none" stroke="{ROPE}" stroke-width="2" stroke-dasharray="6 9" opacity="0.5"/>')
    b.append(f'<path d="M350,{GROUND - 60} Q660,60 942,340" fill="none" stroke="{ROPE}" stroke-width="2" stroke-dasharray="6 9" opacity="0.5"/>')
    b.append(belt(10, GROUND - 16, 130, log_shape(34), count=2))
    b.append(machine_base(130, 220))
    b.append(circ(322, GROUND - 53, 20, ROPE) + circ(322, GROUND - 53, 5, INK, 0))
    b.append(rope_to(320, GROUND - 66, path, dur, shift, w=3))
    b.append(at(330, GROUND - 98, turn(arm_keys, dur, arm, shift)))
    b.append(move(path, dur, fade(with_log, dur, at(0, 22, log_shape(40)), shift) + turn(spin, dur, axe, shift), shift))
    b.append(badge(274, 250, 1) + badge(700, 372, 2) + badge(560, 322, 3))
    return frame("Lumber B: the axe flinger", [
        "A spring arm flings an axe on a rope.",
        "Thunk: it bites a tree, anywhere in the camp's circle.",
        "The rope reels the axe back with a log: one throw, one log on the belt.",
    ], "".join(b))


def lumber_cable_web():
    dur, cx, cy = 5.0, 500, 270
    spots = [(15, 180), (60, 160), (105, 172), (150, 170), (215, 178), (255, 160), (300, 172), (340, 165)]
    trees = [(cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a, r in spots]
    b = [f'<circle cx="{cx}" cy="{cy}" r="205" fill="#466a3b" stroke="{ROPE}" stroke-width="3" stroke-dasharray="10 12"/>']
    b.append(text(cx + 150, cy + 196, "its circle", 18, ROPE))
    b.append(belt(50, cy - 8, 420, log_shape(30), secs=6, count=4))
    for x, y in trees:
        b.append(line(cx, cy, x, y, ROPE, 3))
    for x, y in trees:
        b.append(circ(x, y, 27, LEAF_D) + circ(x - 5, y - 5, 17, LEAF, 0))
    b.append(circ(trees[3][0] + 34, trees[3][1] + 22, 9, WOOD_L, 3))             # a stump: a tree already eaten
    carries = [(0, (0,)), (0.5, (0,)), (0.55, (1,)), (0.95, (1,)), (0.96, (0,)), (1, (0,))]
    for index, shift in ((0, 0.2), (3, 0.5), (6, 0.75)):
        x, y = trees[index]
        gap = 30 / math.hypot(x - cx, y - cy)
        near = (x - (x - cx) * gap, y - (y - cy) * gap)
        ride = [(0, (cx, cy)), (0.4, near), (0.55, near), (0.95, (cx, cy)), (1, (cx, cy))]
        b.append(move(ride, dur, fade(carries, dur, at(0, 14, log_shape(26)), shift) + gear(0, 0, 12, 8, IRON_L, 0.6, None), shift))
    b.append(box(cx - 36, cy - 36, 72, 72, WOOD) + gear(cx, cy, 25, 9, BRASS, 3, WOOD_D) + circ(cx, cy, 6, WOOD_D, 2))
    b.append(badge(trees[1][0] - 62, trees[1][1] - 40, 1) + badge(trees[0][0] - 70, trees[0][1] - 44, 2) + badge(cx - 70, cy + 44, 3))
    return frame("Lumber C: the cable web (seen from above)", [
        "A cable runs from the mast to every tree it uses: you see its reach at a glance.",
        "A little saw rides out along a cable and bites the tree.",
        "It rides back with a log: one ride, one log on the belt.",
    ], "".join(b), top_view=True)


# ---- the mine machine, three ways ----------------------------------------------------------

def mine_drop_hammer():
    dur = 6.0
    top = [(0, (475, 250)), (0.45, (475, 175)), (0.5, (475, 310)), (0.62, (475, 310)), (1, (475, 250))]
    ring = [(t, (510, v[1])) for t, v in top]
    weight = box(0, 0, 70, 60, STONE) + box(0, 22, 70, 12, IRON, 0) + circ(35, 0, 6, IRON_L, 2)
    puff_r, puff_tag = number("r", [(0, (4,)), (0.5, (4,)), (0.7, (46,)), (1, (46,))], dur)
    puff_o, puff_fade = number("opacity", [(0, (0,)), (0.495, (0,)), (0.5, (0.85,)), (0.7, (0,)), (1, (0,))], dur)
    hop = [(0, (545, 372)), (0.5, (545, 372)), (0.58, (600, 300)), (0.68, (672, 420)), (1, (672, 420))]
    hop_seen = [(0, (0,)), (0.5, (0,)), (0.51, (1,)), (0.68, (1,)), (0.7, (0,)), (1, (0,))]
    b = [belt(660, GROUND - 16, 300, chunk_shape(STONE, 11), to_left=False)]
    b.append(line(402, 300, 632, 150, WOOD_D, 6) + line(402, 150, 632, 300, WOOD_D, 6))     # braces, behind the weight
    b.append(box(395, 120, 14, GROUND - 120, WOOD) + box(625, 120, 14, GROUND - 120, WOOD))
    b.append(box(380, 106, 274, 16, WOOD))
    b.append(line(344, 330, 500, 128, ROPE, 4))                                               # rope from the winch up
    b.append(rope_to(510, 140, ring, dur))
    b.append(circ(510, 130, 13, IRON_L))
    b.append(poly([(380, 440), (420, 395), (470, 372), (520, 370), (575, 385), (640, 440)], STONE))
    b.append(circ(430, 418, 6, "#c9792b", 2) + circ(585, 414, 6, "#c9792b", 2) + circ(505, 404, 5, "#b9c3cc", 2))
    b.append(move(top, dur, weight))
    b.append(f'<circle cx="510" cy="372" r="{n(puff_r)}" fill="#cfc8b8" opacity="{n(puff_o)}">{puff_tag}{puff_fade}</circle>')
    b.append(move(hop, dur, fade(hop_seen, dur, chunk_shape(STONE, 11))))
    b.append(plate(282, 262, 96, 178) + gear(330, 396, 34, 10, BRASS, 5) + gear(330, 345, 22, 7, IRON_L, -3.5) + balance(330, 292, 14))
    b.append(badge(250, 300, 1) + badge(580, 232, 2) + badge(646, 290, 3))
    return frame("Mine A: the drop hammer", [
        "The gears wind a heavy weight up the frame: how high it is shows the progress.",
        "It drops on the rock: slam, dust.",
        "One chunk pops out onto the belt. Same machine on stone, coal, iron, copper, silver.",
    ], "".join(b), pick=True)


def mine_nodding_pick():
    dur = 1.6
    nod = [(0, (-14,)), (0.35, (13,)), (0.45, (13,)), (1, (-14,))]
    tail = [(0, (294, 251)), (0.35, (294, 181)), (0.45, (294, 181)), (1, (294, 251))]
    chip = [(0, (600, 338)), (0.36, (600, 338)), (0.6, (680, 290)), (0.85, (748, 420)), (1, (748, 420))]
    chip_seen = [(0, (0,)), (0.36, (0,)), (0.37, (1,)), (0.85, (1,)), (0.87, (0,)), (1, (0,))]
    shift = 0.2
    beam = (line(-150, 0, 170, 0, WOOD, 14) + box(-172, -6, 44, 44, STONE)
            + poly([(158, -12), (186, -8), (180, 78), (170, 84), (164, 8)], IRON_L) + circ(0, 0, 9, IRON))
    b = [belt(735, GROUND - 16, 240, chunk_shape(STONE, 11), to_left=False)]
    b.append(poly([(500, 440), (530, 385), (570, 345), (610, 340), (660, 372), (700, 440)], STONE))
    b.append(circ(545, 410, 6, "#c9792b", 2) + circ(655, 412, 5, "#b9c3cc", 2))
    b.append(rope_to(294, 356, tail, dur, shift))
    b.append(gear(294, 398, 42, 12, BRASS, dur, HILL) + gear(236, 398, 22, 6, IRON_L, -dur / 2, HILL))
    b.append(line(395, 440, 440, 215, WOOD_D, 12) + line(485, 440, 440, 215, WOOD_D, 12) + line(412, 360, 468, 360, WOOD_D, 8))
    b.append(at(440, 215, turn(nod, dur, beam, shift)))
    b.append(move(chip, dur, fade(chip_seen, dur, chunk_shape(STONE, 9), shift), shift))
    b.append(badge(236, 340, 1) + badge(652, 262, 2) + badge(726, 318, 3))
    return frame("Mine B: the nodding pick", [
        "A flywheel pulls a rope that rocks a long beam.",
        "The pick on its end pecks the rock, again and again.",
        "Chips fly onto the belt. Many small pecks for one rock, so less of a show per item.",
    ], "".join(b))


def mine_chewing_wheel():
    dur = 4.0
    ride = [(0, (455, 142)), (0.25, (338, 196)), (0.7, (228, 404)), (1, (228, 404))]
    seen = [(0, (1,)), (0.7, (1,)), (0.72, (0,)), (1, (0,))]
    b = [belt(20, GROUND - 16, 215, chunk_shape(STONE, 11), count=2)]
    b.append(poly([(575, 440), (590, 330), (585, 240), (610, 170), (700, 150), (790, 200), (820, 440)], STONE))
    b.append(circ(660, 380, 7, "#c9792b", 2) + circ(735, 300, 6, "#b9c3cc", 2) + circ(680, 230, 6, "#c9792b", 2))
    b.append(line(455, 270, 380, 440, WOOD_D, 12) + line(455, 270, 530, 440, WOOD_D, 12))
    b.append(gear(455, 270, 122, 14, WOOD, -9, SKY))
    b.append(gear(455, 270, 34, 9, BRASS, 3, WOOD_D))
    b.append(poly([(318, 188), (348, 204), (232, 420), (204, 404)], WOOD_D))                 # the chute
    for shift in (0.0, 0.5):
        b.append(move(ride, dur, fade(seen, dur, chunk_shape(STONE, 10), shift), shift))
    b.append(badge(628, 290, 1) + badge(455, 104, 2) + badge(238, 300, 3))
    return frame("Mine C: the chewing wheel", [
        "A big toothed wheel turns against the rock and bites pieces off.",
        "Its teeth carry the pieces up and over the top.",
        "They slide down a chute onto the belt. It never stops, so it shows the rate, not each item.",
    ], "".join(b))


# ---- the sawmill and the mason: the same family, tall instead of wide ----------------------

def refiner_tower(cx, name, raw, made, tool):
    left, right, top = cx - 70, cx + 70, 170
    b = (f'<rect x="{cx - 112}" y="{GROUND - 64}" width="224" height="64" fill="none" stroke="{TEXT}" stroke-width="2" '
         f'stroke-dasharray="7 8" opacity="0.6"/>')
    b += text(cx + 116, GROUND - 70, "today", 15, TEXT, "end")
    b += belt(cx - 236, GROUND - 16, 150, raw, count=2, to_left=False)
    b += belt(cx + 132, GROUND - 16, 104, made, count=2, to_left=False)
    b += line(left - 18, GROUND - 22, left - 18, top - 14, ROPE, 4) + circ(left - 18, top - 14, 8, IRON_L, 2)
    b += plate(left, top, 140, GROUND - top)
    b += (gear(cx + 8, GROUND - 48, 38, 12, BRASS, 4) + gear(cx - 20, GROUND - 98, 25, 8, IRON_L, -2.67)
          + gear(cx + 12, GROUND - 138, 31, 10, COPPER, 3.33) + gear(cx - 16, GROUND - 174, 19, 6, BRASS, -2)
          + balance(cx + 36, 204, 14))
    b += poly([(right - 4, top + 12), (right + 10, top + 2), (cx + 150, GROUND - 32), (cx + 136, GROUND - 20)], WOOD_D)
    lift = [(0, (left - 18, GROUND - 30)), (0.8, (left - 18, top - 18)), (0.999, (cx - 14, top - 18)), (1, (left - 18, GROUND - 30))]
    slide = [(0, (right + 6, top + 2)), (0.999, (cx + 142, GROUND - 30)), (1, (right + 6, top + 2))]
    for shift in (0.0, 0.5):
        b += move(lift, 4, raw, shift) + move(slide, 2, made, shift)
    b += tool
    b += line(left, GROUND + 14, right, GROUND + 14, TEXT, 3) + line(left, GROUND + 7, left, GROUND + 21, TEXT, 3) + line(right, GROUND + 7, right, GROUND + 21, TEXT, 3)
    b += text(cx, GROUND + 38, name + ": 2 by 2 tiles", 17, GOLD, "middle", True)
    return b


def refiners():
    top = 170
    saw = gear(250, top - 4, 46, 22, IRON_L, 0.9, None)
    strike = [(0, (25,)), (0.5, (25,)), (0.62, (-8,)), (0.72, (-8,)), (1, (25,))]
    hammer = line(0, 0, -70, 0, WOOD_D, 9) + box(-90, -16, 30, 34, STONE) + circ(0, 0, 7, IRON)
    mason_tool = (box(784, top - 44, 12, 44, WOOD_D) + box(696, top - 14, 28, 14, "#b9bab4")
                  + at(790, top - 40, turn(strike, 1.0, hammer)))
    plank, block = box(-18, -4, 36, 8, WOOD_L, 4, 2), box(-9, -9, 18, 18, "#b9bab4", 3, 2)
    body = (refiner_tower(250, "Sawmill", log_shape(30), plank, saw)
            + refiner_tower(750, "Mason", chunk_shape(STONE, 10), block, mason_tool))
    body += badge(130, 250, 1) + badge(318, 110, 2) + badge(408, 300, 3)
    return frame("Sawmill and mason: small on the ground, tall", [
        "Raw pieces ride up a lift on the side: the building uses height, not ground.",
        "On top, the tool: a big saw for the sawmill, a hammer for the mason. Same open wheels below.",
        "Finished pieces slide down a chute to the belt. The dashed box is today's size.",
    ], body)


# ---- the upgrade steps ---------------------------------------------------------------------

STEPS = [("Plain", WOOD_D, "x1"), ("Plank", WOOD, "x1.25"), ("Stone", STONE_D, "x1.5"), ("Iron", IRON, "x2")]
ROWS = [
    ("Lumber", "machine", "wood a minute", [
        ("one axe", "60", "45 wood"),
        ("a second axe", "75", "+ 20 wood, 15 planks"),
        ("stone base, cannot burn", "90", "+ 12 stone blocks"),
        ("iron blades, big flywheel", "120", "+ 20 iron"),
    ]),
    ("Mine", "machine", "rocks a minute", [
        ("one wooden weight", "10", "35 wood, 5 planks"),
        ("taller frame, faster winch", "12.5", "+ 15 wood, 10 planks"),
        ("stone weight, cannot burn", "15", "+ 12 stone blocks"),
        ("iron weight, two hammers", "20", "+ 20 iron"),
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
        for c, (see, out, price) in enumerate(cells):
            x = 190 + c * 200
            s.append(f'<rect x="{x}" y="{y}" width="190" height="198" rx="8" fill="#232a30"/>')
            s.append(text(x + 95, y + 34, see, 15, TEXT, "middle"))
            s.append(text(x + 95, y + 108, out, 58, GOLD, "middle", True))
            s.append(text(x + 95, y + 136, unit, 16, TEXT, "middle"))
            s.append(text(x + 95, y + 176, price, 15, ROPE, "middle"))
    s.append(text(24, 562, "Today each has one step only: Stone, 8 stone blocks, more life, same speed.", 17, TEXT))
    s.append(text(24, 586, "These numbers are a proposal: the economy calculator must run them before they go in.", 17, ROPE))
    s.append("</svg>")
    return "\n".join(s)


SKETCHES = [
    ("lumber-a-tree-eater", lumber_tree_eater, "Lumber A: the tree eater (my pick)"),
    ("lumber-b-axe-flinger", lumber_axe_flinger, "Lumber B: the axe flinger"),
    ("lumber-c-cable-web", lumber_cable_web, "Lumber C: the cable web"),
    ("mine-a-drop-hammer", mine_drop_hammer, "Mine A: the drop hammer (my pick)"),
    ("mine-b-nodding-pick", mine_nodding_pick, "Mine B: the nodding pick"),
    ("mine-c-chewing-wheel", mine_chewing_wheel, "Mine C: the chewing wheel"),
    ("sawmill-and-mason-towers", refiners, "Sawmill and mason: tall towers of the same family"),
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
<p>Your idea of 26 Nov: no people collecting, a fun machine does it, open like a watch so you see the wheels work. Three ways for wood, three for rock, the sawmill and mason as towers, then the upgrade steps. The drawings move.</p>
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
