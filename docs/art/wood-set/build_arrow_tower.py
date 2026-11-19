"""The arrow tower redone at the ballista's level of detail (Yassine, 18 Nov), three levels, one file each:
arrow_tower.glb (level 1, all wood), arrow_tower_stone.glb (level 2: stone body, the wooden crossbow) and
arrow_tower_iron.glb (level 3: stone body bound in iron, an iron arbalest with steel limbs).

The mechanism is a big crossbow on a turntable: a stock with a groove, the bow lashed across its head, a stirrup, a trigger,
and from level 2 a windlass with two cranks at the tail. Level 3 adds a sighting post.

Part names and joints are the old ones, so world's TowerMotion works unchanged:
- arrow_tower_bow: the turntable and stock; world turns it to aim (it shoots along +z)
- arrow_tower_limb_l / _r, arrow_tower_cord_l / _r: the bow, bent and drawn by world
- arrow_tower_nock (empty): where the cord meets, it slides back on the draw
- arrow_tower_bolt (empty, under the nock): the loaded slot, world hides it on the shot
- arrow_tower_ammo_arrow / _stoneArrow / _ironArrow (under the slot): one per ammo, world shows the one in use
- arrow_tower_quiver: content's old crate spot, world hides it and feel's ammo rack stands there
- arrow_tower_frame: everything that does not move

Run in Blender after build_wood_set.py, build_towers.py, build_levels.py and build_missiles.py (NO_BUILD = True).
"""
import math

D = oak.DECK_Y
LIMB = 0.04                     # the limbs' half thickness (the old bow's)


def plank_upgrade(t, caps):
    """The plank tier (Yassine, 19 Nov: "It will look like the wood one but slightly different"): sawn plank sleeves on
    the legs, a plank rail round the legs, a plank skirt round the deck, a lean-to plank roof over the back of the stand,
    a second quiver hung on the east shield and the red pennant on the roof's corner post."""
    def on_leg(cx, cz, y):
        f = y / D
        return (cx * (0.84 + (0.68 - 0.84) * f), y, cz * (0.84 + (0.68 - 0.84) * f))

    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    for cx, cz in corners:      # a square plank sleeve on the foot of each leg, bound twice
        t.beam(on_leg(cx, cz, 0.12), on_leg(cx, cz, 0.95), 0.15, "plank")
        for y in (0.3, 0.8):
            t.beam(on_leg(cx, cz, y - 0.03), on_leg(cx, cz, y + 0.03), 0.17, "seam")
    for i in range(4):          # a plank rail round the legs, a bit above the sleeves
        (ax, az), (bx, bz) = corners[i], corners[(i + 1) % 4]
        t.beam(on_leg(ax, az, 0.62), on_leg(bx, bz, 0.62), 0.07, "plank")
    for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):     # the deck skirt: two sawn boards on each side
        for k, y in enumerate((D - 0.07, D - 0.2)):
            c = (0.0, y, side[1] * 0.9) if side[1] else (side[0] * 0.9, y, 0.0)
            t.box(c, (1.84, 0.12, 0.04) if side[1] else (0.04, 0.12, 1.84), "plank", chamfer=0.008)
        c = (0.0, D - 0.135, side[1] * 0.915) if side[1] else (side[0] * 0.915, D - 0.135, 0.0)
        t.box(c, (1.84, 0.012, 0.012) if side[1] else (0.012, 0.012, 1.84), "seam", chamfer=0.0)
    # the lean-to roof: the two north posts carried higher, a ridge beam, sawn boards sloping down towards the bow
    hi, lo, z_hi, z_lo = D + 1.0, D + 0.8, 0.86, 0.3
    for x, y, z in (caps[2], caps[3]):
        t.cyl((x, y, z), (x, hi, z), 0.05, "plank", sides=6, chamfer=0.0)
        t.beam((x, hi - 0.12, z), (x, lo - 0.02, z_lo + 0.05), 0.035, "frame")
    t.beam((-0.72, hi, z_hi), (0.72, hi, z_hi), 0.06, "frame")
    t.beam((-0.72, lo, z_lo), (0.72, lo, z_lo), 0.05, "frame")
    n = 6
    for k in range(n):          # boards, every other one a shade darker so they read as boards
        x = -0.78 + (k + 0.5) * 1.56 / n
        slab(t, (x, hi + 0.05, z_hi + 0.1), (x, lo + 0.04, z_lo - 0.1), 1.56 / n - 0.012, 0.03,
             "plank" if k % 2 == 0 else "table")
    # a second quiver hung on the outside of the east shield, arrows standing in it
    t.box((0.88, D + 0.12, 0.0), (0.07, 0.36, 0.18), "plank", chamfer=0.01)
    t.box((0.88, D + 0.26, 0.0), (0.08, 0.03, 0.19), "seam", chamfer=0.0)
    for dz in (-0.05, 0.0, 0.05):
        t.cyl((0.88, D + 0.25, dz), (0.88, D + 0.5, dz), 0.008, "frame", sides=4, chamfer=0.0)
        t.box((0.88, D + 0.46, dz), (0.012, 0.07, 0.035), "pot_red", chamfer=0.0)
    # the wood tower's red pennant, the same flag, on top of the roof's north-east post (design, 19 Nov: red, so the
    # upgrade is not less visible than the plain tower); a short pole keeps the height within 10 percent
    x, y, z = caps[2]
    t.cyl((x, hi, z), (x, hi + 0.3, z), 0.022, "frame", sides=5, chamfer=0.0)
    t.prism([(x, hi + 0.28), (x, hi + 0.1), (x - 0.34, hi + 0.2)], z - 0.01, z + 0.01, "pot_red")


