# Builds the stocky hero (the concept in docs/art/hero-concept, approved 20 Nov 2026) on the KayKit shared skeleton.
#
# It opens the Barbarian, keeps his skeleton and his clips, removes his body and props, and builds the new body and weapons
# from chunky low-poly pieces. Each piece rides ONE bone, so it moves only the way that joint moves (a forearm turns at
# the elbow, a boot at the ankle). The tunic halves are the only shared pieces: their hem follows the thigh a little.
# Colours come from one small palette picture (hero_texture.png): each piece points at one square of it.
#
# Run:  blender -b -P docs/art/hero/build_hero.py -- [--export <dir>]
#   writes docs/art/hero/hero.blend and docs/art/hero/hero_texture.png;
#   with --export it also writes <dir>/Hero.fbx and <dir>/hero_texture.png (the game's copy).
#
# Sizes follow the builder notes (docs/art/hero-concept/notes.md) in units of H, the bare head height. The skeleton
# fixes H: its shoulder, elbow and wrist spacing match the notes' arm lengths at H = 0.38.
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SOURCE = os.path.join(REPO, "unity/Assets/Hollowtide/Resources/Characters/Barbarian.fbx")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
EXPORT = ARGS[ARGS.index("--export") + 1] if "--export" in ARGS else None

H = 0.38

# The palette (notes.md, base colours, no blue). One 16 px square each in a 4 x 4 picture.
PALETTE = {
    "ochre": "C88A2C", "leather": "795033", "dark": "4C3020", "cream": "E7CE9E",
    "skin": "DDA16C", "wood": "966035", "ash": "CDB784", "iron": "494540",
    "buckle": "B89960", "ember": "E96518", "ochre_dark": "9A6420", "leather_dark": "5E3B25",
    "eye": "2A1A12", "steel": "8C8A86", "skin_dark": "B97E52", "leather_light": "8E6040",
}
NAMES = list(PALETTE)
CELLS = 4


def rgb(hexs):
    return tuple(int(hexs[i:i + 2], 16) / 255 for i in (0, 2, 4))


