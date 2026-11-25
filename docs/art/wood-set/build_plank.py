"""The plank step of the arrow tower, the volley tower and the ballista (Yassine, 25 Nov: plank, then stone, then iron on every
tower, each with its own drawing). One family, so the step is known on sight: the open log trestle of the wood tower is closed
in with pale sawn boards between its log legs, a board door, a board parapet on the deck, and the machine has plank parts.
Wood is open orange logs, plank a pale boarded box, stone grey blocks, iron stone with dark metal.

Part names, joints and the machine's reach are the wood tower's, so world's motion works unchanged. Files: <kind>_plank.glb.
Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py and
build_arrow_tower.py (NO_BUILD = True).
Boards are thinner than 4 cm on purpose: soft_glow.py bevels thicker boxes, and a wall of bevelled boards is too many triangles.
"""
import math

SAWN = {"frame": "table", "table": "plank"}      # the machine's sawn parts: one shade paler than the wood tower's
BOARDS = ("plank", "slat")                       # the walls' two board shades, in turn


def boarded_body(t, foot, top, high, leg_r, window=True):
    """Log legs leaning in from +-foot to +-top at `high`, boards between them on all four sides, a door facing south, a
    brace across the other three and (window) a narrow shooting slit. Returns on_leg, as trestle() does."""
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]

    def half(y):
        return foot + (top - foot) * y / high

    def on_leg(cx, cz, y):
        return (cx * half(y), y, cz * half(y))

    t.box((0.0, 0.07, 0.0), (2 * foot + 0.16, 0.14, 2 * foot + 0.16), "bark", chamfer=0.03)      # the sill it all stands on
    for cx, cz in corners:
        t.cyl(on_leg(cx, cz, 0.1), on_leg(cx, cz, high), leg_r, "frame", sides=7, chamfer=0.0)
        for y in (0.3, high - 0.3):
            lash(t, on_leg(cx, cz, y), leg_r + 0.025)
    rows = max(4, round((high - 0.16) / 0.2))
    step = (high - 0.16) / rows
    for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):
        out = lambda h, u, y: (u, y, side[1] * h) if side[1] else (side[0] * h, y, u)
        size = lambda long, tall, deep: (long, tall, deep) if side[1] else (deep, tall, long)
        for k in range(rows):
            y = 0.16 + (k + 0.5) * step
            t.box(out(half(y) + 0.01, 0.0, y), size(2 * half(y), step - 0.018, 0.039), BOARDS[k % 2], chamfer=0.0)
        t.box(out(half(high / 2) - 0.06, 0.0, high / 2), size(2 * min(foot, top), high - 0.2, 0.02), "peg", chamfer=0.0)   # the dark behind the seams
        if side == (0, -1):     # the door, with two straps and a lintel
            h = min(0.78, high - 0.4)
            z = half(0.14 + h / 2) + 0.045
            t.box((0.0, 0.14 + h / 2, -z), (0.46, h, 0.05), "peg", chamfer=0.01)
            for x in (-0.1, 0.1):
                t.box((x, 0.14 + h / 2, -z - 0.027), (0.015, h - 0.04, 0.01), "bark", chamfer=0.0)
            for f in (0.28, 0.75):
                t.box((0.0, 0.14 + h * f, -z - 0.03), (0.42, 0.04, 0.02), "iron_dark", chamfer=0.0)
            t.box((0.0, 0.14 + h + 0.04, -z), (0.6, 0.08, 0.09), "frame", chamfer=0.01)
            continue
        a, b = half(0.3) + 0.055, half(high - 0.25) + 0.055      # the brace, from one leg's foot to the other's head
        t.beam(out(a, -half(0.3) + 0.06, 0.3), out(b, half(high - 0.25) - 0.06, high - 0.25), 0.07, "frame")
        if window:
            y = high * 0.72
            u = -half(y) * 0.38
            t.box(out(half(y) + 0.033, u, y), size(0.2, 0.34, 0.03), "frame", chamfer=0.0)
            t.box(out(half(y) + 0.045, u, y), size(0.08, 0.24, 0.02), "coal", chamfer=0.0)
    return on_leg