def slab(t, p0, p1, width, thick, colour):
    """A flat board from p0 to p1 (its centre line in the y z plane), width across x, thick across the slope."""
    dy, dz = p1[1] - p0[1], p1[2] - p0[2]
    ln = math.hypot(dy, dz)
    ny, nz = dz / ln * thick / 2, -dy / ln * thick / 2
    verts = []
    for p in (p0, p1):
        for sx in (-1, 1):
            for sn in (-1, 1):
                verts.append((p[0] + sx * width / 2, p[1] + sn * ny, p[2] + sn * nz))
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    t.add(verts, faces, colour)


def arrow_tower_frame(level, plank=False):
    t = Shape(A + "_frame")
    if level == 1:
        on_leg = trestle(t, 0.84, 0.68, D, 0.1, post_up=0.46, knee=True)
        t.box((0.0, 0.09, 0.0), (1.9, 0.18, 0.22), "bark", chamfer=0.03)       # crossed sole beams under it all
        t.box((0.0, 0.09, 0.0), (0.22, 0.18, 1.9), "bark", chamfer=0.03)
        deck_boards(t, 0.86, D, planks=4)
        caps = [on_leg(cx, cz, D + 0.46) for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for x, y, z in caps:
            t.lathe((x, y, z), (x, y + 0.07, z), [(0, 0.11), (1, 0.0)], "peg", sides=7, smooth=False)
        for side in ((0, 1), (1, 0), (-1, 0)):      # shield boards, lashed to a rail on three sides
            for k in (-1, 0, 1):
                c = (k * 0.42, D + 0.19, side[1] * 0.8) if side[1] else (side[0] * 0.8, D + 0.19, k * 0.42)
                sz = (0.38, 0.34, 0.05) if side[1] else (0.05, 0.34, 0.38)
                t.box(c, sz, "plank" if k == 0 or plank else "table", chamfer=0.01)
                if k == 0:          # a painted cross on the middle board
                    o = 0.03
                    if side[1]:
                        t.box((c[0], c[1], c[2] + side[1] * o), (0.06, 0.24, 0.01), "pot_red", chamfer=0.0)
                        t.box((c[0], c[1] + 0.03, c[2] + side[1] * o), (0.22, 0.06, 0.01), "pot_red", chamfer=0.0)
                    else:
                        t.box((c[0] + side[0] * o, c[1], c[2]), (0.01, 0.24, 0.06), "pot_red", chamfer=0.0)
                        t.box((c[0] + side[0] * o, c[1] + 0.03, c[2]), (0.01, 0.06, 0.22), "pot_red", chamfer=0.0)
            for k in (-0.6, 0.6):
                p = (k, D + 0.3, side[1] * 0.84) if side[1] else (side[0] * 0.84, D + 0.3, k)
                q = (k, D + 0.06, side[1] * 0.84) if side[1] else (side[0] * 0.84, D + 0.06, k)
                t.beam(p, q, 0.03, "frame")
                lash(t, ((p[0] + q[0]) / 2, D + 0.2, (p[2] + q[2]) / 2), 0.035, 0.04)
        rope_rail(t, [(-0.68, -0.68), (0.68, -0.68)], D + 0.4)                  # the open south side
        ladder(t, 0.0, -0.98, -0.84, D, 6)
        # a pennant on the north-east post and a lantern on a bracket at the north-west one
        x, y, z = caps[2]
        if plank:
            plank_upgrade(t, caps)
        else:
            t.cyl((x, y, z), (x, y + 0.6, z), 0.022, "frame", sides=5, chamfer=0.0)
            flag = [(x, y + 0.58), (x, y + 0.4), (x - 0.34, y + 0.5)]
            t.prism([(px, py) for px, py in flag], z - 0.01, z + 0.01, "pot_red")
        x, y, z = caps[3]
        t.beam((x, y - 0.1, z), (x + 0.0, y - 0.1, z - 0.2), 0.025, "frame")
        t.box((x, y - 0.24, z - 0.2), (0.1, 0.14, 0.1), "iron_dark", chamfer=0.01)
        t.box((x, y - 0.24, z - 0.2), (0.07, 0.1, 0.11), "flame_light", chamfer=0.0)
    else:
        oak.stone_body(t, D - 0.14, wide=1.56, door=True)
        stone_platform(t, 0.85, D)
        merlons(t, 0.85, D, high=0.3, cap=(level == 3))
        for u in (-0.4, 0.4):       # corbels under the parapet, two per side
            for side in ((0, 1), (1, 0), (-1, 0), (0, -1)):
                c = (u, D - 0.24, side[1] * 0.84) if side[1] else (side[0] * 0.84, D - 0.24, u)
                t.box(c, (0.16, 0.18, 0.16), "cut_stone_dark", chamfer=0.02)
        for side in ((0, 1), (1, 0), (-1, 0)):     # arrow slits: a tall dark slit with a cross on three faces
            y = 0.75
            c = (0.0, y, side[1] * 0.792) if side[1] else (side[0] * 0.792, y, 0.0)
            t.box(c, (0.06, 0.36, 0.02) if side[1] else (0.02, 0.36, 0.06), "coal", chamfer=0.0)
            t.box((c[0], y + 0.06, c[2]), (0.18, 0.05, 0.02) if side[1] else (0.02, 0.05, 0.18), "coal", chamfer=0.0)
            t.box((c[0], y - 0.21, c[2] + side[1] * 0.01) if side[1] else (c[0] + side[0] * 0.01, y - 0.21, c[2]),
                  (0.16, 0.05, 0.04) if side[1] else (0.04, 0.05, 0.16), "cut_stone_dark", chamfer=0.01)
        # a banner hanging from the north parapet
        t.box((0.0, D + 0.32, 0.88), (0.04, 0.04, 0.04), "iron_dark" if level == 3 else "peg", chamfer=0.0)
        t.beam((-0.2, D + 0.3, 0.9), (0.2, D + 0.3, 0.9), 0.03, "iron_dark" if level == 3 else "frame")
        t.prism([(-0.17, D + 0.28), (0.17, D + 0.28), (0.17, D - 0.3), (0.0, D - 0.42), (-0.17, D - 0.3)], 0.895, 0.905, "pot_red")
        t.box((0.0, D - 0.06, 0.906), (0.08, 0.2, 0.004), "gold", chamfer=0.0)
        if level == 3:
            iron_bands(t, 0.79, (0.45, D - 0.34))
            for sx in (-1.0, 1.0):  # iron studs on the door
                for y in (0.35, 0.55, 0.75):
                    t.box((sx * 0.12, y, -0.84), (0.03, 0.03, 0.02), "iron", chamfer=0.0)
        # a brazier at the south-west corner of the roof
        t.lathe((-0.55, D, -0.55), (-0.55, D + 0.18, -0.55), [(0, 0.05), (0.6, 0.06), (1, 0.12)], "iron_dark", sides=8, smooth=False)
        t.lathe((-0.55, D + 0.16, -0.55), (-0.55, D + 0.3, -0.55), [(0, 0.09), (1, 0.0)], "flame", sides=6, smooth=False)
    # spare arrows standing in a tub on the deck, north-west, clear of the turntable and the quiver spot
    tub_of_arrows(t, -0.5, D, 0.42, n=6, colour="iron_dark" if level == 3 else "frame")
    t.lathe((0.5, D, 0.45), (0.5, D + 0.07, 0.45), [(0, 0.12), (1, 0.1)], "rope", sides=8, smooth=False)   # a coil of spare cord
    return t


def arrow_tower_bow(level, plank=False):
    """The crossbow on its turntable, built round the deck's middle, shooting along +z."""
    b = Shape(A + "_bow")
    if plank:                   # the plank tier's sturdier bow rest: a sawn plank block under the stock's front, braced back
        b.box((0.0, 0.22, 0.3), (0.18, 0.2, 0.08), "plank", chamfer=0.01)
        for sx in (-1.0, 1.0):
            b.beam((sx * 0.07, 0.13, 0.12), (sx * 0.07, 0.3, 0.27), 0.03, "plank")
    b.lathe((0.0, 0.0, 0.0), (0.0, 0.08, 0.0), [(0, 0.32), (1, 0.29)], "table", sides=12, smooth=False)
    b.lathe((0.0, 0.08, 0.0), (0.0, 0.12, 0.0), [(0, 0.2), (1, 0.18)], "frame", sides=10, smooth=False)
    for k in range(6):          # push handles round the turntable
        a = 2 * math.pi * k / 6 + math.pi / 6
        b.cyl((0.28 * math.sin(a), 0.04, 0.28 * math.cos(a)), (0.4 * math.sin(a), 0.04, 0.4 * math.cos(a)), 0.02, "peg", sides=4, chamfer=0.0)
    for sx in (-1.0, 1.0):      # the yoke: two cheeks, a brace each, the trunnion pins
        b.box((sx * 0.1, 0.24, 0.0), (0.05, 0.26, 0.2), "frame", chamfer=0.0)
        b.beam((sx * 0.1, 0.12, -0.22), (sx * 0.1, 0.3, -0.04), 0.035, "frame")
        b.cyl((sx * 0.125, 0.33, 0.0), (sx * 0.16, 0.33, 0.0), 0.035, "peg", sides=8, chamfer=0.0)
    # the stock: a long beam with a groove, lashed at the bow
    b.box((0.0, 0.37, 0.02), (0.13, 0.09, 1.0), "frame", chamfer=0.015)
    b.box((0.0, 0.416, 0.06), (0.03, 0.006, 0.8), "seam", chamfer=0.0)
    b.box((0.0, oak.BOW_Y, oak.BOW_FRONT - 0.02), (0.13, 0.13, 0.1), "peg", chamfer=0.012)       # the bow's seat
    for dz in (-0.07, 0.04):
        b.lathe((0.0, oak.BOW_Y, oak.BOW_FRONT + dz - 0.012), (0.0, oak.BOW_Y, oak.BOW_FRONT + dz + 0.012),
                [(0, 0.09), (1, 0.09)], "rope", sides=6, smooth=False, angle=math.pi / 6)
    # the stirrup at the head, the nut the cord rests on, the trigger under the stock
    for sx in (-1.0, 1.0):
        b.beam((sx * 0.06, 0.37, oak.BOW_FRONT + 0.06), (sx * 0.08, 0.37, oak.BOW_FRONT + 0.2), 0.02, "peg")
    b.beam((-0.08, 0.37, oak.BOW_FRONT + 0.2), (0.08, 0.37, oak.BOW_FRONT + 0.2), 0.02, "peg")
    b.cyl((-0.07, 0.42, 0.09), (0.07, 0.42, 0.09), 0.025, "bark", sides=8, chamfer=0.0)
    b.beam((0.0, 0.33, -0.08), (0.0, 0.2, -0.3), 0.022, "peg")
    b.box((0.0, 0.37, -0.5), (0.16, 0.13, 0.1), "table", chamfer=0.015)                          # the butt
    if level >= 2:              # the windlass: a drum across the tail and two cranks
        b.cyl((-0.09, 0.44, -0.42), (0.09, 0.44, -0.42), 0.035, "rope", sides=8, chamfer=0.0)
        for sx in (-1.0, 1.0):
            b.box((sx * 0.08, 0.42, -0.42), (0.03, 0.08, 0.08), "frame", chamfer=0.0)
            b.beam((sx * 0.11, 0.44, -0.42), (sx * 0.11, 0.3, -0.36), 0.02, "peg")
            b.cyl((sx * 0.11, 0.3, -0.36), (sx * 0.19, 0.3, -0.36), 0.016, "frame", sides=5, chamfer=0.0)
        b.cyl((0.0, 0.44, -0.39), (0.0, 0.42, 0.09), 0.008, "rope", sides=4, chamfer=0.0)        # the hauling cord
    if level == 3:              # the marksman's sight: a post at the tail, a ring at its top, a bead at the head
        b.box((0.0, 0.58, -0.36), (0.025, 0.3, 0.025), "iron_dark", chamfer=0.0)
        b.lathe((0.0, 0.74, -0.38), (0.0, 0.74, -0.34), [(0, 0.05), (1, 0.05)], "iron", sides=8, smooth=False)
        b.box((0.0, 0.47, oak.BOW_FRONT + 0.1), (0.02, 0.08, 0.02), "iron", chamfer=0.0)
        recolour(b, IRON)
    return b


def arrow_tower_limbs(level):
    limb_colour = "iron" if level == 3 else "bark"
    shapes = oak.bow_parts(A, oak.BOW_ARC, oak.BOW_FRONT, oak.BOW_SPREAD, limb_colour, LIMB, 0.012)
    for s in shapes:            # a wrap near each tip and a horn cap on it
        if "_limb_" in s.name:
            sign = 1.0 if s.name.endswith("_r") else -1.0
            for f in (0.82, 0.95):
                a = sign * oak.BOW_SPREAD * f
                p = (oak.BOW_ARC * math.sin(a), 0.0, oak.BOW_ARC * (math.cos(a) - 1.0))
                al = (math.cos(a) * 0.015, 0.0, -math.sin(a) * 0.015)
                s.lathe((p[0] - al[0], 0.0, p[2] - al[2]), (p[0] + al[0], 0.0, p[2] + al[2]), [(0, 0.055), (1, 0.055)],
                        "iron_dark" if level == 3 else "rope", sides=6, smooth=False)
    return shapes


def arrow_tower_quiver():
    q = Shape(A + "_quiver")    # kept for world, which hides it: a small empty crate
    q.crate(0.0, 0.0, 0.0, 0.34, 0.34, 0.2)
    return q


def arrow_tower_level(level, plank=False):
    """plank=True is the plank tier: level 1's tower with the plank upgrade, file arrow_tower_plank.glb."""
    shapes = [arrow_tower_frame(level, plank), arrow_tower_bow(level, plank), arrow_tower_quiver()] + arrow_tower_limbs(level)
    piv = dict(A_PIVOTS)
    ch = dict(A_CHILDREN)
    ammo, apiv, ach = loaded_parts(A, piv[A + "_bolt"], A + "_bolt", tails=[(0.0, 0.065, 0.0)])
    piv.update(apiv)
    ch.update(ach)
    return shapes + ammo, piv, ch, [A + "_nock", A + "_bolt"]


LEVELS[A] = arrow_tower_level
