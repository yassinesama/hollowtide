"""Every missile a tower fires, one look per ammo (Yassine, 18 Nov): he must see which ammo a tower is using, on the tower
and in the air. The same drawing is used twice:
- loaded: a part <tower>_ammo_<projectile> under the tower's loaded slot (arrow_tower_bolt, ballista_mast_bolt,
  volley_tower_arrows), lying along +z from its tail. World shows the one for the ammo in use and hides the others.
- flying: its own file named exactly as the sim's projectile (arrow.glb, stoneArrow.glb ...), origin at the tip, the shaft
  back along -z (the ballista_bolt and volley_arrow convention).

Projectile names are content's (buildings.json "feeds"): arrow, stoneArrow, ironArrow (arrow tower); bolt, stoneBolt,
ironBolt (ballista); volley, stoneVolley (volley tower).

Run in Blender after build_wood_set.py (NO_BUILD = True), which gives Shape and assemble.
"""
import math

# name: (length, shaft radius, head, vanes)
MISSILES = {
    "arrow": (0.7, 0.02, "wood", 3),
    "stoneArrow": (0.7, 0.02, "stone", 3),
    "ironArrow": (0.72, 0.021, "iron", 3),
    "bolt": (1.7, 0.042, "wood", 3),
    "stoneBolt": (1.7, 0.042, "stone", 3),
    "ironBolt": (1.85, 0.05, "iron", 3),
    "volley": (0.7, 0.014, "wood", 2),
    "stoneVolley": (0.7, 0.014, "stone", 2),
}
FAMILY = {"arrow_tower": ("arrow", "stoneArrow", "ironArrow"), "ballista_mast": ("bolt", "stoneBolt", "ironBolt"),
          "volley_tower": ("volley", "stoneVolley")}


def missile(s, name, at=(0.0, 0.0, 0.0), back=False, scale=1.0, lite=False):
    """One missile along +z from its tail at `at` (along -z from its tip at `at` when back). lite: four sided and no
    binding, for racks of many (the volley's rack draws 15 to 20 at once)."""
    long, r, head, vanes = MISSILES[name]
    long, r = long * scale, r * scale
    x, y, z = at
    z0 = z - long if back else z
    P = lambda f: (x, y, z0 + long * f)
    sides = 4 if lite else 6 if r > 0.03 else 5
    # Colours pushed apart for game zoom (design, 18 Nov): pale wood, light grey stone, dark blue iron, a feather colour each.
    if head == "wood":          # the shaft itself sharpened to a long pale point, no head
        s.cyl(P(0.0), P(0.84), r, "cut", sides=sides, chamfer=0.0)
        s.lathe(P(0.84), P(1.0), [(0, r), (1, 0)], "plank", sides=sides, smooth=False)
        bind = "rope"
    elif head == "stone":       # a grey knapped leaf head, wider and flat, lashed on with rope
        s.cyl(P(0.0), P(0.8), r, "cut", sides=sides, chamfer=0.0)
        hx = r * 3.0                # the leaf's half width
        a0, a1 = z0 + long * 0.78, z0 + long
        s.lathe((x, y, a0), (x, y, a1), [(0, r * 1.4), (0.35, hx), (1, 0)], "block", sides=4, smooth=False, angle=math.pi / 4)  # a four faced leaf
        s.lathe(P(0.76), P(0.81), [(0, r * 1.7), (1, r * 1.7)], "rope", sides=sides, smooth=False)
        bind = "rope"
    else:                       # iron: a dark shaft band, an iron socket and a long four sided bodkin point
        s.cyl(P(0.0), P(0.8), r, "cut", sides=sides, chamfer=0.0)
        s.lathe(P(0.76), P(0.84), [(0, r * 1.35), (1, r * 1.5)], "coal", sides=sides, smooth=False)
        s.lathe(P(0.84), P(1.0), [(0, r * 1.7), (0.35, r * 1.5), (1, 0)], "iron_dark", sides=4, smooth=False)
        bind = "iron_dark"
    for f in (() if lite else (0.2, 0.62) if long > 1.0 else (0.24,)):
        s.lathe(P(f - 0.012), P(f + 0.012), [(0, r * 1.3), (1, r * 1.3)], bind, sides=sides, smooth=False)
    vane = {"wood": "pot_red", "stone": "petal_white", "iron": "pot_teal"}[head]
    w, th = (4.0, 0.01) if long > 1.0 else (4.2, 0.006)
    for i in range(vanes):
        a = math.pi / 2 + 2 * math.pi * i / vanes
        d, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        pts = [(x + d[0] * r * 0.8 + n[0] * th, y + d[1] * r * 0.8 + n[1] * th), (x + d[0] * r * w + n[0] * th, y + d[1] * r * w + n[1] * th),
               (x + d[0] * r * w - n[0] * th, y + d[1] * r * w - n[1] * th), (x + d[0] * r * 0.8 - n[0] * th, y + d[1] * r * 0.8 - n[1] * th)]
        s.prism(pts, z0 + long * 0.03, z0 + long * 0.21, vane)


def flying(name):
    f = Shape(name)
    missile(f, name, back=True)
    return f


def loaded_parts(tower, slot_pivot, slot, tails=None, lite=False):
    """The per ammo parts for a tower: (shapes, pivots, children). Each part sits at the slot's pivot, the slot is an
    empty named `slot` that world hides on the shot. tails: extra tail points (slot frame) to draw several missiles in one
    part (the volley's rack); default one missile with its tail at the slot."""
    shapes, piv, ch = [], {}, {}
    for name in FAMILY[tower]:
        s = Shape(tower + "_ammo_" + name)
        for t in (tails or [(0.0, 0.0, 0.0)]):
            missile(s, name, t, lite=lite)
        shapes.append(s)
        piv[s.name] = slot_pivot
        ch[s.name] = slot
    return shapes, piv, ch


def rock():
    """The catapult's shot in flight (18 Nov, was a grey ball): a rough rock about 0.55 m across, origin at its middle,
    two greys and a few chipped faces so it tumbles visibly."""
    s = Shape("rock")
    s.lathe((0.0, -0.24, 0.0), (0.0, 0.26, 0.0), [(0, 0.06), (0.2, 0.22), (0.55, 0.27), (0.85, 0.2), (1, 0.05)], "stone",
            sides=7, smooth=False, angle=0.3)
    for (x, y, z, sx, sy, sz, c) in ((0.17, 0.05, 0.12, 0.2, 0.18, 0.16, "stone_dark"), (-0.15, -0.06, 0.16, 0.18, 0.16, 0.14, "stone_dark"),
                                     (0.02, 0.14, -0.2, 0.2, 0.14, 0.16, "stone_dark"), (-0.18, 0.1, -0.06, 0.14, 0.16, 0.18, "stone")):
        s.box((x * 0.75, y * 0.75, z * 0.75), (sx * 1.2, sy * 1.2, sz * 1.2), c, chamfer=0.05, turn=x * 3.0)   # sunk in, chipped faces
    return s