def board_parapet(t, half, y, high, open_south=True, n=5):
    """Upright boards round a square deck, heads cut to a blunt point in turn, held by one rail."""
    for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):
        if open_south and side == (0, -1):
            continue
        out = lambda u, h, d=0.0: (u, h, side[1] * (half + d)) if side[1] else (side[0] * (half + d), h, u)
        size = lambda long, tall, deep: (long, tall, deep) if side[1] else (deep, tall, long)
        w = 2 * half / n
        for k in range(n):
            h = high - (0.05 if k % 2 and high > 0.2 else 0.0)
            t.box(out(-half + (k + 0.5) * w, y + h / 2), size(w - 0.02, h, 0.039), BOARDS[k % 2], chamfer=0.0)
        t.box(out(0.0, y + high * 0.45, 0.04), size(2 * half, 0.05, 0.03), "frame", chamfer=0.0)


def deck_skirt(t, half, y):
    for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):
        c = (0.0, y - 0.09, side[1] * half) if side[1] else (side[0] * half, y - 0.09, 0.0)
        t.box(c, (2 * half + 0.05, 0.2, 0.05) if side[1] else (0.05, 0.2, 2 * half + 0.05), "plank", chamfer=0.01)


# ---------------------------------------------------------------- arrow tower

def arrow_plank():
    t = Shape(A + "_frame")
    on_leg = boarded_body(t, 0.84, 0.72, D - 0.1, 0.1)
    deck_boards(t, 0.86, D, planks=4)
    deck_skirt(t, 0.88, D)
    board_parapet(t, 0.82, D, 0.36)
    posts = [(cx * 0.8, cz * 0.8) for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for x, z in posts[:2]:
        t.cyl((x, D, z), (x, D + 0.46, z), 0.085, "frame", sides=7, chamfer=0.0)
        t.lathe((x, D + 0.46, z), (x, D + 0.53, z), [(0, 0.1), (1, 0.0)], "peg", sides=7, smooth=False)
    rope_rail(t, [(-0.72, -0.8), (0.72, -0.8)], D + 0.4)
    # the painted shields of the wood tower, one on each closed side
    for side in ((0, 1), (1, 0), (-1, 0)):
        for long, tall, dy in ((0.06, 0.24, 0.0), (0.22, 0.06, 0.03)):
            c = (0.0, D + 0.19 + dy, side[1] * 0.886) if side[1] else (side[0] * 0.886, D + 0.19 + dy, 0.0)
            t.box(c, (long, tall, 0.03) if side[1] else (0.03, tall, long), "pot_red", chamfer=0.0)
    lean_to_roof(t, posts)
    tub_of_arrows(t, -0.5, D, 0.42, n=6)
    t.lathe((0.5, D, 0.45), (0.5, D + 0.07, 0.45), [(0, 0.12), (1, 0.1)], "rope", sides=8, smooth=False)
    shapes, piv, ch, empties = arrow_tower_level(1)
    bow = next(s for s in shapes if s.name == A + "_bow")
    bow.box((0.0, 0.22, 0.3), (0.18, 0.2, 0.08), "plank", chamfer=0.01)        # a sawn block under the stock's front
    recolour(bow, SAWN)
    return [t] + [bow if s is bow else s for s in shapes[1:]], piv, ch, empties


def lean_to_roof(t, posts):
    """A board roof over the north third of the deck, clear of the bow, the red pennant on its corner."""
    hi, lo, z_hi, z_lo = D + 1.0, D + 0.84, 0.9, 0.42
    for x, z in posts[2:]:
        t.cyl((x, D, z), (x, hi, z), 0.07, "frame", sides=7, chamfer=0.0)
        t.beam((x, hi - 0.12, z), (x, lo - 0.02, z_lo + 0.05), 0.04, "frame")
    for y, z in ((hi, 0.84), (lo, z_lo + 0.04)):
        t.beam((-0.84, y, z), (0.84, y, z), 0.05, "frame")
    n = 7
    for k in range(n):
        slab(t, (-0.88 + (k + 0.5) * 1.76 / n, hi + 0.05, z_hi + 0.06), (-0.88 + (k + 0.5) * 1.76 / n, lo + 0.04, z_lo - 0.06),
             1.76 / n - 0.015, 0.035, BOARDS[k % 2])
    x, z = posts[2]
    t.cyl((x, hi, z), (x, hi + 0.36, z), 0.022, "frame", sides=5, chamfer=0.0)
    t.prism([(x, hi + 0.34), (x, hi + 0.14), (x - 0.38, hi + 0.25)], z - 0.01, z + 0.01, "pot_red")


# ---------------------------------------------------------------- volley tower

def volley_plank():
    t = Shape(V + "_frame")
    boarded_body(t, 0.83, 0.74, V_DECK - 0.1, 0.105, window=False)
    deck_boards(t, 0.86, V_DECK, planks=4)
    deck_skirt(t, 0.88, V_DECK)
    board_parapet(t, 0.83, V_DECK, 0.15)                 # as low as the stone step's parapet, clear of the rack's swing
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        t.cyl((cx * 0.82, V_DECK, cz * 0.82), (cx * 0.82, V_DECK + 0.34, cz * 0.82), 0.08, "frame", sides=7, chamfer=0.0)
        t.lathe((cx * 0.82, V_DECK + 0.34, cz * 0.82), (cx * 0.82, V_DECK + 0.4, cz * 0.82), [(0, 0.1), (1, 0.0)], "peg", sides=7, smooth=False)
    shapes, piv, ch, empties = volley_level(1)
    by = {s.name: s for s in shapes}
    recolour(by[V + "_swivel"], SAWN)
    rack = by[V + "_rack"]
    recolour(rack, SAWN)
    # the rack's two ends boarded in, built upright and leant back with the rest
    side = Shape(V + "_rack")
    for sx in (-1.0, 1.0):
        for k, y in enumerate((-0.36, -0.12, 0.12, 0.36)):
            side.box((sx * 0.715, y, 0.09), (0.039, 0.225, 0.5), BOARDS[k % 2], chamfer=0.0)
        side.box((sx * 0.745, 0.0, 0.09), (0.03, 0.9, 0.07), "peg", chamfer=0.0)
    side.tip(V_TILT)
    rack.add(side.v, side.f, "plank")
    rack.colour[-len(side.f):] = side.colour
    return [t] + shapes[1:], piv, ch, empties


# ---------------------------------------------------------------- ballista

def ballista_plank():
    n, nest = BAL["NAME"], BAL["NEST"]
    t = Shape(n + "_frame")
    boarded_body(t, 0.8, 0.52, nest - 0.12, 0.095)
    for k in range(8):          # struts under the nest's rim
        a = 2 * math.pi * k / 8 + math.pi / 8
        t.beam((0.56 * math.sin(a), nest - 0.6, 0.56 * math.cos(a)), (0.84 * math.sin(a), nest - 0.12, 0.84 * math.cos(a)), 0.06, "frame")
    t.lathe((0.0, nest - 0.18, 0.0), (0.0, nest - 0.08, 0.0), [(0, 0.95), (1, 0.95)], "frame", sides=12, smooth=False)
    t.lathe((0.0, nest - 0.1, 0.0), (0.0, nest, 0.0), [(0, 0.92), (1, 0.92)], "table", sides=12, smooth=False)
    for k in range(-3, 4):
        x = k * 0.24
        t.box((x, nest + 0.003, 0.0), (0.018, 0.008, 2 * math.sqrt(0.86 ** 2 - x ** 2)), "seam", chamfer=0.0)
    m = 20                      # a palisade of boards round the nest, as low as the stone step, clear of the winch handles, open to the south
    for k in range(m):
        a = 2 * math.pi * k / m
        if math.cos(a) < -0.94:
            continue
        h = 0.25 if k % 2 else 0.3
        t.box((0.9 * math.sin(a), nest - 0.12 + (h + 0.12) / 2, 0.9 * math.cos(a)), (0.265, h + 0.12, 0.039), BOARDS[k % 2], chamfer=0.0, turn=a)
    shapes, piv, ch, empties = ballista_level(1)
    by = {s.name: s for s in shapes}
    for part in ("_swivel", "_cradle", "_winch"):
        recolour(by[n + part], SAWN)
    return [t] + shapes[1:], piv, ch, empties


PLANK = {A: arrow_plank, V: volley_plank, "ballista_mast": ballista_plank}