def cell_uv(color):
    i = NAMES.index(color)
    return ((i % CELLS + 0.5) / CELLS, 1 - (i // CELLS + 0.5) / CELLS)


def make_palette(path):
    size = CELLS * 16
    img = bpy.data.images.new("hero_texture", size, size, alpha=False)
    px = [0.0] * (size * size * 4)
    for i, name in enumerate(NAMES):
        r, g, b = rgb(PALETTE[name])
        cx, cy = i % CELLS, CELLS - 1 - i // CELLS
        for y in range(cy * 16, cy * 16 + 16):
            for x in range(cx * 16, cx * 16 + 16):
                k = (y * size + x) * 4
                px[k:k + 4] = [r, g, b, 1.0]
    img.pixels = px
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


# ---------- shapes: every piece is a closed low-poly solid made of rings ----------

def frame(axis, up_hint):
    axis = axis.normalized()
    side = axis.cross(up_hint)
    if side.length < 1e-6:
        side = axis.cross(Vector((0, 1, 0)))
    side.normalize()
    up = side.cross(axis).normalized()
    return side, up


def ring(center, axis, up_hint, rx, ry, n, turn=0.0):
    """n points round center, in the plane across axis; rx along 'side', ry along 'up'."""
    side, up = frame(axis, up_hint)
    pts = []
    for i in range(n):
        a = turn + 2 * math.pi * i / n
        pts.append(center + side * (math.cos(a) * rx) + up * (math.sin(a) * ry))
    return pts


def box_ring(center, axis, up_hint, w, h):
    """a rectangle across axis: w along 'side', h along 'up' (4 corners)."""
    side, up = frame(axis, up_hint)
    return [center + side * sx * w / 2 + up * sy * h / 2 for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]


class Part:
    def __init__(self, name, color, rings, weights, cap_points=(None, None), bevel=0.012):
        self.name, self.color, self.rings, self.weights = name, color, rings, weights
        self.caps, self.bevel = cap_points, bevel


PARTS = []


def solid(name, color, rings, bone=None, weights=None, caps=(None, None), bevel=0.012):
    """rings: list of point lists (same count each), joined in order; ends closed flat or to a point (caps)."""
    w = weights if weights is not None else (lambda co: {bone: 1.0})
    PARTS.append(Part(name, color, rings, w, caps, bevel))


def slab(name, color, a, b, wa, ha, wb=None, hb=None, bone=None, up=Vector((0, 0, 1)), weights=None, bevel=0.012):
    """a box from point a to point b, cross-section wa x ha at a and wb x hb at b."""
    wb = wa if wb is None else wb
    hb = ha if hb is None else hb
    axis = Vector(b) - Vector(a)
    solid(name, color, [box_ring(Vector(a), axis, up, wa, ha), box_ring(Vector(b), axis, up, wb, hb)], bone, weights, bevel=bevel)


def cyl(name, color, a, b, ra, rb, n=8, bone=None, up=Vector((0, 0, 1)), sy=1.0, weights=None, bevel=0.01, turn=None):
    axis = Vector(b) - Vector(a)
    t = math.pi / n if turn is None else turn
    solid(name, color, [ring(Vector(a), axis, up, ra, ra * sy, n, t), ring(Vector(b), axis, up, rb, rb * sy, n, t)], bone, weights, bevel=bevel)


def box(name, color, lo, hi, bone, bevel=0.012, top_scale=(1.0, 1.0), top_shift=(0.0, 0.0)):
    """an axis box from corner lo to corner hi (world, Z up); its top can be narrower (top_scale) or moved (top_shift)."""
    cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    wx, wy = hi[0] - lo[0], hi[1] - lo[1]
    bottom = [Vector((cx + sx * wx / 2, cy + sy * wy / 2, lo[2])) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    top = [Vector((cx + top_shift[0] + sx * wx * top_scale[0] / 2, cy + top_shift[1] + sy * wy * top_scale[1] / 2, hi[2]))
           for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    solid(name, color, [bottom, top], bone, bevel=bevel)


def spike(name, color, base_center, tip, r, n=4, bone=None, up=Vector((0, 0, 1)), bevel=0.0, turn=None):
    axis = Vector(tip) - Vector(base_center)
    t = math.pi / n if turn is None else turn
    solid(name, color, [ring(Vector(base_center), axis, up, r, r, n, t)], bone, caps=(None, Vector(tip)), bevel=bevel)


def mirror(fn):
    """build the same piece on both sides: fn(s, side) with s = +1 for the left (+X), -1 for the right (-X)."""
    fn(1, "l")
    fn(-1, "r")


# ---------- the hero, piece by piece (Z up, he faces -Y, his left is +X) ----------

def build_body():
    # Boots: the foot block on the ankle, the toe cap on the toes, the shaft on the shin, a cuff ring at the top.
    def boot(s, side):
        x = 0.171 * s
        box(f"boot_{side}", "leather", (x - 0.105, -0.105, 0.0), (x + 0.105, 0.085, 0.17), f"foot.{side}", top_scale=(0.9, 0.85), top_shift=(0, 0.01))
        box(f"toe_{side}", "leather", (x - 0.098, -0.215, 0.0), (x + 0.098, -0.095, 0.115), f"toes.{side}", top_scale=(0.85, 0.6), top_shift=(0, 0.02))
        box(f"sole_{side}", "dark", (x - 0.108, -0.218, -0.005), (x + 0.108, 0.088, 0.03), f"foot.{side}", bevel=0.006)
        cyl(f"shaft_{side}", "leather", (x, 0.0, 0.12), (x, 0.0, 0.27), 0.095, 0.1, n=8, bone=f"lowerleg.{side}", up=Vector((0, 1, 0)))
        cyl(f"bootcuff_{side}", "leather_dark", (x, 0.0, 0.245), (x, 0.0, 0.315), 0.118, 0.122, n=8, bone=f"lowerleg.{side}", up=Vector((0, 1, 0)))
        # Thigh: dark trousers, from the hip joint to the knee.
        slab(f"thigh_{side}", "dark", (x, 0.0, 0.56), (x, -0.005, 0.27), 0.2, 0.2, 0.17, 0.18, bone=f"upperleg.{side}", up=Vector((0, -1, 0)))
    mirror(boot)

    # Pelvis and belt (hips), buckle in front.
    box("pelvis", "dark", (-0.22, -0.15, 0.47), (0.22, 0.15, 0.63), "hips")
    box("belt", "dark", (-0.255, -0.172, 0.6), (0.255, 0.172, 0.675), "hips", bevel=0.008)
    box("buckle", "buckle", (-0.055, -0.19, 0.588), (0.055, -0.168, 0.688), "hips", bevel=0.006)
    box("buckle_hole", "dark", (-0.03, -0.196, 0.61), (0.03, -0.185, 0.666), "hips", bevel=0.0)

    # The tunic below the belt in two halves; the hem leans with its thigh so a step does not cut through it.
    def skirt(s, side):
        bone = f"upperleg.{side}"

        def w(co):
            t = max(0.0, min(1.0, (0.6 - co.z) / 0.2))
            return {"hips": 1.0 - 0.65 * t, bone: 0.65 * t}
        x0, x1 = (0.004, 0.27) if s > 0 else (-0.27, -0.004)
        lo_x0, lo_x1 = (0.004, 0.29) if s > 0 else (-0.29, -0.004)
        top = [Vector((x0, -0.165, 0.61)), Vector((x1 * 0.93, -0.165, 0.61)), Vector((x1 * 0.93, 0.165, 0.61)), Vector((x0, 0.165, 0.61))]
        bot = [Vector((lo_x0, -0.2, 0.4)), Vector((lo_x1, -0.2, 0.4)), Vector((lo_x1, 0.19, 0.4)), Vector((lo_x0, 0.19, 0.4))]
        solid(f"tunic_{side}", "leather", [top, bot], weights=w)
        # the lighter front panel of the apron, on the same half
        ftop = [Vector((x0, -0.17, 0.6)), Vector((x1 * 0.6, -0.17, 0.6)), Vector((x1 * 0.6, -0.15, 0.6)), Vector((x0, -0.15, 0.6))]
        fbot = [Vector((lo_x0, -0.212, 0.41)), Vector((lo_x1 * 0.62, -0.212, 0.41)), Vector((lo_x1 * 0.62, -0.19, 0.41)), Vector((lo_x0, -0.19, 0.41))]
        solid(f"apron_{side}", "leather_light", [ftop, fbot], weights=w, bevel=0.006)
    mirror(skirt)

    # Pouch on his right hip, the quiver with five arrow tops on his left, a hook for the axe at the right rear.
    box("pouch", "leather", (-0.3, -0.16, 0.47), (-0.17, -0.05, 0.6), "hips")
    box("pouch_flap", "leather_dark", (-0.305, -0.168, 0.55), (-0.165, -0.045, 0.61), "hips", bevel=0.006)
    box("pouch_stud", "buckle", (-0.248, -0.175, 0.555), (-0.222, -0.165, 0.58), "hips", bevel=0.0)
    box("quiver", "leather_dark", (0.2, -0.13, 0.4), (0.32, -0.02, 0.63), "hips", top_scale=(1.05, 1.1))
    for i, (dx, dy) in enumerate(((-0.03, -0.03), (0.0, -0.05), (0.03, -0.02), (-0.015, 0.0), (0.025, 0.01))):
        x, y = 0.26 + dx, -0.075 + dy
        cyl(f"shaft{i}", "ash", (x, y, 0.6), (x, y, 0.7), 0.009, 0.009, n=4, bone="hips", up=Vector((0, 1, 0)), bevel=0.0)
        spike(f"fletch{i}", "cream", (x, y, 0.68), (x, y, 0.76), 0.024, n=3, bone="hips", up=Vector((0, 1, 0)))
    box("axe_hook", "iron", (-0.24, 0.12, 0.58), (-0.19, 0.18, 0.66), "hips", bevel=0.004)

    # Torso: the leather jerkin, belly on the spine, chest on the chest bone; a strap across from right shoulder to left hip.
    box("belly", "leather", (-0.24, -0.16, 0.6), (0.24, 0.16, 0.9), "spine", top_scale=(1.04, 1.03))
    box("chest", "leather", (-0.25, -0.165, 0.88), (0.25, 0.165, 1.2), "chest", top_scale=(0.86, 0.88))
    slab("strap", "leather_dark", (-0.2, -0.172, 1.14), (0.21, -0.168, 0.66), 0.06, 0.02, bone="chest", up=Vector((0, -1, 0)), bevel=0.0)
    for s in (-1, 1):
        spike(f"chest_patch_{'l' if s > 0 else 'r'}", "leather_dark", (0.12 * s, -0.17, 1.06), (0.12 * s, -0.2, 1.06), 0.035, n=4, bone="chest", up=Vector((0, 0, 1)), turn=0.0)

    # Orange scarf under the beard, a fur collar of chunky wedges round the shoulders, and the ochre capelet.
    solid("scarf", "ember", [[Vector((-0.15, -0.2, 1.22)), Vector((0.15, -0.2, 1.22)), Vector((0.15, -0.1, 1.24)), Vector((-0.15, -0.1, 1.24))]],
          "chest", caps=(None, Vector((0.0, -0.215, 1.02))), bevel=0.0)
    capelet()
    fur_collar()

    # Arms (rest pose: straight out along X). Puffy cream sleeve on the upper arm, a short sleeve then a big leather cuff
    # on the forearm, a big hand with a thumb and curled fingers.
    def arm(s, side):
        z = 1.107
        cyl(f"sleeve_{side}", "cream", (0.19 * s, 0.0, z), (0.47 * s, 0.006, z), 0.105, 0.098, n=8, bone=f"upperarm.{side}", up=Vector((0, -1, 0)))
        cyl(f"lowsleeve_{side}", "cream", (0.45 * s, 0.006, z), (0.56 * s, 0.0, z), 0.088, 0.085, n=8, bone=f"lowerarm.{side}", up=Vector((0, -1, 0)))
        cyl(f"cuff_{side}", "leather", (0.54 * s, 0.0, z), (0.74 * s, 0.0, z), 0.098, 0.104, n=8, bone=f"lowerarm.{side}", up=Vector((0, -1, 0)))
        cyl(f"cuff_rim_{side}", "leather_dark", (0.535 * s, 0.0, z), (0.57 * s, 0.0, z), 0.106, 0.106, n=8, bone=f"lowerarm.{side}", up=Vector((0, -1, 0)), bevel=0.004)
        slab(f"palm_{side}", "skin", (0.73 * s, 0.0, z), (0.87 * s, 0.0, z - 0.01), 0.13, 0.1, 0.14, 0.09, bone=f"hand.{side}", up=Vector((0, 0, 1)))
        slab(f"fingers_{side}", "skin", (0.86 * s, 0.0, z - 0.005), (0.925 * s, 0.0, z - 0.06), 0.135, 0.075, 0.125, 0.06, bone=f"hand.{side}", up=Vector((0, 0, 1)))
        slab(f"thumb_{side}", "skin", (0.79 * s, -0.06, z - 0.01), (0.86 * s, -0.1, z - 0.035), 0.05, 0.05, 0.042, 0.042, bone=f"hand.{side}", up=Vector((0, 0, 1)), bevel=0.008)
    mirror(arm)

    head()


def capelet():
    # A short ochre cape, a ring of 10 points: high in front (it only frames the chest), to the elbows on the sides,
    # and a point down the back to the waist (the back view of the turnaround).
    n = 10
    top, bot = [], []
    for i in range(n):
        a = 2 * math.pi * i / n - math.pi / 2          # i = 0 faces front (-Y)
        c, s = math.cos(a), math.sin(a)
        top.append(Vector((0.24 * c, 0.17 * s + 0.01, 1.255)))
        front = max(0.0, -s)                           # 1 in front, 0 at the sides and back
        back = max(0.0, s)
        z = 0.97 + 0.17 * front ** 2 - 0.27 * back ** 3
        rx = 0.44 - 0.12 * front
        ry = 0.27 + 0.03 * back
        bot.append(Vector((rx * c, ry * s + 0.02, z)))
    solid("capelet", "ochre", [top, bot], "chest", bevel=0.01)
    # a darker underside lip at the hem so its edge reads from the high camera
    lip = [p + Vector((0, 0, 0.0)) for p in bot]
    lip2 = [Vector((p.x * 0.96, p.y * 0.96, p.z + 0.03)) for p in bot]
    solid("capelet_hem", "ochre_dark", [lip2, lip], "chest", bevel=0.0)


def fur_collar():
    # Eight chunky cream wedges in a ring on the shoulders, bigger over each shoulder, clear of the turning head.
    n = 8
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n - math.pi / 2
        c, s = math.cos(a), math.sin(a)
        if s < -0.85:
            continue                                   # the front gap where the scarf and beard sit
        shoulder = abs(c)
        r = 0.1 + 0.035 * shoulder
        cx, cy = 0.27 * c, 0.2 * s + 0.01
        # a fat puff: a short 6-sided lump lying outward, its outer end low and wide, its inner end high and narrow
        inner = Vector((cx * 0.8, cy * 0.8, 1.27 + 0.02 * shoulder))
        outer = Vector((cx * 1.3, cy * 1.28, 1.2 + 0.02 * shoulder))
        solid(f"fur{i}", "cream", [ring(inner, outer - inner, Vector((0, 0, 1)), r * 0.7, r * 0.6, 6, a),
                                   ring(inner.lerp(outer, 0.5) + Vector((0, 0, 0.03)), outer - inner, Vector((0, 0, 1)), r * 1.1, r * 0.85, 6, a),
                                   ring(outer, outer - inner, Vector((0, 0, 1)), r * 0.75, r * 0.55, 6, a)], "chest", bevel=0.01)


def head():
    b = "head"
    # Skull and face (skin), a hairline under the hood brim, eyes, brows, a big nose.
    box("skull", "skin", (-0.16, -0.165, 1.22), (0.16, 0.16, 1.58), b, bevel=0.02)
    box("hairline", "dark", (-0.16, -0.172, 1.535), (0.16, -0.1, 1.585), b, bevel=0.006)
    for s in (-1, 1):
        box(f"eye_{s}", "eye", (0.062 * s - 0.016, -0.174, 1.43), (0.062 * s + 0.016, -0.16, 1.475), b, bevel=0.0)
        box(f"brow_{s}", "dark", (0.062 * s - 0.04, -0.18, 1.49), (0.062 * s + 0.04, -0.16, 1.51), b, bevel=0.004,
            top_shift=(-0.008 * s, 0.0))
    box("nose", "skin_dark", (-0.032, -0.2, 1.37), (0.032, -0.16, 1.44), b, top_scale=(0.7, 0.4), top_shift=(0, 0.012), bevel=0.006)
    # Beard: a jaw block round the chin and up the cheeks, a pointed tuft below, a moustache, the smile.
    box("beard", "dark", (-0.165, -0.19, 1.2), (0.165, -0.02, 1.37), b, top_scale=(1.0, 0.95), bevel=0.012)
    for s in (-1, 1):
        box(f"sideburn_{s}", "dark", (0.13 * s - 0.035, -0.17, 1.33), (0.13 * s + 0.035, -0.03, 1.47), b, bevel=0.006)
    spike("tuft", "dark", Vector((0.0, -0.13, 1.215)), Vector((0.0, -0.17, 1.1)), 0.085, n=4, bone=b, turn=math.pi / 4, bevel=0.0)
    box("moustache", "dark", (-0.085, -0.205, 1.345), (0.085, -0.17, 1.385), b, top_scale=(0.75, 1.0), bevel=0.008)
    box("smile", "cream", (-0.045, -0.196, 1.3), (0.045, -0.185, 1.33), b, bevel=0.0)
    hood(b)


def hood(b):
    # A rounded shell of 12-sided rings, rising to a point at the back top. Below the brow its front is pulled back
    # behind the face, except the two front corners that come forward and frame it.
    n = 12
    levels = [(1.19, 0.2, 0.17, 0.03), (1.32, 0.225, 0.2, 0.03), (1.48, 0.232, 0.208, 0.03), (1.6, 0.215, 0.2, 0.035),
              (1.665, 0.17, 0.17, 0.05)]
    rings = []
    for z, rx, ry, cy in levels:
        pts = []
        for i in range(n):
            a = 2 * math.pi * i / n                    # 0 = straight in front
            x, y = rx * math.sin(a), cy - ry * math.cos(a)
            front = math.cos(a)
            if z < 1.58 and front > 0.9:
                y = -0.07                               # behind the face
            elif z < 1.58 and front > 0.4:
                y = -0.215                              # the frame round the face
            pts.append(Vector((x, y, z)))
        rings.append(pts)
    solid("hood", "ochre", rings, b, caps=(None, Vector((0.0, 0.16, 1.745))), bevel=0.0)
    for s in (-1, 1):
        box(f"hood_lining_{s}", "ochre_dark", (0.168 * s - 0.01, -0.205, 1.24), (0.168 * s + 0.01, -0.12, 1.57), b, bevel=0.0)
    # the brim over the brow, curved: three short blocks
    for k, (x0, x1, dy) in enumerate(((-0.2, -0.07, 0.02), (-0.075, 0.075, 0.0), (0.07, 0.2, 0.02))):
        box(f"hood_brim{k}", "ochre", (x0, -0.225 + dy, 1.56), (x1, -0.08, 1.65), b, top_scale=(1.0, 0.85), bevel=0.012)


# ---------- the weapons (docs/art/hero-concept/hero_weapons.png, his ask 21 Nov: "Make them bigger if necessary.
# Especially the axe and a two edge axe.") ----------
# Each weapon is its own object on the hand slot bone, drawn in that bone's frame like the pack weapons it replaces:
# for an axe the handle runs along +Y from the grip (y = 0) and the blade points +X; for the crossbow the stock runs
# along +X, the bow arms along Z and +Y is up. Sizes are bigger than life so they read from the game camera.

def build_axe():
    """1H_Axe, the felling axe: ash handle, one wide iron head, a short poll behind."""
    up = Vector((1, 0, 0))
    cyl("axe_handle", "ash", (0, -0.32, 0), (0, 1.0, 0), 0.05, 0.045, n=6, up=up)
    cyl("axe_knob", "ash", (0, -0.4, 0), (0, -0.3, 0), 0.065, 0.06, n=6, up=up)
    # the eye round the handle, then the blade flaring out to a long edge
    slab("axe_eye", "iron", (0, 0.72, 0), (0, 1.02, 0), 0.24, 0.13, up=Vector((0, 0, 1)), bevel=0.01)
    solid("axe_blade", "iron", [
        box_ring(Vector((0.1, 0.87, 0)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.11, 0.3),
        box_ring(Vector((0.42, 0.84, 0)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.07, 0.48),
        box_ring(Vector((0.64, 0.82, 0)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.04, 0.68)], bevel=0.008)
    slab("axe_edge", "steel", (0.62, 0.82, 0), (0.7, 0.82, 0), 0.04, 0.7, 0.02, 0.72, up=Vector((0, 1, 0)), bevel=0.0)
    slab("axe_poll", "iron", (-0.1, 0.87, 0), (-0.22, 0.87, 0), 0.12, 0.17, 0.1, 0.14, up=Vector((0, 1, 0)), bevel=0.008)


def build_double_axe():
    """2H_Axe, the biggest: a long handle and a blade on both sides, with a spike on top."""
    up = Vector((1, 0, 0))
    cyl("daxe_handle", "ash", (0, -0.6, 0), (0, 1.5, 0), 0.06, 0.055, n=6, up=up)
    cyl("daxe_knob", "ash", (0, -0.7, 0), (0, -0.58, 0), 0.08, 0.075, n=6, up=up)
    cyl("daxe_grip", "leather", (0, -0.45, 0), (0, 0.1, 0), 0.068, 0.068, n=6, up=up)
    slab("daxe_eye", "iron", (0, 1.03, 0), (0, 1.43, 0), 0.26, 0.16, up=Vector((0, 0, 1)), bevel=0.012)
    for s in (-1, 1):
        solid(f"daxe_blade{s}", "iron", [
            box_ring(Vector((0.11 * s, 1.23, 0)), Vector((s, 0, 0)), Vector((0, 1, 0)), 0.12, 0.32),
            box_ring(Vector((0.4 * s, 1.23, 0)), Vector((s, 0, 0)), Vector((0, 1, 0)), 0.075, 0.52),
            box_ring(Vector((0.66 * s, 1.23, 0)), Vector((s, 0, 0)), Vector((0, 1, 0)), 0.045, 0.78)], bevel=0.01)
        slab(f"daxe_edge{s}", "steel", (0.64 * s, 1.23, 0), (0.73 * s, 1.23, 0), 0.045, 0.8, 0.02, 0.82,
             up=Vector((0, 1, 0)), bevel=0.0)
    spike("daxe_spike", "steel", (0, 1.42, 0), (0, 1.65, 0), 0.07, n=4, up=Vector((0, 0, 1)))


def build_crossbow():
    """2H_Crossbow: wooden stock with a deep butt, curved wooden bow arms, a cream string, an iron stirrup, a bolt."""
    fwd, up = Vector((1, 0, 0)), Vector((0, 1, 0))
    slab("xb_butt", "wood", (-0.4, -0.06, 0), (0.05, -0.01, 0), 0.13, 0.3, 0.11, 0.18, up=up)
    slab("xb_stock", "wood", (0.0, 0.0, 0), (1.3, 0.02, 0), 0.12, 0.15, 0.11, 0.13, up=up)
    slab("xb_rail", "leather", (0.3, 0.085, 0), (1.25, 0.09, 0), 0.06, 0.03, up=up, bevel=0.005)
    slab("xb_trigger", "iron", (0.12, -0.08, 0), (0.17, -0.2, 0), 0.03, 0.05, up=fwd, bevel=0.0)
    # bow arms: from the stock's nose out to each side, swept back toward the tips
    for s in (-1, 1):
        solid(f"xb_arm{s}", "ochre_dark", [
            box_ring(Vector((1.18, 0.03, 0.04 * s)), Vector((0, 0, s)), up, 0.12, 0.11),
            box_ring(Vector((1.12, 0.03, 0.45 * s)), Vector((-0.2, 0, s)), up, 0.1, 0.09),
            box_ring(Vector((0.9, 0.03, 0.82 * s)), Vector((-0.6, 0, s)), up, 0.08, 0.07)], bevel=0.008)
        box_tip = Vector((0.88, 0.03, 0.84 * s))
        cyl(f"xb_tipcap{s}", "iron", box_tip - Vector((0, 0, 0.03 * s)), box_tip + Vector((0, 0, 0.04 * s)), 0.05, 0.05, n=6, up=up)
        slab(f"xb_string{s}", "cream", (0.88, 0.07, 0.8 * s), (0.5, 0.1, 0.0), 0.018, 0.018, up=up, bevel=0.0)
    # the stirrup at the front, a loop of three iron bars
    slab("xb_stir_l", "iron", (1.28, 0.02, 0.1), (1.48, 0.02, 0.12), 0.04, 0.04, up=up, bevel=0.0)
    slab("xb_stir_r", "iron", (1.28, 0.02, -0.1), (1.48, 0.02, -0.12), 0.04, 0.04, up=up, bevel=0.0)
    slab("xb_stir_f", "iron", (1.48, 0.02, -0.14), (1.48, 0.02, 0.14), 0.045, 0.045, up=up, bevel=0.0)
    # a bolt laid on the rail, its iron tip past the nose
    cyl("xb_bolt", "ash", (0.45, 0.12, 0), (1.3, 0.12, 0), 0.018, 0.018, n=4, up=up, bevel=0.0)
    spike("xb_bolt_tip", "iron", (1.3, 0.12, 0), (1.42, 0.12, 0), 0.035, n=4, up=up)
    slab("xb_fletch", "cream", (0.45, 0.12, 0), (0.6, 0.12, 0), 0.08, 0.008, 0.02, 0.008, up=up, bevel=0.0)


# The weapons on the right hand slot: (object name, builder, where it sits on the bone, size). The two axes keep the place
# the pack axes had; the crossbow takes the Rogue's (RogueHooded.fbx, same skeleton), where the game drew one until now.
# The size shrinks the drawn shape round the grip: at 1 each was taller than he is. With these, next to his 1.74 height:
# the axe is about 1.0 long, the double axe 1.65 long and 1.0 across (the biggest), the crossbow 1.45 long and 1.3 across.
WEAPONS = [("1H_Axe", build_axe, (0.0, -0.079, 0.0), 0.65), ("2H_Axe", build_double_axe, (0.0, -0.079, 0.0), 0.7),
           ("2H_Crossbow", build_crossbow, (-0.105, -0.122, 0.0), 0.75)]


def build_weapons(rig, mat):
    for name, builder, where, size in WEAPONS:
        if name in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)
        start = len(PARTS)
        builder()
        obs = [build_part(p) for p in PARTS[start:]]
        del PARTS[start:]
        bpy.ops.object.select_all(action="DESELECT")
        for ob in obs:
            ob.vertex_groups.clear()
            ob.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.object.join()
        ob = bpy.context.view_layer.objects.active
        ob.name = ob.data.name = name
        ob.data.transform(Matrix.Scale(size, 4))
        for poly in ob.data.polygons:
            poly.use_smooth = False
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        ob.parent = rig
        ob.parent_type = "BONE"
        ob.parent_bone = "handslot.r"
        ob.matrix_parent_inverse.identity()
        ob.location = where


# ---------- assembly ----------

def build_part(part):
    me = bpy.data.meshes.new(part.name)
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in r] for r in part.rings]
    n = len(part.rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    start, end = part.caps
    if start is None:
        bm.faces.new(list(reversed(rings[0])))
    else:
        v = bm.verts.new(start)
        for i in range(n):
            bm.faces.new((v, rings[0][(i + 1) % n], rings[0][i]))
    if len(rings) > 1 or end is not None:
        if end is None:
            bm.faces.new(rings[-1])
        else:
            v = bm.verts.new(end)
            for i in range(n):
                bm.faces.new((rings[-1][i], rings[-1][(i + 1) % n], v))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if part.bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=part.bevel, segments=1, affect="EDGES", clamp_overlap=True)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(part.name, me)
    bpy.context.scene.collection.objects.link(ob)
    uv = me.uv_layers.new(name="UVMap")
    u = cell_uv(part.color)
    for loop in uv.data:
        loop.uv = u
    groups = {}
    for v in me.vertices:
        for bone, w in part.weights(v.co).items():
            if w <= 0 or bone is None:   # a weapon piece rides its object's bone, not a weight
                continue
            g = groups.get(bone) or ob.vertex_groups.new(name=bone)
            groups[bone] = g
            g.add([v.index], w, "REPLACE")
    return ob


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SOURCE)
    rig = bpy.data.objects["Rig"]

    # The Barbarian's body and props go; his skeleton and clips stay. The hero's own weapons are built below.
    for name in [o.name for o in bpy.data.objects]:
        if name.startswith("Barbarian_") or name in ("Mug", "1H_Axe_Offhand", "1H_Axe", "2H_Axe"):
            bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)

    tex_path = os.path.join(HERE, "hero_texture.png")
    img = make_palette(tex_path)
    mat = bpy.data.materials.new("hero")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    tn = nodes.new("ShaderNodeTexImage")
    tn.image = img
    tn.interpolation = "Closest"
    mat.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])

    build_weapons(rig, mat)

    build_body()
    obs = [build_part(p) for p in PARTS]
    bpy.ops.object.select_all(action="DESELECT")
    for ob in obs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    body.name = body.data.name = "Hero_Body"
    for poly in body.data.polygons:
        poly.use_smooth = False
    body.data.materials.clear()
    body.data.materials.append(mat)
    body.parent = rig
    body.matrix_parent_inverse = rig.matrix_world.inverted()
    mod = body.modifiers.new("Armature", "ARMATURE")
    mod.object = rig

    # The actions keep the names the game asks for (Idle, Walking_A...), without the importer's "Rig|". Only the clips
    # the game imports are kept: the list is the Barbarian's import settings (its takeName lines), not typed here.
    import re
    wanted = set(re.findall(r"takeName: (\S+)", open(SOURCE + ".meta").read()))
    for act in list(bpy.data.actions):
        if act.name.startswith("Rig|"):
            act.name = act.name[4:]
        if act.name not in wanted:
            bpy.data.actions.remove(act)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "hero.blend"))
    print("hero: parts", len(PARTS), "faces", len(body.data.polygons))

    if EXPORT:
        os.makedirs(EXPORT, exist_ok=True)
        rig.animation_data.action = None
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(EXPORT, "Hero.fbx"), object_types={"ARMATURE", "MESH"}, use_selection=False,
            # FBX_SCALE_UNITS writes "1 unit = 1 metre" (UnitScaleFactor 100) like the KayKit files; FBX_SCALE_NONE wrote
            # "centimetres" and Unity drew the hero about 6 times too small (21 Nov, check with fbx_units.py).
            apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
            add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=False,
            bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
            bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
        img.filepath_raw = os.path.join(EXPORT, "hero_texture.png")
        img.save()
        print("hero: exported to", EXPORT)


main()
