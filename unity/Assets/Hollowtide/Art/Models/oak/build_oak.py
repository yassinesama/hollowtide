"""Builds the golden oak belt family and its items as glb files, and renders one picture of them.

Run it headless (see README.md next to this file):
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P build_oak.py

Everything is written in game coordinates: x is right of travel, y is up, z is the way items leave a tile,
as in BeltRenderer.cs. The last step turns that into Blender's axes so the exporter's "Y up" brings it back.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.environ.get("OAK_OUT") or os.path.dirname(os.path.abspath(__file__))
# Review pictures stay out of Assets: the art table lists every texture under Art/Models, so they would ship in the build.
# The renders go to docs/art/oak, or next to the models when OAK_OUT points elsewhere (a scratch run writes nothing in the repo).
RENDERS = os.environ.get("OAK_RENDERS") or (os.path.join(HERE, "renders") if os.environ.get("OAK_OUT") else os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", "..", "docs", "art", "oak")))

# Sizes in Unity units, one unit a metre. One tile is 1 by 1 since the grid was halved (8 Nov); buildings cover several.
TILE = 1.0
HALF = TILE / 2
WIDTH = 0.9          # BeltRenderer.Width
TOP = 0.24           # BeltRenderer.Top: items ride at this height
RAIL = 0.09          # side rail width
RAIL_LOW = 0.12      # underside of the frame
RAIL_UP = 0.04       # how far a rail stands above the tread
LEG_X = 0.37         # legs, off the middle line
LEG_R = 0.075
PEG_R = 0.05
FORK = 0.5           # BeltRenderer.ForkSize: the junction plate, its four arms 0.25 long to the tile edge
DECK = 0.55          # BeltRenderer.Deck
DECK_FLAT = 0.55     # BeltRenderer.DeckFlat
POST = 0.475         # bridge posts, in the tile corners clear of a belt 0.9 wide crossing under
SEG_TURN = 10        # BeltRenderer.TileSeg
SEG_BRIDGE = 12      # BeltRenderer.BridgeSeg is 20; 12 follows the same curve closely enough
ITEM_LONG = 0.6      # item length in Unity units
ITEM_HIGH = 0.42     # tallest an item may stand: 0.24 tread + 0.42 is under the deck at 0.67
SLATS = 2            # slats drawn in one tile (one repeat a tile, so the slats keep their size on the 1 m tile)

# Flat colours, read off sheet docs/art/belt-themes/T2.png. Each one is a cell of the palette picture.
COLOURS = {
    "frame": (0.76, 0.47, 0.22),
    "slat": (0.93, 0.71, 0.42),
    "seam": (0.72, 0.48, 0.25),
    "peg": (0.56, 0.31, 0.15),
    "bark": (0.47, 0.28, 0.18),
    "cut": (0.87, 0.67, 0.42),
    "rope": (0.91, 0.80, 0.56),
    "plank": (0.95, 0.83, 0.54),
    "stone": (0.61, 0.62, 0.64),
    "stone_dark": (0.45, 0.46, 0.49),
    "coal": (0.15, 0.14, 0.16),
    "coal_light": (0.27, 0.26, 0.29),
    "rust": (0.55, 0.25, 0.17),
    "iron": (0.56, 0.59, 0.64),
    "leaf": (0.18, 0.66, 0.31),
    "crystal": (0.31, 0.72, 0.91),
    "crystal_light": (0.62, 0.89, 0.98),
    "table": (0.85, 0.58, 0.31),
    "iron_dark": (0.29, 0.33, 0.39),
    "lapis": (0.15, 0.37, 0.92),
    "copper": (0.88, 0.55, 0.26),
    "silver": (0.90, 0.91, 0.93),
    "block": (0.68, 0.71, 0.73),
    "pot_red": (0.73, 0.11, 0.11),
    "pot_teal": (0.05, 0.45, 0.56),
    "flame": (0.92, 0.35, 0.05),
    "flame_light": (0.98, 0.72, 0.20),
    "clay": (0.72, 0.42, 0.28),
    "clay_dark": (0.52, 0.28, 0.19),
    "straw": (0.90, 0.78, 0.40),
    "holy_light": (1.00, 0.95, 0.70),
    # Cut stone for the stone upgrade (8 Nov, DESIGN.md "The stone picks"): light warm grey blocks, darker mortar.
    "cut_stone": (0.80, 0.77, 0.72),
    "cut_stone_dark": (0.70, 0.67, 0.63),
    "mortar": (0.45, 0.43, 0.41),
    # The overflow junction's mark (9 Nov): a gold arrow on a dark plate on its front edge.
    "gold": (1.0, 0.80, 0.12),
    "gold_rim": (0.42, 0.24, 0.10),
    # The map detail props (10 Nov, Art/Models/props/build_props.py): light grass that shows on the ground, bone, reeds, petals.
    "grass": (0.62, 0.86, 0.36),
    "grass_dark": (0.46, 0.70, 0.26),
    "bone_prop": (0.89, 0.86, 0.76),
    "reed": (0.55, 0.58, 0.28),
    "petal_white": (0.95, 0.94, 0.88),
    # The valley canyon's sandstone (11 Nov, DESIGN.md "The valley as a canyon"): cream top, golden ochre, rust bands, dark foot.
    "sand_cream": (0.98, 0.89, 0.70),
    "sand_gold": (0.95, 0.73, 0.40),
    "sand_ochre": (0.89, 0.60, 0.30),
    "sand_rust": (0.80, 0.46, 0.24),
    "sand_foot": (0.64, 0.41, 0.25),
}
CELL = 16
GRID = 8


def cell_uv(name):
    i = list(COLOURS).index(name)
    return ((i % GRID + 0.5) / GRID, (i // GRID + 0.5) / GRID)


def write_pictures(folder=None):
    """The palette and the slat strip, both tiny, saved in folder (this builder's output folder by default). Returns the
    two Blender images."""
    folder = folder or HERE
    size = CELL * GRID
    px = [0.0] * (size * size * 4)
    names = list(COLOURS)
    for y in range(size):
        for x in range(size):
            i = x // CELL + y // CELL * GRID
            c = COLOURS[names[i]] if i < len(names) else (1.0, 0.0, 1.0)
            px[(y * size + x) * 4:(y * size + x) * 4 + 4] = [c[0], c[1], c[2], 1.0]
    palette = bpy.data.images.new("oak_palette", size, size, alpha=False)
    palette.pixels = px
    palette.filepath_raw = os.path.join(folder, "oak_palette.png")
    palette.file_format = "PNG"
    palette.save()

    w, h = 4, SLATS * 16
    px = [0.0] * (w * h * 4)
    for y in range(h):
        c = COLOURS["seam"] if y % 16 < 2 else COLOURS["slat"]
        for x in range(w):
            px[(y * w + x) * 4:(y * w + x) * 4 + 4] = [c[0], c[1], c[2], 1.0]
    slats = bpy.data.images.new("oak_slats", w, h, alpha=False)
    slats.pixels = px
    slats.filepath_raw = os.path.join(folder, "oak_slats.png")
    slats.file_format = "PNG"
    slats.save()
    return palette, slats


def material(name, image):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Specular IOR Level"].default_value = 0.15
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest"
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def game_to_blender(p):
    # Game right is Blender -x, game forward is Blender -y. The exporter maps Blender -y to glTF +z, and the
    # Unity importer maps glTF x to -x, so a model looks the same in Unity as it does here.
    return (-p[0], -p[2], p[1])


class Shape:
    """One mesh being built, in game coordinates."""

    def __init__(self, name):
        self.name = name
        self.v, self.f, self.colour, self.smooth = [], [], [], []
        self.vuv = None   # a tread keeps one uv per point

    def add(self, verts, faces, colour, smooth=False):
        n = len(self.v)
        self.v.extend(tuple(p) for p in verts)
        for face in faces:
            self.f.append(tuple(i + n for i in face))
            self.colour.append(colour)
            self.smooth.append(smooth)

    def sweep(self, path, seg, l, r, y0, y1, colour, chamfer=0.015):
        """A bar along a path: left and right of the line, y0 to y1 high, its top edges cut."""
        section = [(l, y0), (r, y0), (r, y1 - chamfer), (r - chamfer, y1), (l + chamfer, y1), (l, y1 - chamfer)] if chamfer > 0 else [(l, y0), (r, y0), (r, y1), (l, y1)]
        verts, faces = [], []
        for i in range(seg + 1):
            p, along = path(i / seg)
            side = (along[2], 0.0, -along[0])
            for s, h in section:
                verts.append((p[0] + side[0] * s, p[1] + h, p[2] + side[2] * s))
        m = len(section)
        for i in range(seg):
            for k in range(1, m):   # k 0 would be the underside, which no camera sees
                a, b = i * m + k, i * m + (k + 1) % m
                faces.append((a, b, b + m, a + m))
        faces.append(tuple(range(m)))
        faces.append(tuple(seg * m + k for k in range(m)))
        self.add(verts, faces, colour)

    def lathe(self, p0, p1, profile, colour, sides=8, smooth=True, angle=0.0):
        """A round shape along p0 to p1. Profile: (share of the way, radius); radius 0 is a point."""
        a, b = Vector(p0), Vector(p1)
        axis = (b - a).normalized()
        u = axis.orthogonal().normalized()
        v = axis.cross(u)
        verts, rings = [], []
        for t, r in profile:
            c = a.lerp(b, t)
            if r <= 0:
                rings.append([len(verts)])
                verts.append(tuple(c))
                continue
            ring = []
            for k in range(sides):
                th = angle + 2 * math.pi * k / sides
                ring.append(len(verts))
                verts.append(tuple(c + u * (math.cos(th) * r) + v * (math.sin(th) * r)))
            rings.append(ring)
        side_faces, cap_faces = [], []
        for x, y in zip(rings, rings[1:]):
            for k in range(sides):
                k1 = (k + 1) % sides
                if len(x) == 1:
                    side_faces.append((x[0], y[k1], y[k]))
                elif len(y) == 1:
                    side_faces.append((x[k], x[k1], y[0]))
                else:
                    side_faces.append((x[k], x[k1], y[k1], y[k]))
        if len(rings[0]) > 1:
            cap_faces.append(tuple(rings[0]))
        if len(rings[-1]) > 1:
            cap_faces.append(tuple(rings[-1]))
        n = len(self.v)
        self.add(verts, side_faces, colour, smooth)
        for face in cap_faces:
            self.f.append(tuple(i + n for i in face))
            self.colour.append(colour)
            self.smooth.append(False)

    def cyl(self, p0, p1, r, colour, sides=8, chamfer=0.012, cap_colour=None):
        length = (Vector(p1) - Vector(p0)).length
        t = chamfer / length
        if chamfer > 0:
            prof = [(0, r - chamfer), (t, r), (1 - t, r), (1, r - chamfer)]
        else:
            prof = [(0, r), (1, r)]
        start = len(self.f)
        self.lathe(p0, p1, prof, colour, sides)
        if cap_colour:
            for i in range(start, len(self.f)):
                if len(self.f[i]) > 4 or (sides == 4 and i >= len(self.f) - 2):
                    self.colour[i] = cap_colour

    def box(self, centre, size, colour, chamfer=0.012, turn=0.0):
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0, matrix=Matrix.Diagonal((size[0], size[1], size[2], 1.0)))
        if chamfer > 0:
            bmesh.ops.bevel(tmp, geom=list(tmp.verts) + list(tmp.edges), offset=chamfer, segments=1, affect="EDGES", profile=0.5)
        c, s = math.cos(turn), math.sin(turn)
        index = {}
        verts = []
        for i, p in enumerate(tmp.verts):
            index[p] = i
            verts.append((centre[0] + p.co.x * c + p.co.z * s, centre[1] + p.co.y, centre[2] - p.co.x * s + p.co.z * c))
        faces = [tuple(index[p] for p in f.verts) for f in tmp.faces]
        tmp.free()
        self.add(verts, faces, colour)

    def band(self, outline, z, wide, thick, colour):
        """A strap round the z axis at this z. Outline: points (x, y) in order round the bundle."""
        cx = sum(p[0] for p in outline) / len(outline)
        cy = sum(p[1] for p in outline) / len(outline)
        verts, faces = [], []
        for x, y in outline:
            d = math.hypot(x - cx, y - cy)
            ox, oy = x + (x - cx) / d * thick, y + (y - cy) / d * thick
            verts += [(x, y, z - wide / 2), (ox, oy, z - wide / 2), (ox, oy, z + wide / 2), (x, y, z + wide / 2)]
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            for k in range(4):
                k1 = (k + 1) % 4
                faces.append((i * 4 + k, i * 4 + k1, j * 4 + k1, j * 4 + k))
        self.add(verts, faces, colour)

    def lump(self, centre, radius, squash, colour, rng):
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=1, radius=1.0)
        index, verts = {}, []
        for i, p in enumerate(tmp.verts):
            index[p] = i
            k = radius * rng.uniform(0.82, 1.12)
            verts.append((centre[0] + p.co.x * k * squash[0], centre[1] + p.co.z * k * squash[1], centre[2] + p.co.y * k * squash[2]))
        faces = [tuple(index[p] for p in f.verts) for f in tmp.faces]
        tmp.free()
        self.add(verts, faces, colour)

    def beam(self, p0, p1, thick, colour):
        """A square beam from one point to another, any slant."""
        self.lathe(p0, p1, [(0, thick * 0.7), (1, thick * 0.7)], colour, sides=4, smooth=False, angle=math.pi / 4)

    def crate(self, cx, y, cz, wide, deep, high, colour="frame"):
        """An open box standing on y."""
        t = 0.05
        self.box((cx, y + 0.03, cz), (wide, 0.06, deep), colour, chamfer=0.006)
        for sign in (-1.0, 1.0):
            self.box((cx, y + high / 2, cz + sign * (deep - t) / 2), (wide, high, t), colour, chamfer=0.008)
            self.box((cx + sign * (wide - t) / 2, y + high / 2, cz), (t, high, deep - t), colour, chamfer=0.008)

    def prism(self, outline, z0, z1, colour):
        """A flat shape, points (x, y) in order, pushed from z0 to z1."""
        n = len(outline)
        verts = [(x, y, z0) for x, y in outline] + [(x, y, z1) for x, y in outline]
        faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
        self.add(verts, faces, colour)

    def ramp(self, z0, y0, z1, y1, wide, thick, colour, x=0.0):
        """A plank sloping from one end to the other, level across x."""
        a, b = x - wide / 2, x + wide / 2
        verts = [(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1), (a, y0 - thick, z0), (b, y0 - thick, z0), (b, y1 - thick, z1), (a, y1 - thick, z1)]
        self.add(verts, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], colour)

    def tip(self, degrees):
        """Turns the whole shape about local x: a point behind the pivot rises."""
        a = math.radians(degrees)
        c, n = math.cos(a), math.sin(a)
        self.v = [(x, y * c - z * n, y * n + z * c) for x, y, z in self.v]

    def merge(self, other, at, turned=False):
        """Copies another shape in at this spot, a quarter turn if asked."""
        n = len(self.v)
        for x, y, z in other.v:
            if turned:
                x, z = z, -x
            self.v.append((x + at[0], y + at[1], z + at[2]))
        self.f.extend(tuple(i + n for i in f) for f in other.f)
        self.colour.extend(other.colour)
        self.smooth.extend(other.smooth)

    def object(self, mat, tread=False):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([game_to_blender(p) for p in self.v], [], [tuple(reversed(f)) for f in self.f])
        bm = bmesh.new()
        bm.from_mesh(me)
        if tread:
            bm.normal_update()
            bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.z < 0])
        else:
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            poly.use_smooth = self.smooth[poly.index]
            for li in poly.loop_indices:
                if tread:
                    uv.uv[li].vector = self.vuv[me.loops[li].vertex_index]
                else:
                    uv.uv[li].vector = cell_uv(self.colour[poly.index])
        me.materials.append(mat)
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def tread(name, path, seg, v0=0.0, v1=1.0):
    """The band: a flat strip whose v runs along the way of travel, one v a tile. Its own mesh, so a material offset scrolls it."""
    half = WIDTH / 2 - RAIL
    s = Shape(name)
    s.vuv = []
    for i in range(seg + 1):
        p, along = path(i / seg)
        side = (along[2], 0.0, -along[0])
        v = v0 + (v1 - v0) * i / seg
        for k, w in ((0.0, -half), (1.0, half)):
            s.v.append((p[0] + side[0] * w, p[1] + TOP, p[2] + side[2] * w))
            s.vuv.append((k, v))
    for i in range(seg):
        a = i * 2
        s.f.append((a, a + 1, a + 3, a + 2))
        s.colour.append("slat")
        s.smooth.append(False)
    return s


def straight(z0=-HALF, z1=HALF):
    def path(u):
        return (0.0, 0.0, z0 + (z1 - z0) * u), (0.0, 0.0, 1.0)
    return path


def curve(kind):
    """BeltRenderer.Line: the sim's curve through a tile, leaving by +z. kind: right, left."""
    x = 1.0 if kind == "right" else -1.0

    def path(u):
        w = 1.0 - u
        ax, az = -w * x, u
        d = math.hypot(ax, az)
        return (w * w * x * HALF, 0.0, u * u * HALF), (ax / d, 0.0, az / d)
    return path


def rise(along):
    t = max(0.0, min(1.0, (1.0 - abs(along) / HALF) / (1.0 - DECK_FLAT)))
    return DECK * t * t * (3.0 - 2.0 * t)


def over(u):
    z = -HALF + TILE * u
    return (0.0, rise(z), z), (0.0, 0.0, 1.0)


def rails(s, path, seg):
    half = WIDTH / 2
    s.sweep(path, seg, -half, -half + RAIL, RAIL_LOW, TOP + RAIL_UP, "frame")
    s.sweep(path, seg, half - RAIL, half, RAIL_LOW, TOP + RAIL_UP, "frame")
    s.sweep(path, seg, -half + RAIL, half - RAIL, RAIL_LOW, TOP - 0.01, "seam", chamfer=0.0)


def leg_pair(s, p, along, height=None, y=0.0):
    """Two short legs across the line, each with a darker peg on the outside of the rail."""
    side = (along[2], 0.0, -along[0])
    top = height if height is not None else RAIL_LOW + 0.03
    peg_y = y + RAIL_LOW + 0.075
    for sign in (-1.0, 1.0):
        x, z = p[0] + side[0] * LEG_X * sign, p[2] + side[2] * LEG_X * sign
        s.cyl((x, 0.0, z), (x, top, z), LEG_R, "frame")
        a = (p[0] + side[0] * (WIDTH / 2 - 0.02) * sign, peg_y, p[2] + side[2] * (WIDTH / 2 - 0.02) * sign)
        b = (p[0] + side[0] * (WIDTH / 2 + 0.035) * sign, peg_y, p[2] + side[2] * (WIDTH / 2 + 0.035) * sign)
        s.cyl(a, b, PEG_R, "peg", sides=8, chamfer=0.01)


def arrow_mark(s, x, z, dx, dz, long, wide, y, colour):
    """A flat painted arrowhead lying on a deck, pointing along (dx, dz). Thin, so it reads as paint."""
    d = math.hypot(dx, dz)
    fx, fz = dx / d, dz / d
    sx, sz = fz, -fx                 # right of the arrow
    notch = long * 0.35
    shape = [(0.0, long / 2), (wide / 2, -long / 2), (0.0, -long / 2 + notch), (-wide / 2, -long / 2)]
    pts = [(x + fx * a + sx * b, z + fz * a + sz * b) for b, a in shape]
    verts = [(px, y, pz) for px, pz in pts] + [(px, y + 0.008, pz) for px, pz in pts]
    faces = [(0, 1, 2, 3), (4, 5, 6, 7)] + [(k, (k + 1) % 4, 4 + (k + 1) % 4, 4 + k) for k in range(4)]
    s.add(verts, faces, colour)


MARK = "seam"        # the small direction mark on every belt tile: darker oak, subtle
MARK_LONG, MARK_WIDE = 0.24, 0.22


def build_straight(name):
    frame = Shape(name + "_frame")
    rails(frame, straight(), 1)
    leg_pair(frame, (0.0, 0.0, 0.0), (0.0, 0.0, 1.0))
    arrow_mark(frame, 0.0, 0.12, 0.0, 1.0, MARK_LONG, MARK_WIDE, TOP + 0.002, MARK)
    return [frame, tread(name + "_tread", straight(), 1)]


def build_turn(name, kind):
    path = curve(kind)
    frame = Shape(name + "_frame")
    rails(frame, path, SEG_TURN)
    p, along = path(0.5)
    leg_pair(frame, p, along)
    p, along = path(0.62)
    arrow_mark(frame, p[0], p[2], along[0], along[2], MARK_LONG, MARK_WIDE, TOP + 0.002, MARK)
    return [frame, tread(name + "_tread", path, SEG_TURN)]


def water_piles(s, p, along, reach=LEG_X):
    """Two oak piles across the line where the legs would be, standing in the water, each with a stone collar at the
    waterline and two iron shoes above it, and a cross beam under the frame between them."""
    side = (along[2], 0.0, -along[0])
    ends = []
    for sign in (-1.0, 1.0):
        x, z = p[0] + side[0] * reach * sign, p[2] + side[2] * reach * sign
        s.cyl((x, 0.0, z), (x, RAIL_LOW + 0.03, z), 0.085, "bark", sides=8, chamfer=0.015)
        s.lathe((x, 0.0, z), (x, 0.07, z), [(0, 0.125), (1, 0.11)], "stone", sides=8, smooth=False)
        for y in (0.08, 0.19):   # iron shoes banding the pile above the stone
            s.lathe((x, y, z), (x, y + 0.04, z), [(0, 0.1), (1, 0.1)], "iron_dark", sides=8, smooth=False)
        ends.append((x, RAIL_LOW - 0.03, z))
    s.beam(ends[0], ends[1], 0.06, "frame")


def build_water_belt(name, kind=None):
    """The water belt (8 Nov evening): a belt tile carried on two piles over river or lake water, straight or a turn."""
    path = straight() if kind is None else curve(kind)
    seg = 1 if kind is None else SEG_TURN
    frame = Shape(name + "_frame")
    rails(frame, path, seg)
    p, along = path(0.5)
    water_piles(frame, p, along, LEG_X if kind is None else 0.3)   # on a turn the piles step in, to stay on the tile
    p, along = path(0.12 if kind is None else 0.62)
    arrow_mark(frame, p[0], p[2] if kind else 0.12, along[0], along[2], MARK_LONG, MARK_WIDE, TOP + 0.002, MARK)
    return [frame, tread(name + "_tread", path, seg)]


def build_bridge(name):
    frame = Shape(name + "_frame")
    rails(frame, over, SEG_BRIDGE)
    for z in (-POST, POST):
        lift = rise(z)
        for sign in (-1.0, 1.0):
            x = (WIDTH / 2 - 0.03) * sign
            frame.cyl((x, 0.0, z), (x, lift + RAIL_LOW + 0.03, z), 0.022, "frame", sides=6, chamfer=0.0)
    arrow_mark(frame, 0.0, 0.0, 0.0, 1.0, MARK_LONG, MARK_WIDE, TOP + DECK + 0.002, MARK)
    return [frame, tread(name + "_tread", over, SEG_BRIDGE)]


def arm_path(direction, coming_in):
    """From the tile's edge to the hub if coming in, from the hub to the edge if going out, along a side."""
    dx, dz = direction
    near, far = FORK / 2, HALF

    def path(u):
        d = far + (near - far) * u if coming_in else near + (far - near) * u
        sign = -1.0 if coming_in else 1.0
        return (dx * d, 0.0, dz * d), (dx * sign, 0.0, dz * sign)
    return path


SIDES = {"ahead": (0.0, 1.0), "right": (1.0, 0.0), "back": (0.0, -1.0), "left": (-1.0, 0.0)}


JUNCTION_SIDES = {"n": (0.0, 1.0), "e": (1.0, 0.0), "s": (0.0, -1.0), "w": (-1.0, 0.0)}


def build_junction(name):
    """Belts in or out on any of the four sides. World does not know which until belts touch it, so each side has its arm
    frame and two of everything else: a tread and an arrow for in, a tread and an arrow for out. World shows the set that
    matches each connected side and hides the rest (and the arm of a side with no belt)."""
    hub = Shape(name + "_hub")
    low = RAIL_LOW
    hub.box((0.0, (low + TOP - 0.01) / 2, 0.0), (FORK, TOP - 0.01 - low, FORK), "frame")
    hub.lathe((0.0, TOP - 0.04, 0.0), (0.0, TOP, 0.0), [(0, FORK / 2 - 0.04), (1, FORK / 2 - 0.04)], "slat", sides=16, smooth=False)
    corner = FORK / 2 - 0.07
    for x in (-corner, corner):
        for z in (-corner, corner):
            hub.cyl((x, 0.0, z), (x, low + 0.03, z), LEG_R, "frame")
    shapes = [hub]
    for side, direction in JUNCTION_SIDES.items():
        frame = Shape(f"{name}_arm_{side}")
        rails(frame, arm_path(direction, True), 1)
        shapes.append(frame)
        for way, coming_in in (("in", True), ("out", False)):
            path = arm_path(direction, coming_in)
            v0, v1 = (0.0, 0.25) if coming_in else (0.75, 1.0)
            shapes.append(tread(f"{name}_arm_{side}_{way}", path, 1, v0, v1))
            mark = Shape(f"{name}_arrow_{side}_{way}")
            p, along = path(0.5)
            arrow_mark(mark, p[0], p[2], along[0], along[2], 0.18, 0.2, TOP + 0.002, "plank")
            shapes.append(mark)
    paddle = Shape(name + "_paddle")       # stands in the middle of the plate, lying along +z: turn it about local y to point at the out it sends to
    paddle.cyl((0.0, 0.0, 0.0), (0.0, 0.17, 0.0), 0.05, "peg", sides=8, chamfer=0.012)
    paddle.box((0.0, 0.07, 0.11), (0.04, 0.12, 0.2), "peg", chamfer=0.01)
    shapes.append(paddle)
    return shapes


def build_overflow(name):
    """The overflow junction (9 Nov): the junction with a dark plate and a gold arrow on the hub's front edge, south at
    rotation 0, where everything goes out first."""
    shapes = build_junction(name)
    plate = Shape(name + "_plate")
    edge, y = FORK / 2, TOP + 0.004
    plate.box((0.0, y + 0.012, -edge + 0.1), (0.42, 0.024, 0.19), "gold_rim", chamfer=0.006)
    arrow_mark(plate, 0.0, -edge + 0.1, 0.0, -1.0, 0.16, 0.34, y + 0.025, "gold")
    shapes.append(plate)
    return shapes


def build_end(name):
    """The small end roller at the +z edge of a tile."""
    s = Shape(name)
    half = WIDTH / 2
    r, z = 0.14, HALF - 0.14
    y = TOP + RAIL_UP + 0.015 - r   # stands just proud of the rails, so it reads as a roller from above
    s.cyl((-half + 0.01, y, z), (half - 0.01, y, z), r, "peg", sides=10, chamfer=0.02)
    for sign in (-1.0, 1.0):
        s.cyl((sign * (half - 0.02), y, z), (sign * (half + 0.05), y, z), PEG_R + 0.015, "frame", sides=8, chamfer=0.01)
    return [s]


# Items: lying along z, nose to +z, standing on y = 0.


def build_wood(name):
    s = Shape(name)
    r = 0.105
    base = 0.016   # room for the rope under the bundle
    half = ITEM_LONG / 2
    for x, y in ((-r, r), (r, r), (0.0, r + r * math.sqrt(3))):
        y += base
        s.cyl((x, y, -half), (x, y, half), r, "bark", sides=8, chamfer=0.012)
        s.lathe((x, y, half - 0.001), (x, y, half + 0.002), [(0, r - 0.015), (1, r - 0.015)], "cut", sides=8, smooth=False)
        s.lathe((x, y, -half - 0.002), (x, y, -half + 0.001), [(0, r - 0.015), (1, r - 0.015)], "cut", sides=8, smooth=False)
    # Round the three trunks, in units of r: bottom, tangent to the top trunk, over the top, and back down.
    hull = [(-1.0, 0.0), (1.0, 0.0), (1.71, 0.29), (2.0, 1.0), (1.87, 1.5), (0.87, 3.23), (0.0, 3.73), (-0.87, 3.23), (-1.87, 1.5), (-2.0, 1.0), (-1.71, 0.29)]
    outline = [(x * r, y * r + base) for x, y in hull]
    for z in (-0.16, 0.16):
        s.band(outline, z, 0.05, 0.014, "rope")
    return [s]


def build_plank(name):
    s = Shape(name)
    t = 0.085
    for k, off in enumerate((0.0, 0.012, -0.01)):
        s.box((off, t * (k + 0.5), off * 0.8), (0.36, t - 0.006, ITEM_LONG - 0.02), "plank", chamfer=0.008)
    w, h = 0.2, t * 3
    outline = [(-w, 0.0), (-w, h), (w, h), (w, 0.0)]
    for z in (-0.16, 0.16):
        s.band(outline, z, 0.05, 0.012, "cut")
    return [s]


def lumps(name, parts, seed):
    s = Shape(name)
    rng = random.Random(seed)
    for centre, radius, colour in parts:
        s.lump(centre, radius, (1.0, 0.85, 1.05), colour, rng)
    return [s]


def build_stone(name):
    return lumps(name, [((-0.06, 0.16, -0.12), 0.2, "stone"), ((0.08, 0.15, 0.12), 0.18, "stone_dark"), ((-0.1, 0.3, 0.08), 0.13, "stone")], 3)


def build_coal(name):
    return lumps(name, [((0.06, 0.16, -0.12), 0.19, "coal"), ((-0.08, 0.16, 0.12), 0.2, "coal_light"), ((0.09, 0.3, 0.07), 0.13, "coal")], 7)


def build_ore(name, stud, seed):
    s = lumps(name, [((-0.05, 0.16, -0.12), 0.2, "stone_dark"), ((0.07, 0.16, 0.12), 0.19, "stone_dark"), ((-0.08, 0.31, 0.05), 0.12, stud)], seed)
    rng = random.Random(seed + 1)
    for centre in ((0.13, 0.25, -0.14), (-0.17, 0.2, -0.1), (0.17, 0.2, 0.2), (0.02, 0.28, 0.16)):
        s[0].lump(centre, 0.075, (1.0, 1.0, 1.0), stud, rng)
    return s


def build_ingots(name):
    s = Shape(name)
    for x, y in ((-0.12, 0.0), (0.12, 0.0), (0.0, 0.13)):
        low, top = (0.115, 0.285), (0.085, 0.25)
        verts = []
        for yy, (w, l) in ((y, low), (y + 0.13, top)):
            verts += [(x - w, yy, -l), (x + w, yy, -l), (x + w, yy, l), (x - w, yy, l)]
        s.add(verts, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "iron_dark")
    return [s]


def build_blocks(name):
    s = Shape(name)
    size = (0.36, 0.19, 0.285)      # three blocks, all the same: two side by side, one on top
    for y, z in ((0.095, -0.15), (0.095, 0.15), (0.29, 0.0)):
        s.box((0.0, y, z), size, "block", chamfer=0.018)
    return [s]


def build_pot(name, body, top):
    s = Shape(name)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.31, 0.0), [(0, 0.12), (0.3, 0.215), (0.65, 0.2), (1, 0.1)], body, sides=10)
    s.lathe((0.0, 0.3, 0.0), (0.0, 0.34, 0.0), [(0, 0.125), (1, 0.125)], "peg", sides=10)
    outline = [(math.cos(k * math.pi / 5) * 0.2, math.sin(k * math.pi / 5) * 0.2) for k in range(10)]
    strap = Shape("strap")
    strap.band(outline, 0.0, 0.04, 0.014, "rope")
    strap.v = [(x, z + 0.2, y) for x, y, z in strap.v]   # round the belly: the band is made round z, this stands it round y
    s.merge(strap, (0.0, 0.0, 0.0))
    s.lathe((0.0, 0.34, 0.0), (0.0, 0.42, 0.0), [(0, 0.08), (1, 0)], top, sides=6, smooth=False)
    return [s]


def build_arrow(name, head, feather, tip=None):
    """Five arrows tied. The colour says which: head and feathers carry the material."""
    s = Shape(name)
    half = ITEM_LONG / 2
    gap = 0.1
    rows = [(-gap, 0.06), (0.0, 0.06), (gap, 0.06), (-gap / 2, 0.06 + gap * 0.9), (gap / 2, 0.06 + gap * 0.9)]
    for x, y in rows:
        s.cyl((x, y, -half), (x, y, half - 0.1), 0.026, "cut", sides=6, chamfer=0.0)
        if tip:
            s.lathe((x, y, half - 0.11), (x, y, half - 0.04), [(0, 0.058), (1, 0.026)], head, sides=6, smooth=False)
            s.lathe((x, y, half - 0.04), (x, y, half), [(0, 0.026), (1, 0)], tip, sides=6, smooth=False)
        else:
            s.lathe((x, y, half - 0.11), (x, y, half), [(0, 0.058), (1, 0)], head, sides=6, smooth=False)
        s.box((x, y, -half + 0.08), (0.095, 0.014, 0.15), feather, chamfer=0.0)
        s.box((x, y, -half + 0.08), (0.014, 0.095, 0.15), feather, chamfer=0.0)
    w, h = gap + 0.04, 0.06 + gap * 0.9 + 0.04
    s.band([(-w, 0.0), (-w, 0.11), (-gap / 2 - 0.03, h), (gap / 2 + 0.03, h), (w, 0.11), (w, 0.0)], 0.03, 0.06, 0.012, "rope")
    return [s]


def build_crystal(name):
    s = Shape(name)
    shards = [((0.0, 0.0, -0.3), (0.0, 0.3, 0.3), 0.14, "crystal"), ((-0.1, 0.0, -0.12), (-0.17, 0.22, 0.18), 0.09, "crystal_light"), ((0.11, 0.0, -0.05), (0.18, 0.2, 0.24), 0.08, "crystal")]
    for a, b, r, colour in shards:
        # Lying down, pointing forward and a little up, so it reads from above.
        p0, p1 = Vector(a) + Vector((0, r, 0)), Vector(b) + Vector((0, r * 0.6, 0))
        s.lathe(p0, p1, [(0, 0), (0.28, r), (0.72, r * 0.85), (1, 0)], colour, sides=6, smooth=False)
    return [s]


# Machines: one tile each, open from every side (DESIGN.md, 7 Nov). A part that moves is its own mesh, built round its own
# pivot, and its object sits at that pivot, so world can spin or turn it. PIVOTS lists them, in game coordinates.

TABLE_WIDE = 1.3
BLADE_R = 0.42
BLADE_Y = BLADE_R          # the rim just clears the ground
DECK_Y = 1.55              # the tower's floor
FLAME_DECK = 1.3
CAT_DECK = 1.2              # the catapult's platform floor since 8 Nov (DESIGN.md "The stone picks", S4)
CAT_POST = 1.2              # its four poles, off the middle on each axis
BOW_ARC, BOW_FRONT, BOW_SPREAD, BOW_Y = 0.62, 0.42, math.radians(62), 0.375   # the bow's arc, from the bow's own origin


def limb_tip(arc, front, spread, y):
    """The right limb's tip of a bow lying flat, from the bow's origin; the left one is the same with x turned."""
    return (arc * math.sin(spread), y, front + arc * (math.cos(spread) - 1.0))


def bow_tip():
    return limb_tip(BOW_ARC, BOW_FRONT, BOW_SPREAD, BOW_Y)


POT_CHIMNEY = (0.3, 1.8, 0.45)   # the chimney's mouth on the pot maker, where feel puffs its smoke
MINE_ROPE = 0.52   # rope from the drum's side (y 0.92, z 0.1) down to the bucket's handle at y 0.40


TESLA_CROWN = 2.75   # the coil's joint: the middle of its crown, where the ball sits and the arcs start
PIVOTS = {
    "belt_junction_paddle": (0.0, TOP, 0.0),
    "belt_overflow_paddle": (0.0, TOP, 0.0),
    "saw_table_blade": (0.0, BLADE_Y, 0.0), "arrow_tower_bow": (0.0, DECK_Y, 0.0), "arrow_tower_quiver": (0.42, DECK_Y, -0.42),
    "lumber_camp_axe": (-0.3, 0.46, 0.3), "mine_windlass": (0.0, 0.92, 0.0), "mason_wheel": (0.0, BLADE_Y, 0.0),
    "unloader_crate": (0.0, 0.66, 0.08), "hearthfire_crystal": (0.0, 3.5, 0.0), "catapult_arm": (0.0, CAT_DECK + 0.52, 0.05), "catapult_turn": (0.0, CAT_DECK, 0.0), "catapult_stone": (0.0, CAT_DECK + 0.52, 0.05), "arrow_tower_bolt": (0.0, DECK_Y + BOW_Y, bow_tip()[2]),
    "arrow_tower_limb_l": (0.0, DECK_Y + BOW_Y, BOW_FRONT), "arrow_tower_limb_r": (0.0, DECK_Y + BOW_Y, BOW_FRONT),
    "arrow_tower_cord_l": (-bow_tip()[0], DECK_Y + BOW_Y, bow_tip()[2]), "arrow_tower_cord_r": (bow_tip()[0], DECK_Y + BOW_Y, bow_tip()[2]),
    "arrow_tower_nock": (0.0, DECK_Y + BOW_Y, bow_tip()[2]),
    "mine_rope": (0.0, 0.92, 0.1), "mine_bucket": (0.0, 0.92 - MINE_ROPE, 0.1), "catapult_winch": (0.0, CAT_DECK + 0.38, 0.58), "flame_tower_ball": (0.0, 2.68, 0.0),
    "frost_tower_shard": (0.0, 3.0, 0.0), "frost_tower_motes": (0.0, 3.0, 0.0), "tesla_tower_coil": (0.0, TESLA_CROWN, 0.0), "holy_tower_light": (0.0, 1.74, 0.0),  # HOLY_TOP - 0.36, the bell's mouth
    "tesla_tower_spark_1": (0.0, TESLA_CROWN, 0.0), "tesla_tower_spark_2": (0.0, TESLA_CROWN, 0.0), "tesla_tower_spark_3": (0.0, TESLA_CROWN, 0.0),
    "flame_tower_fire": (0.0, 2.68, 0.0), "flame_tower_breath": (0.0, 2.68, 0.0),
    "frost_tower_crystal": (0.0, 3.0, 0.0), "gate_bar": (0.0, 0.95, -1.34),
    "forge_hammer": (0.0, 1.72, -0.5), "forge_fire": (0.0, 0.47, 0.5), "kiln_fire": (0.0, 0.17, -0.72), "pot_maker_fire": (0.0, 0.11, -0.2), "pot_maker_chimney": POT_CHIMNEY,
    "outpost_fire": (0.42, 0.07, -0.42), "outpost_light": (0.86, 1.86, 0.5), "combiner_vise": (0.17, 0.74, 0.0),
}


TABLE_LONG = 1.98          # the saw and mason tables keep their two metre length, in the middle of a 3 by 3 deck


# A variant whose part sits elsewhere than the oak model's: the stone gate's bar hinges on its south pillar's inner face.
STONE_GATE_HINGE = 0.86     # 1.5 - 0.34 - 0.3, the south pillar's inner face
VARIANT_PIVOTS = {"gate_stone": {"gate_bar": (0.0, 0.95, -STONE_GATE_HINGE)}}


# Parts that move with another part: the glb holds them as its child node, at its origin.
CHILDREN = {"arrow_tower_limb_l": "arrow_tower_bow", "arrow_tower_limb_r": "arrow_tower_bow",
            "arrow_tower_cord_l": "arrow_tower_limb_l", "arrow_tower_cord_r": "arrow_tower_limb_r",
            "arrow_tower_nock": "arrow_tower_bow", "arrow_tower_bolt": "arrow_tower_nock", "catapult_stone": "catapult_arm",
            "catapult_arm": "catapult_turn", "catapult_winch": "catapult_turn"}
# Joints with no mesh of their own: an empty node at the pivot, for world to move.
EMPTIES = {"arrow_tower_nock": "arrow_tower", "pot_maker_chimney": "pot_maker"}


def table_frame(name, slot, across=False):
    """The long table on the maker axis, items riding along z. Its slot runs along z (the saw since 8 Nov evening: the
    blade stands along the path and the log runs into it lengthwise), or across x."""
    t = Shape(name + "_frame")
    half = TABLE_WIDE / 2
    top_y, thick = TOP - 0.06, 0.12
    wide = half - slot
    for sign in (-1.0, 1.0):
        if across:
            long = TABLE_LONG / 2 - slot
            t.box((0.0, top_y, sign * (slot + long / 2)), (TABLE_WIDE, thick, long), "table", chamfer=0.012)
            t.box((sign * (BLADE_R + 0.03 + (half - BLADE_R - 0.03) / 2), top_y, 0.0), (half - BLADE_R - 0.03, thick, slot * 2 + 0.01), "table", chamfer=0.0)
        else:
            t.box((sign * (slot + wide / 2), top_y, 0.0), (wide, thick, TABLE_LONG), "table", chamfer=0.012)
            t.box((0.0, top_y, sign * 0.82), (slot * 2 + 0.01, thick, 0.34), "table", chamfer=0.0)   # closes the slot at each end
        t.box((sign * (half + 0.03), RAIL_LOW + 0.03, 0.0), (0.06, 0.12, TABLE_LONG - 0.02), "frame", chamfer=0.012)
    t.box((0.0, RAIL_LOW - 0.01, 0.0), (TABLE_WIDE, 0.1, TABLE_LONG), "frame", chamfer=0.0)
    for x in (-half + 0.13, half - 0.13):
        for z in (-0.8, 0.8):
            t.cyl((x, 0.0, z), (x, RAIL_LOW, z), 0.1, "frame")
            sign = 1.0 if x > 0 else -1.0
            t.cyl((sign * (half + 0.05), RAIL_LOW + 0.03, z), (sign * (half + 0.1), RAIL_LOW + 0.03, z), PEG_R + 0.01, "peg", chamfer=0.01)
    return t


def build_saw_table(name, stone=False):
    t = table_frame(name, 0.05)
    maker_deck(t, stone)
    b = Shape(name + "_blade")     # along the items' path (8 Nov evening), round its axle across it: spin it about local x, positive turns the top teeth toward the incoming log (+z)
    teeth = 12
    ring = []
    for k in range(teeth):
        a = 2 * math.pi * k / teeth
        step = 2 * math.pi / teeth
        ring += [(a, BLADE_R), (a + step * 0.12, BLADE_R * 0.84), (a + step * 0.88, BLADE_R * 0.84)]
    half_t = 0.022
    verts = [(sign * half_t, math.sin(a) * r, math.cos(a) * r) for sign in (-1.0, 1.0) for a, r in ring]
    m = len(ring)
    faces = [tuple(range(m)), tuple(range(m, 2 * m))] + [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)]
    b.add(verts, faces, "iron")
    b.cyl((-0.05, 0.0, 0.0), (0.05, 0.0, 0.0), 0.11, "peg", sides=10, chamfer=0.012)
    return [t, b]


def build_rack(name, stone=False):
    r = Shape(name + "_frame")
    if stone:                # row A, 8 Nov: the rack stands on a cut stone floor
        flagstones(r, 0.0, 0.0, 3.9, 3.4, 0.06, 0.06, 5, 4)
    px, pz = 1.75, 1.45      # four tiles a side since the grid was halved (8 Nov): a 4 by 4 storehouse
    high = 2.1
    for x in (-px, px):
        for z in (-pz, pz):
            r.cyl((x, 0.0, z), (x, high, z), 0.09, "frame", sides=10, chamfer=0.03)
    for y in (0.3, 1.0, 1.7):
        for z in (-pz, pz):
            r.box((0.0, y, z), (px * 2 + 0.04, 0.09, 0.07), "frame", chamfer=0.012)
            sign = 1.0 if z > 0 else -1.0
            for x in (-px, px):
                r.cyl((x, y, sign * (pz + 0.06)), (x, y, sign * (pz + 0.115)), PEG_R + 0.012, "peg", chamfer=0.01)
        for x in (-px, px):
            r.box((x, y, 0.0), (0.07, 0.09, pz * 2), "frame", chamfer=0.012)
        boards = 9
        step = pz * 2 / boards
        for k in range(boards):
            r.box((0.0, y + 0.045, -pz + step * (k + 0.5)), (px * 2 - 0.06, 0.05, step - 0.03), "table", chamfer=0.006)
        for x in (-px / 3, px / 3):
            r.cyl((x, 0.0, -pz), (x, y, -pz), 0.06, "frame", sides=8, chamfer=0.0)
            r.cyl((x, 0.0, pz), (x, y, pz), 0.06, "frame", sides=8, chamfer=0.0)

    g = Shape(name + "_goods")     # apart from the frame, so a rack can stand empty
    wood = build_wood("x")[0]
    planks = build_plank("x")[0]
    base = 0.07
    for y, left, right in ((1.7, "logs", "plank"), (1.0, "bundle", "bundle"), (0.3, "plank", "coal")):
        for x, what in ((-1.2, left), (-0.4, right), (0.4, left), (1.2, right)):
            if what == "bundle":
                g.merge(wood, (x, y + base, 0.0))
                continue
            g.crate(x, y + base, 0.0, 0.62, 0.72, 0.26)
            floor = y + base + 0.06
            if what == "plank":
                g.merge(planks, (x, floor, 0.0))
            elif what == "logs":
                for dx, dz in ((-0.14, -0.15), (0.13, -0.17), (-0.13, 0.15), (0.14, 0.14)):
                    g.cyl((x + dx, floor, dz), (x + dx, floor + 0.21, dz), 0.1, "bark", chamfer=0.0, cap_colour=None)
                    g.lathe((x + dx, floor + 0.209, dz), (x + dx, floor + 0.213, dz), [(0, 0.085), (1, 0.085)], "cut", sides=8, smooth=False)
            else:
                rng = random.Random(9)
                for dx, dz in ((-0.14, -0.16), (0.14, -0.14), (0.0, 0.14)):
                    g.lump((x + dx, floor + 0.1, dz), 0.14, (1.0, 0.9, 1.0), "coal", rng)
    return [r, g]


MORTAR_GAP = 0.03


def masonry(s, cx, cz, wide, deep, y0, y1, course=0.28, block=0.5):
    """A solid block of cut stone: a dark mortar core and courses of light blocks with thin gaps between them, so the
    mortar shows as lines. Courses take turns lying across x and across z, so every face shows joints."""
    gap = MORTAR_GAP
    s.box((cx, (y0 + y1) / 2, cz), (wide - 0.05, y1 - y0 - 0.01, deep - 0.05), "mortar", chamfer=0.0)
    n = max(1, round((y1 - y0) / course))
    h = (y1 - y0) / n
    for i in range(n):
        yc, hh = y0 + h * (i + 0.5), h - gap
        across_x = i % 2 == 0
        span = wide if across_x else deep
        k = max(1, round(span / block))
        step = span / k
        for j in range(k):
            off = -span / 2 + step * (j + 0.5)
            colour = "cut_stone_dark" if (i + 2 * j) % 3 == 0 else "cut_stone"
            if across_x:
                s.box((cx + off, yc, cz), (step - gap, hh, deep), colour, chamfer=0.025)
            else:
                s.box((cx, yc, cz + off), (wide, hh, step - gap), colour, chamfer=0.025)


def flagstones(s, cx, cz, wide, deep, top, thick, nx, nz):
    """A floor of cut stone slabs on a mortar bed, its top at this height. Every other row is shifted half a slab."""
    gap = MORTAR_GAP
    s.box((cx, top - thick / 2 - 0.005, cz), (wide - 0.02, thick - 0.01, deep - 0.02), "mortar", chamfer=0.0)
    sx, sz = wide / nx, deep / nz
    for r in range(nz):
        z = cz - deep / 2 + sz * (r + 0.5)
        cuts = [-wide / 2 + sx * j for j in range(nx + 1)] if r % 2 == 0 else [-wide / 2] + [-wide / 2 + sx * (j + 0.5) for j in range(nx)] + [wide / 2]
        for j, (a, b) in enumerate(zip(cuts, cuts[1:])):
            colour = "cut_stone_dark" if (r + j) % 3 == 1 else "cut_stone"
            s.box((cx + (a + b) / 2, top - thick / 2, z), (b - a - gap, thick, sz - gap), colour, chamfer=0.015)


def tower_base(name, deck, top, stone=False):
    """The wooden tower: four round posts, X braces, a plank floor at this height, posts up to top. In stone (option D,
    8 Nov) the body under the floor is a solid stone tower with a door, and only the floor and the posts above it stay oak."""
    if stone:
        return stone_tower_base(name, deck, top)
    t = Shape(name + "_frame")
    p = 0.68
    posts = [(-p, -p), (p, -p), (p, p), (-p, p)]
    for x, z in posts:
        t.cyl((x, 0.0, z), (x, top, z), 0.11, "frame", sides=10, chamfer=0.03)
    for a, b in zip(posts, posts[1:] + posts[:1]):
        t.beam((a[0], 0.3, a[1]), (b[0], deck - 0.3, b[1]), 0.07, "frame")
        t.beam((b[0], 0.3, b[1]), (a[0], deck - 0.3, a[1]), 0.07, "frame")
        t.beam((a[0], deck / 2, a[1]), (b[0], deck / 2, b[1]), 0.07, "frame")
    t.box((0.0, deck - 0.13, 0.0), (1.7, 0.18, 1.7), "frame", chamfer=0.015)
    for k in (-1, 0, 1):
        t.box((k * 0.46, deck - 0.02, 0.0), (0.44, 0.05, 1.62), "table", chamfer=0.008)
    for x, z in posts:
        for dx, dz in ((1.0 if x > 0 else -1.0, 0.0), (0.0, 1.0 if z > 0 else -1.0)):
            a = (x + dx * 0.1, deck - 0.13, z + dz * 0.1)
            b = (x + dx * 0.15, deck - 0.13, z + dz * 0.15)
            t.cyl(a, b, PEG_R + 0.015, "peg", chamfer=0.01)
    return t


def stone_body(t, top, wide=1.5, door=True):
    """The lower body of a stone tower: a wider plinth course, the cut stone body up to top, a plank door facing south."""
    t.box((0.0, 0.1, 0.0), (wide + 0.2, 0.2, wide + 0.2), "cut_stone_dark", chamfer=0.035)
    masonry(t, 0.0, 0.0, wide, wide, 0.2, top)
    t.box((0.0, top + 0.03, 0.0), (wide + 0.08, 0.06, wide + 0.08), "cut_stone", chamfer=0.02)   # a cap course under the oak
    if door:
        h = min(0.72, top - 0.35)
        t.box((0.0, 0.2 + h / 2, -wide / 2 - 0.015), (0.4, h, 0.05), "peg", chamfer=0.01)
        for y in (0.2 + h * 0.3, 0.2 + h * 0.75):
            t.box((0.0, y, -wide / 2 - 0.045), (0.44, 0.04, 0.02), "iron_dark", chamfer=0.0)


def stone_tower_base(name, deck, top):
    t = Shape(name + "_frame")
    body = deck - 0.28
    stone_body(t, body)
    p = 0.68
    posts = [(-p, -p), (p, -p), (p, p), (-p, p)]
    for x, z in posts:
        t.cyl((x, body + 0.06, z), (x, top, z), 0.11, "frame", sides=10, chamfer=0.03)
    t.box((0.0, deck - 0.13, 0.0), (1.7, 0.18, 1.7), "frame", chamfer=0.015)
    for k in (-1, 0, 1):
        t.box((k * 0.46, deck - 0.02, 0.0), (0.44, 0.05, 1.62), "table", chamfer=0.008)
    for x, z in posts:
        for dx, dz in ((1.0 if x > 0 else -1.0, 0.0), (0.0, 1.0 if z > 0 else -1.0)):
            t.cyl((x + dx * 0.1, deck - 0.13, z + dz * 0.1), (x + dx * 0.15, deck - 0.13, z + dz * 0.15), PEG_R + 0.015, "peg", chamfer=0.01)
    return t


def build_tower(name, stone=False):
    t = tower_base(name, DECK_Y, DECK_Y + 0.42, stone)
    # The arrow bundle in its crate is its own node (11 Nov, shift-world): world hides it and feel's ammo rack stands on it.
    q = Shape(name + "_quiver")    # built round its pivot, the crate's floor middle (PIVOTS)
    q.crate(0.0, 0.0, 0.0, 0.34, 0.34, 0.2)
    for x, z in ((-0.08, -0.08), (0.08, -0.08), (-0.08, 0.08), (0.08, 0.08)):
        q.cyl((x, 0.06, z), (x, 0.62, z), 0.02, "cut", sides=6, chamfer=0.0)
        q.box((x, 0.54, z), (0.09, 0.15, 0.014), "plank", chamfer=0.0)
        q.box((x, 0.54, z), (0.014, 0.15, 0.09), "plank", chamfer=0.0)

    b = Shape(name + "_bow")       # round the middle of the floor: turn it about local y to aim. It shoots along +z.
    b.lathe((0.0, 0.0, 0.0), (0.0, 0.08, 0.0), [(0, 0.26), (1, 0.22)], "peg", sides=10)
    b.box((0.0, 0.2, 0.0), (0.18, 0.26, 0.26), "peg", chamfer=0.02)
    b.box((0.0, 0.37, 0.08), (0.14, 0.09, 0.9), "frame", chamfer=0.015)
    b.box((0.0, BOW_Y, BOW_FRONT - 0.02), (0.1, 0.12, 0.08), "peg", chamfer=0.01)     # the grip block the limbs are pinned in
    shapes = [t, q, b]
    for side, a0, a1 in (("l", -BOW_SPREAD, 0.0), ("r", 0.0, BOW_SPREAD)):
        def half(u, a0=a0, a1=a1):
            a = a0 + (a1 - a0) * u
            return (BOW_ARC * math.sin(a), 0.0, BOW_ARC * (math.cos(a) - 1.0)), (math.cos(a), 0.0, -math.sin(a))
        limb = Shape(f"{name}_limb_{side}")   # pinned at the grip: turn it a little about local y to bend it on the draw
        limb.sweep(half, 5, -0.04, 0.04, -0.045, 0.045, "bark", chamfer=0.012)   # 17 Nov (feel): an oak bow, like the wooden ballista
        cord = Shape(f"{name}_cord_{side}")   # tied at its limb's tip (its origin), running to the middle: point it at the nock
        sign = 1.0 if side == "l" else -1.0
        cord.cyl((0.0, 0.0, 0.0), (sign * bow_tip()[0], 0.0, 0.0), 0.012, "rope", sides=6, chamfer=0.0)
        cord.lathe((-sign * 0.02, 0.0, 0.0), (sign * 0.03, 0.0, 0.0), [(0, 0.025), (1, 0.025)], "rope", sides=6, smooth=False)  # the knot
        shapes += [limb, cord]
    d = Shape(name + "_bolt")      # child of the nock, its tail in the nock: it rides the draw. Hide it on the shot.
    d.cyl((0.0, 0.065, 0.0), (0.0, 0.065, 0.58), 0.022, "cut", sides=6, chamfer=0.0)
    d.lathe((0.0, 0.065, 0.57), (0.0, 0.065, 0.7), [(0, 0.05), (1, 0)], "iron", sides=6, smooth=False)
    d.box((0.0, 0.03, 0.0), (0.05, 0.05, 0.04), "peg", chamfer=0.0)      # the nock block on the bolt's tail, on the string
    return shapes + [d]


def bench(s, wide, deep, top):
    """A work bench: a thick top on an apron, four chunky legs, a peg at each leg."""
    s.box((0.0, top - 0.05, 0.0), (wide, 0.1, deep), "table", chamfer=0.012)
    s.box((0.0, top - 0.16, 0.0), (wide - 0.08, 0.12, deep - 0.08), "frame", chamfer=0.01)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            x, z = sx * (wide / 2 - 0.12), sz * (deep / 2 - 0.12)
            s.cyl((x, 0.0, z), (x, top - 0.1, z), 0.09, "frame")
            s.cyl((sx * (wide / 2 - 0.05), top - 0.16, z), (sx * (wide / 2 + 0.02), top - 0.16, z), PEG_R + 0.01, "peg", chamfer=0.01)


def stump(s, x, z, r, high):
    s.cyl((x, 0.0, z), (x, high, z), r, "bark", sides=10, chamfer=0.015)
    s.lathe((x, high - 0.002, z), (x, high + 0.002, z), [(0, r - 0.022), (1, r - 0.022)], "cut", sides=10, smooth=False)


def flames(s, spots):
    for x, y, z, r, high in spots:
        s.lathe((x, y, z), (x, y + high, z), [(0, r), (0.4, r * 0.8), (1, 0)], "flame", sides=6, smooth=False)
        s.lathe((x, y, z), (x, y + high * 0.55, z), [(0, r * 0.55), (1, 0)], "flame_light", sides=6, smooth=False)


MAKER = 3.0                # the makers and the catapult stand on 3 by 3 tiles since the grid was halved (8 Nov)


def mouth_path(direction):
    """A belt mouth: from the deck's edge in to the working part, along one side's middle."""
    dx, dz = direction
    far, near = MAKER / 2, MAKER / 2 - 0.5

    def path(u):
        d = far + (near - far) * u
        return (dx * d, 0.0, dz * d), (-dx, 0.0, -dz)
    return path


def maker_deck(s, stone=False):
    """The 3 by 3 floor every maker stands on: a low plank deck, a short post with a peg at each corner, and a belt
    mouth in the middle of each side (two rails and a plank lip at belt height), where a belt meets it. In stone (row A,
    8 Nov) the deck is cut stone flagstones at the same height; posts, rails and mouths stay oak."""
    edge = MAKER / 2
    if stone:
        flagstones(s, 0.0, 0.0, MAKER - 0.06, MAKER - 0.06, 0.071, 0.071, 4, 4)
    else:
        s.box((0.0, 0.03, 0.0), (MAKER - 0.06, 0.06, MAKER - 0.06), "frame", chamfer=0.01)
        for k in (-1, 0, 1):
            s.box((k * 0.96, 0.065, 0.0), (0.92, 0.012, MAKER - 0.16), "table", chamfer=0.004)
    c = edge - 0.1
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            s.cyl((sx * c, 0.0, sz * c), (sx * c, 0.42, sz * c), 0.08, "frame", sides=8, chamfer=0.02)
            s.cyl((sx * c, 0.3, sz * (c + 0.06)), (sx * c, 0.3, sz * (c + 0.1)), PEG_R, "peg", sides=6, chamfer=0.0)
    for direction in (JUNCTION_SIDES["n"], JUNCTION_SIDES["s"]):   # in at the back, out at the front (8 Nov)
        path = mouth_path(direction)
        rails(s, path, 1)
        (x, _, z), _ = path(0.5)
        s.box((x, TOP - 0.02, z), (0.5 if direction[0] else WIDTH - 2 * RAIL, 0.02, WIDTH - 2 * RAIL if direction[0] else 0.5), "slat", chamfer=0.0)


def build_lumber_camp(name, stone=False):
    s = Shape(name + "_frame")
    if stone:                # a thin cut stone pad under the yard
        flagstones(s, 0.0, 0.0, 1.94, 1.94, 0.03, 0.03, 3, 3)
    stump(s, -0.3, 0.3, 0.34, 0.46)
    stump(s, 0.5, 0.62, 0.2, 0.22)
    wood = build_wood("x")[0]
    for x, y in ((0.22, 0.0), (0.66, 0.0), (0.44, 0.4)):
        s.merge(wood, (x, y, -0.45))

    a = Shape(name + "_axe")       # its head is bitten into the block: rock it about local x to chop
    a.box((0.0, 0.04, 0.03), (0.05, 0.2, 0.24), "iron", chamfer=0.008)
    a.cyl((0.0, 0.0, 0.0), (0.0, 0.66, -0.24), 0.03, "cut", sides=6, chamfer=0.0)
    return [s, a]


def build_mine(name, stone=False):
    s = Shape(name + "_frame")
    if stone:                # a thin cut stone pad round the shaft
        flagstones(s, 0.0, 0.0, 1.94, 1.94, 0.03, 0.03, 3, 3)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.07, 0.0), [(0, 0.9), (1, 0.84)], "stone_dark", sides=12, smooth=False)
    s.lathe((0.0, 0.069, 0.0), (0.0, 0.074, 0.0), [(0, 0.42), (1, 0.42)], "coal", sides=12, smooth=False)
    rng = random.Random(17)
    for k in range(9):
        a = 2 * math.pi * (k + 0.3) / 9
        colour = "stone" if k % 2 else "stone_dark"
        s.lump((math.cos(a) * 0.66, 0.26, math.sin(a) * 0.66), rng.uniform(0.2, 0.25), (1.0, 0.85, 1.0), colour, rng)
    high = 0.92
    for sign in (-1.0, 1.0):
        x = sign * 0.62
        s.beam((x, 0.08, -0.3), (x, high + 0.04, 0.0), 0.08, "frame")
        s.beam((x, 0.08, 0.3), (x, high + 0.04, 0.0), 0.08, "frame")
        s.cyl((x - 0.05, high, 0.0), (x + 0.05, high, 0.0), PEG_R + 0.03, "peg", chamfer=0.01)

    s.beam((0.8, 0.06, -0.8), (0.42, 0.6, -0.62), 0.035, "cut")        # the pick, leaning on the rocks
    s.box((0.42, 0.62, -0.62), (0.38, 0.07, 0.07), "iron", chamfer=0.01, turn=0.4)

    w = Shape(name + "_windlass")  # round its axle: spin it about local x
    w.cyl((-0.6, 0.0, 0.0), (0.6, 0.0, 0.0), 0.06, "frame", sides=8, chamfer=0.0)
    w.cyl((-0.2, 0.0, 0.0), (0.2, 0.0, 0.0), 0.1, "rope", sides=8, chamfer=0.012)
    w.beam((0.74, 0.0, 0.0), (0.74, 0.26, 0.0), 0.04, "frame")
    w.cyl((0.58, 0.0, 0.0), (0.76, 0.0, 0.0), 0.04, "frame", sides=6, chamfer=0.0)
    w.cyl((0.74, 0.26, 0.0), (0.92, 0.26, 0.0), 0.035, "peg", sides=6, chamfer=0.0)
    rope = Shape(name + "_rope")   # tied to the drum's side, hanging straight down: scale local y as the drum winds it in
    rope.cyl((0.0, 0.0, 0.0), (0.0, -MINE_ROPE, 0.0), 0.012, "rope", sides=4, chamfer=0.0)
    bucket = Shape(name + "_bucket")   # on the rope's end (its origin, the handle): raise it as the drum turns
    bucket.beam((-0.1, -0.04, 0.0), (0.0, 0.0, 0.0), 0.012, "iron_dark")
    bucket.beam((0.1, -0.04, 0.0), (0.0, 0.0, 0.0), 0.012, "iron_dark")
    bucket.lathe((0.0, -0.24, 0.0), (0.0, -0.04, 0.0), [(0, 0.1), (1, 0.14)], "frame", sides=8)
    return [s, w, rope, bucket]


def build_mason(name, stone=False):
    t = table_frame(name, 0.14)
    maker_deck(t, stone)
    for sign in (-1.0, 1.0):
        t.box((sign * 0.2, 0.34, 0.0), (0.09, 0.32, 0.16), "frame", chamfer=0.012)
    t.merge(build_stone("x")[0], (-0.42, TOP, 0.66))
    t.merge(build_blocks("x")[0], (0.42, TOP, -0.66))

    w = Shape(name + "_wheel")     # round its axle: spin it about local x. The crank turns with it.
    r = BLADE_R
    w.lathe((-0.1, 0.0, 0.0), (0.1, 0.0, 0.0), [(0, r - 0.04), (0.15, r), (0.85, r), (1, r - 0.04)], "stone", sides=14)
    w.cyl((-0.13, 0.0, 0.0), (0.13, 0.0, 0.0), 0.1, "peg", sides=8, chamfer=0.012)
    w.cyl((-0.26, 0.0, 0.0), (0.74, 0.0, 0.0), 0.035, "iron", sides=6, chamfer=0.0)
    w.beam((0.74, 0.0, 0.0), (0.74, 0.26, 0.0), 0.04, "frame")
    w.cyl((0.74, 0.26, 0.0), (0.9, 0.26, 0.0), 0.035, "peg", sides=6, chamfer=0.0)
    return [t, w]


FORGE_HEARTH, FORGE_ANVIL = 0.5, -0.5   # z of the hearth (the back, where ore comes in) and the anvil (the front)


def build_forge(name, stone=False):
    s = Shape(name + "_frame")
    maker_deck(s, stone)
    hz, az = FORGE_HEARTH, FORGE_ANVIL
    s.box((0.0, 0.23, hz), (1.4, 0.46, 0.84), "stone_dark", chamfer=0.03)
    s.box((0.0, 0.47, hz), (1.12, 0.04, 0.62), "coal", chamfer=0.01)
    rng = random.Random(23)
    for x in (-0.4, 0.0, 0.4):
        s.lump((x, 0.5, hz + rng.uniform(-0.08, 0.08)), 0.11, (1.0, 0.6, 1.0), "coal_light", rng)
    stump(s, 0.0, az, 0.26, 0.3)
    s.box((0.0, 0.36, az), (0.34, 0.1, 0.22), "iron_dark", chamfer=0.012)
    s.box((0.0, 0.46, az), (0.2, 0.12, 0.14), "iron_dark", chamfer=0.0)
    s.box((0.0, 0.57, az), (0.5, 0.1, 0.24), "iron_dark", chamfer=0.012)
    s.lathe((0.25, 0.57, az), (0.5, 0.57, az), [(0, 0.05), (1, 0)], "iron_dark", sides=6, smooth=False)
    for sign in (-1.0, 1.0):
        x = sign * 0.84
        s.cyl((x, 0.0, az), (x, 1.85, az), 0.09, "frame", sides=10, chamfer=0.03)
        s.beam((x, 0.07, az - 0.55), (x, 0.9, az), 0.06, "frame")
        s.cyl((x, 1.72, az - 0.09), (x, 1.72, az - 0.15), PEG_R + 0.012, "peg", chamfer=0.01)
    s.box((0.0, 1.72, az), (1.8, 0.11, 0.11), "frame", chamfer=0.015)

    f = Shape(name + "_fire")      # scale it to make it breathe
    flames(f, [(-0.3, 0.0, 0.02, 0.13, 0.36), (0.0, 0.0, -0.06, 0.16, 0.48), (0.3, 0.0, 0.05, 0.12, 0.32)])

    h = Shape(name + "_hammer")    # hangs from the beam over the anvil: swing it about local z, down onto the anvil
    h.cyl((0.0, 0.0, 0.0), (0.0, -0.8, 0.0), 0.03, "cut", sides=6, chamfer=0.0)
    h.box((0.0, -0.84, 0.0), (0.32, 0.17, 0.17), "iron_dark", chamfer=0.014)
    return [s, f, h]


def build_kiln(name, stone=False):
    s = Shape(name + "_frame")
    maker_deck(s, stone)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.17, 0.0), [(0, 0.92), (1, 0.86)], "stone", sides=12, smooth=False)
    s.lathe((0.0, 0.17, 0.0), (0.0, 1.24, 0.0), [(0, 0.8), (0.4, 0.76), (0.75, 0.52), (1, 0.24)], "clay", sides=12)
    s.lathe((0.0, 1.2, 0.0), (0.0, 1.34, 0.0), [(0, 0.27), (1, 0.25)], "clay_dark", sides=10, smooth=False)
    s.lathe((0.0, 1.335, 0.0), (0.0, 1.342, 0.0), [(0, 0.18), (1, 0.18)], "coal", sides=10, smooth=False)

    def arch(r, y):
        return [(-r, y)] + [(math.cos(math.pi * k / 8) * -r, y + math.sin(math.pi * k / 8) * r + 0.1) for k in range(0, 9)] + [(r, y)]

    s.prism(arch(0.4, 0.17), -0.8, -0.55, "clay_dark")
    s.prism(arch(0.3, 0.17), -0.83, -0.6, "coal")
    stump(s, 0.76, -0.76, 0.17, 0.3)
    s.merge(build_crystal("x")[0], (0.72, 0.3, -0.7))
    s.ramp(1.05, TOP, 0.8, 0.55, 0.36, 0.04, "table")          # the chute: items ride up from the back mouth to the hatch
    s.box((0.0, 0.62, 0.76), (0.32, 0.24, 0.06), "coal", chamfer=0.0)

    f = Shape(name + "_fire")      # scale it to make it breathe
    flames(f, [(-0.13, 0.0, -0.07, 0.1, 0.26), (0.03, 0.0, -0.1, 0.13, 0.36), (0.17, 0.0, -0.08, 0.09, 0.22)])
    return [s, f]


def build_combiner(name, stone=False):
    s = Shape(name + "_frame")
    maker_deck(s, stone)
    top = 0.55
    bench(s, 1.7, 1.5, top)
    s.box((0.0, top + 0.05, 0.0), (0.74, 0.1, 0.34), "iron_dark", chamfer=0.012)
    s.box((-0.17, top + 0.19, 0.0), (0.1, 0.2, 0.34), "iron", chamfer=0.012)
    s.cyl((0.0, top + 0.26, 0.38), (0.0, top + 0.26, -0.3), 0.028, "cut", sides=6, chamfer=0.0)   # the arrow it grips, pointing out the front
    s.lathe((0.0, top + 0.26, -0.29), (0.0, top + 0.26, -0.42), [(0, 0.06), (1, 0)], "stone", sides=6, smooth=False)
    s.box((0.0, top + 0.26, 0.3), (0.1, 0.014, 0.16), "plank", chamfer=0.0)
    s.box((0.0, top + 0.26, 0.3), (0.014, 0.1, 0.16), "plank", chamfer=0.0)
    s.merge(build_plank("x")[0], (-0.52, top, 0.34))
    s.merge(build_stone("x")[0], (0.52, top, 0.34))
    s.merge(build_arrow("x", "frame", "plank")[0], (-0.52, top, -0.42))

    v = Shape(name + "_vise")      # the moving jaw: slide it along local x to grip. Its screw and bar come with it.
    v.box((0.0, 0.0, 0.0), (0.1, 0.2, 0.34), "iron", chamfer=0.012)
    v.cyl((0.04, 0.0, 0.0), (0.62, 0.0, 0.0), 0.03, "iron_dark", sides=6, chamfer=0.0)
    v.beam((0.62, -0.16, 0.0), (0.62, 0.16, 0.0), 0.025, "peg")
    return [s, v]


def build_pot_maker(name, stone=False):
    """The pot maker on the maker axis (8 Nov): stone and coal or lapis ride in at the back wall, up a chute into a clay
    furnace with a chimney, and the finished pots stand on a bench at the front by the out mouth."""
    s = Shape(name + "_frame")
    maker_deck(s, stone)
    for sign in (-1.0, 1.0):                   # the back wall, open in the middle for the belt
        s.box((sign * 0.92, 0.36, 1.12), (0.74, 0.6, 0.18), "clay", chamfer=0.03)
        s.box((sign * 0.92, 0.69, 1.12), (0.8, 0.06, 0.24), "frame", chamfer=0.012)
    s.ramp(1.05, TOP, 0.68, 0.62, 0.36, 0.04, "table")        # the chute up to the furnace's back hatch
    s.box((0.0, 0.42, 0.25), (1.0, 0.76, 0.84), "clay", chamfer=0.06)
    s.box((0.0, 0.83, 0.25), (1.08, 0.08, 0.92), "clay_dark", chamfer=0.02)
    s.box((0.0, 0.6, 0.68), (0.3, 0.2, 0.04), "coal", chamfer=0.0)

    def arch(r, y):
        return [(-r, y)] + [(math.cos(math.pi * k / 8) * -r, y + math.sin(math.pi * k / 8) * r + 0.08) for k in range(0, 9)] + [(r, y)]

    s.prism(arch(0.24, 0.1), -0.19, -0.16, "clay_dark")       # the fire mouth, facing the camera
    s.prism(arch(0.18, 0.1), -0.2, -0.17, "coal")
    cx, cz = POT_CHIMNEY[0], POT_CHIMNEY[2]
    s.cyl((cx, 0.85, cz), (cx, POT_CHIMNEY[1] - 0.07, cz), 0.12, "clay_dark", sides=8, chamfer=0.0)
    s.lathe((cx, POT_CHIMNEY[1] - 0.09, cz), (cx, POT_CHIMNEY[1], cz), [(0, 0.16), (1, 0.16)], "clay", sides=8, smooth=False)
    rng = random.Random(53)
    s.lump((-0.88, 0.2, 0.55), 0.17, (1.0, 0.85, 1.0), "stone", rng)       # what it is fed: stone, coal, lapis
    s.lump((0.85, 0.18, 0.55), 0.15, (1.0, 0.85, 1.0), "coal", rng)
    s.lump((0.85, 0.18, 0.82), 0.1, (1.0, 0.85, 1.0), "lapis", rng)
    for sign in (-1.0, 1.0):                   # a bench either side of the front lane, a finished pot on each
        bx = sign * 0.8
        s.box((bx, 0.5, -0.72), (0.56, 0.07, 0.42), "table", chamfer=0.01)
        for dx in (-0.2, 0.2):
            for sz in (-0.86, -0.58):
                s.cyl((bx + dx, 0.0, sz), (bx + dx, 0.47, sz), 0.05, "frame", sides=6, chamfer=0.0)
    s.merge(build_pot("x", "pot_red", "flame")[0], (-0.8, 0.535, -0.72))
    s.merge(build_pot("x", "pot_teal", "crystal_light")[0], (0.8, 0.535, -0.72))

    f = Shape(name + "_fire")      # in the fire mouth: scale it to make it breathe
    flames(f, [(-0.08, 0.0, 0.0, 0.08, 0.2), (0.07, 0.0, 0.02, 0.07, 0.16)])
    return [s, f]


OUTPOST_FIRE = (0.42, 0.07, -0.42)
OUTPOST_LANTERN = (0.86, 1.86, 0.5)


def build_outpost(name, stone=False):
    """A small camp out in the dark, 2 by 2: a plank deck (cut stone in the upgrade), a canvas tent open to the south, a
    campfire in a ring of stones, and a lookout pole with a lantern that lights the circle."""
    s = Shape(name + "_frame")
    if stone:
        flagstones(s, 0.0, 0.0, 1.9, 1.9, 0.07, 0.07, 3, 3)
    else:
        s.box((0.0, 0.03, 0.0), (1.9, 0.06, 1.9), "frame", chamfer=0.01)
        for k in range(4):
            s.box((-0.69 + k * 0.46, 0.065, 0.0), (0.44, 0.012, 1.8), "table", chamfer=0.004)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            s.cyl((sx * 0.86, 0.0, sz * 0.86), (sx * 0.86, 0.34, sz * 0.86), 0.07, "frame", sides=8, chamfer=0.02)
    # the tent on the west half, its ridge along z, the open end facing the camera
    s.prism([(-0.9, 0.07), (-0.08, 0.07), (-0.49, 0.82)], -0.55, 0.62, "plank")
    s.prism([(-0.72, 0.07), (-0.26, 0.07), (-0.49, 0.55)], -0.57, -0.55, "peg")
    s.cyl((-0.49, 0.84, -0.66), (-0.49, 0.84, 0.72), 0.03, "frame", sides=6, chamfer=0.0)
    for z in (-0.66, 0.72):
        s.cyl((-0.49, 0.0, z), (-0.49, 0.86, z), 0.03, "frame", sides=6, chamfer=0.0)
    # the campfire in front
    fx, fy, fz = OUTPOST_FIRE
    rng = random.Random(61)
    for k in range(7):
        a = 2 * math.pi * k / 7
        s.lump((fx + math.cos(a) * 0.22, fy + 0.04, fz + math.sin(a) * 0.22), 0.07, (1.0, 0.7, 1.0), "stone" if k % 2 else "stone_dark", rng)
    s.beam((fx - 0.16, fy + 0.03, fz - 0.06), (fx + 0.16, fy + 0.07, fz + 0.06), 0.035, "bark")
    s.beam((fx - 0.06, fy + 0.03, fz + 0.16), (fx + 0.06, fy + 0.07, fz - 0.16), 0.035, "bark")
    # the lookout pole and its lantern arm
    px, pz = 0.5, 0.5
    s.cyl((px, 0.0, pz), (px, 2.15, pz), 0.07, "frame", sides=8, chamfer=0.02)
    s.beam((px - 0.05, 2.0, pz), (OUTPOST_LANTERN[0] + 0.04, 2.0, pz), 0.04, "frame")
    s.beam((px, 1.6, pz), (px + 0.25, 1.98, pz), 0.03, "frame")
    s.cyl((OUTPOST_LANTERN[0], 1.98, pz), (OUTPOST_LANTERN[0], OUTPOST_LANTERN[1] + 0.1, pz), 0.012, "iron_dark", sides=4, chamfer=0.0)
    s.box((OUTPOST_LANTERN[0], OUTPOST_LANTERN[1] + 0.09, pz), (0.14, 0.03, 0.14), "iron_dark", chamfer=0.0)
    s.box((OUTPOST_LANTERN[0], OUTPOST_LANTERN[1] - 0.09, pz), (0.14, 0.03, 0.14), "iron_dark", chamfer=0.0)
    s.crate(0.62, 0.07, 0.0, 0.3, 0.3, 0.22)     # a supply crate

    f = Shape(name + "_fire")      # scale it to make it breathe
    flames(f, [(-0.04, 0.0, 0.0, 0.08, 0.26), (0.05, 0.0, 0.03, 0.06, 0.18)])
    light = Shape(name + "_light")  # the lantern's glow: scale it to flicker, or swell it at dusk
    light.lump((0.0, 0.0, 0.0), 0.075, (1.0, 1.2, 1.0), "holy_light", random.Random(67))
    return [s, f, light]


def fence(s, a, b, high=0.72):
    """A fence from point a to point b, (x, z): a post at each end and two rails."""
    for x, z in (a, b):
        s.cyl((x, 0.0, z), (x, high + 0.08, z), 0.08, "frame", sides=8, chamfer=0.02)
    for y in (high * 0.45, high * 0.9):
        s.beam((a[0], y, a[1]), (b[0], y, b[1]), 0.05, "table")


def build_unloader(name):
    s = Shape(name + "_frame")
    for x in (-0.42, 0.42):
        for z in (-0.82, -0.08):
            s.cyl((x, 0.0, z), (x, 0.66, z), 0.08, "frame", chamfer=0.02)
        s.box((x, 0.6, -0.45), (0.08, 0.09, 0.82), "frame", chamfer=0.012)
        s.cyl((x * 1.14, 0.6, -0.08), (x * 1.26, 0.6, -0.08), PEG_R + 0.01, "peg", chamfer=0.01)
    s.ramp(-0.02, 0.58, 0.96, 0.27, 0.66, 0.05, "table")
    for x in (-0.36, 0.36):
        s.ramp(-0.02, 0.63, 0.96, 0.32, 0.06, 0.1, "frame", x=x)
        s.cyl((x, 0.0, 0.72), (x, 0.3, 0.72), 0.06, "frame", chamfer=0.0)

    c = Shape(name + "_crate")     # hinged at its front low edge: rock it about local x to tip it out
    c.crate(0.0, 0.03, -0.38, 0.72, 0.68, 0.34)
    c.merge(build_plank("x")[0], (0.0, 0.09, -0.38))
    c.tip(26.0)
    for shape in (s, c):           # all of it was drawn chute north: turn it to face south, the side the camera sees
        shape.v = [(x, y, -z) for x, y, z in shape.v]
    return [s, c]


def build_hearthfire(name):
    """Two tiles a side, 4 units: origin in the middle, where four tiles meet."""
    s = Shape(name + "_frame")
    s.box((0.0, 0.18, 0.0), (3.1, 0.36, 3.1), "stone", chamfer=0.03)
    s.box((0.0, 0.47, 0.0), (2.3, 0.22, 2.3), "block", chamfer=0.03)
    s.lathe((0.0, 0.58, 0.0), (0.0, 2.9, 0.0), [(0, 0.66), (0.6, 0.48), (1, 0.17)], "stone_dark", sides=5, smooth=False)
    c, gap = 1.82, 0.62            # a gap in the middle of each side, for belts
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            fence(s, (sx * c, sz * c), (sx * gap, sz * c))
            fence(s, (sx * c, sz * c), (sx * c, sz * gap))

    g = Shape(name + "_crystal")   # floats over the stone: spin it about local y
    g.lathe((0.0, -0.62, 0.0), (0.0, 0.8, 0.0), [(0, 0), (0.36, 0.4), (0.68, 0.33), (1, 0)], "crystal", sides=6, smooth=False)
    return [s, g]




def catapult_platform(s, stone=False):
    """An open oak platform on four poles, like the arrow tower but on 3 by 3 tiles: a beam ring under the floor, knee
    braces in the corners only so a belt can reach the middle of any side, a low rail round the top. In stone (option B)
    the poles are square cut stone piers and only the beams, floor and rail stay oak."""
    p, d = CAT_POST, CAT_DECK
    corners = [(-p, -p), (p, -p), (p, p), (-p, p)]
    ring = d - 0.22
    for x, z in corners:
        if stone:
            masonry(s, x, z, 0.46, 0.46, 0.0, ring - 0.06, course=0.3, block=0.46)
            s.box((x, ring - 0.03, z), (0.52, 0.06, 0.52), "cut_stone", chamfer=0.02)
            s.cyl((x, ring, z), (x, d + 0.4, z), 0.11, "frame", sides=10, chamfer=0.03)
        else:
            s.cyl((x, 0.0, z), (x, d + 0.4, z), 0.12, "frame", sides=10, chamfer=0.03)
    for a, b in zip(corners, corners[1:] + corners[:1]):
        s.beam((a[0], ring, a[1]), (b[0], ring, b[1]), 0.08, "frame")
        s.beam((a[0], d + 0.3, a[1]), (b[0], d + 0.3, b[1]), 0.06, "table")
        if not stone:
            for (x, z), (ox, oz) in ((a, b), (b, a)):      # a knee brace from each pole toward the other, in the corner only
                ux, uz = (ox - x) * 0.25, (oz - z) * 0.25
                s.beam((x, ring - 0.75, z), (x + ux, ring, z + uz), 0.06, "frame")
    s.box((0.0, d - 0.1, 0.0), (2.62, 0.14, 2.62), "frame", chamfer=0.015)
    for k in range(5):
        s.box((-1.04 + k * 0.52, d - 0.02, 0.0), (0.5, 0.05, 2.54), "table", chamfer=0.008)
    for x, z in corners:
        for dx, dz in ((1.0 if x > 0 else -1.0, 0.0), (0.0, 1.0 if z > 0 else -1.0)):
            s.cyl((x + dx * 0.11, d - 0.1, z + dz * 0.11), (x + dx * 0.16, d - 0.1, z + dz * 0.16), PEG_R + 0.015, "peg", chamfer=0.01)


def build_catapult(name, stone=False):
    s = Shape(name + "_frame")
    catapult_platform(s, stone)
    frame = s
    # The machine stands on a turntable (8 Nov evening, no wheels): catapult_turn, at the deck's middle, turns about local y
    # to face the target before the arm swings; the arm and the winch are its children.
    s = Shape(name + "_turn")
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.08, 0.0), [(0, 1.0), (0.5, 1.02), (1, 0.98)], "table", sides=16)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.05, 0.0), [(0, 1.05), (1, 1.05)], "iron_dark", sides=16, smooth=False)   # the iron tyre on its edge
    s.cyl((0.0, 0.08, 0.0), (0.0, 0.13, 0.0), 0.12, "iron_dark", sides=8, chamfer=0.01)   # the pivot pin's cap
    for x in (-0.42, 0.42):
        s.box((x, 0.27, 0.0), (0.13, 0.15, 1.78), "frame", chamfer=0.015)
        for z in (-0.62, 0.62):     # blocks carrying the side rails on the turntable
            s.box((x, 0.14, z), (0.16, 0.12, 0.2), "frame", chamfer=0.01)
        s.beam((x * 0.76, 0.3, 0.05), (x * 0.76, 1.0, 0.05), 0.08, "frame")
        s.beam((x, 0.33, 0.7), (x * 0.76, 0.9, 0.05), 0.06, "frame")
    for z in (-0.72, 0.72):
        s.box((0.0, 0.3, z), (0.8, 0.1, 0.12), "frame", chamfer=0.012)
    s.box((0.0, 1.02, 0.05), (0.8, 0.12, 0.13), "frame", chamfer=0.015)
    s.cyl((-0.34, 0.52, 0.05), (0.34, 0.52, 0.05), 0.045, "peg", sides=6, chamfer=0.0)
    s.crate(0.79, 0.0, -0.2, 0.34, 0.6, 0.3)
    for x in (-0.3, 0.3):           # the winch's bearing blocks on the back cross beam
        s.box((x, 0.38, 0.58), (0.06, 0.12, 0.1), "frame", chamfer=0.01)
    rng = random.Random(29)
    for z in (-0.36, -0.1):
        s.lump((0.79, 0.24, z), 0.12, (1.0, 0.9, 1.0), "stone", rng)
    turn = s
    s = frame

    a = Shape(name + "_arm")       # at rest level and cocked, spoon to the south: the throw swings it up about local x, then back to level
    a.beam((0.0, 0.0, 0.14), (0.0, 0.0, -0.8), 0.07, "table")
    a.cyl((-0.06, 0.0, 0.0), (0.06, 0.0, 0.0), 0.1, "peg", sides=8, chamfer=0.01)
    a.lathe((0.0, -0.02, -0.84), (0.0, 0.11, -0.84), [(0, 0.08), (1, 0.19)], "peg", sides=8)
    st = Shape(name + "_stone")    # the loaded stone in the spoon; a child of the arm, so it rides the throw. Hide it on the shot.
    st.lump((0.0, 0.17, -0.84), 0.13, (1.0, 0.9, 1.0), "stone", random.Random(31))
    w = Shape(name + "_winch")     # the drum on its axle: spin it about local x to wind the arm down
    w.cyl((-0.27, 0.0, 0.0), (0.27, 0.0, 0.0), 0.03, "iron_dark", sides=6, chamfer=0.0)
    w.lathe((-0.2, 0.0, 0.0), (0.2, 0.0, 0.0), [(0, 0.1), (0.1, 0.075), (0.9, 0.075), (1, 0.1)], "frame", sides=10)
    w.cyl((-0.12, 0.0, 0.0), (0.12, 0.0, 0.0), 0.085, "rope", sides=10, chamfer=0.0)
    for k in range(4):              # four spokes on the east end, to turn it by
        a4 = math.pi / 2 * k
        w.beam((0.24, 0.0, 0.0), (0.24, math.sin(a4) * 0.2, math.cos(a4) * 0.2), 0.03, "frame")
    return [s, turn, a, st, w]


# ---- The spires (8 Nov evening, Yassine's S7 picks): the flame tower is the red brute, thick, a stepped three tier spire
# (S7 row 2); the frost tower is blue, slender and finer, three twisted columns (S7 row 3). Each cradles its ball between
# two prongs at the top. The ball is a part of its own: world swells it to charge and throws it on the shot.

FLAME_BALL = (0.0, 2.68, 0.0)   # the fire ball's middle, between the prongs
FROST_BALL = (0.0, 3.0, 0.0)    # the frost ball's middle


def rivets(s, at, along, n, gap, colour="iron"):
    """A row of round rivet heads from at, n of them gap apart along the direction along."""
    for k in range(n):
        o = (k - (n - 1) / 2) * gap
        s.lump((at[0] + along[0] * o, at[1] + along[1] * o, at[2] + along[2] * o), 0.028, (1.0, 1.0, 1.0), colour, random.Random(k))


def iron_band(s, half, y, high):
    """An iron strap round a square body of this half width, riveted on each face."""
    s.box((0.0, y, 0.0), (half * 2 + 0.04, high, half * 2 + 0.04), "iron_dark", chamfer=0.008)
    for sx, sz, ax, az in ((0, 1, 1, 0), (0, -1, 1, 0), (1, 0, 0, 1), (-1, 0, 0, 1)):
        rivets(s, (sx * (half + 0.03), y, sz * (half + 0.03)), (ax, 0.0, az), 3, half * 0.6)


def tier(s, half, y0, y1, stone):
    if stone:
        masonry(s, 0.0, 0.0, half * 2, half * 2, y0, y1, course=0.26, block=0.42)
    else:
        s.box((0.0, (y0 + y1) / 2, 0.0), (half * 2, y1 - y0, half * 2), "frame", chamfer=0.03)
        for k in range(-2, 3):   # plank seams down each face
            for sx, sz in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                o = k * half * 0.38
                x = sx * (half + 0.004) if sx else o
                z = sz * (half + 0.004) if sz else o
                s.box((x, (y0 + y1) / 2, z), (0.015 if sx else 0.02, y1 - y0 - 0.06, 0.02 if sx else 0.015), "seam", chamfer=0.0)


def prong(s, pts, thick, colour, tip_colour):
    for a, b in zip(pts, pts[1:]):
        s.beam(a, b, thick, colour)
    s.lump(pts[-1], thick * 0.9, (1.0, 1.0, 1.0), tip_colour, random.Random(int(thick * 100)))


def build_flame_tower(name, stone=False):
    """The red brute: a wide plinth with corner blocks, three stepped tiers bound in riveted iron with red lacquered
    panels (red banners on the stone one), two thick prongs at the top cradling the fire ball."""
    t = Shape(name + "_frame")
    body = "cut_stone" if stone else "frame"
    trim = "cut_stone_dark" if stone else "table"
    t.box((0.0, 0.15, 0.0), (1.76, 0.3, 1.76), trim, chamfer=0.03)
    for x, z in ((-0.69, -0.69), (0.69, -0.69), (0.69, 0.69), (-0.69, 0.69)):
        t.box((x, 0.21, z), (0.38, 0.42, 0.38), body, chamfer=0.03)
    iron_band(t, 0.86, 0.16, 0.14)
    for half, y0, y1, ledge, panel in ((0.69, 0.3, 0.92, 0.75, (1.0, 0.4)), (0.53, 0.98, 1.52, 0.58, (0.66, 0.3)), (0.38, 1.58, 2.06, None, None)):
        tier(t, half, y0, y1, stone)
        if ledge:
            t.box((0.0, y1 + 0.03, 0.0), (ledge * 2, 0.07, ledge * 2), trim, chamfer=0.015)
        if panel:
            w, h = panel
            for sx, sz in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                c = (sx * (half + 0.012), (y0 + y1) / 2, sz * (half + 0.012))
                if stone:   # a red banner hanging from the ledge
                    t.box((c[0], y1 - h / 2 - 0.02, c[2]), (0.02 if sx else w * 0.5, h, w * 0.5 if sx else 0.02), "pot_red", chamfer=0.0)
                else:
                    t.box(c, (0.02 if sx else w, h, w if sx else 0.02), "pot_red", chamfer=0.006)
    iron_band(t, 0.53, 1.36, 0.1)
    iron_band(t, 0.38, 1.98, 0.13)
    for sign in (-1.0, 1.0):
        prong(t, [(sign * 0.18, 2.04, 0.0), (sign * 0.44, 2.42, 0.0), (sign * 0.42, 2.84, 0.0), (sign * 0.27, 3.0, 0.0)],
              0.13, body, "iron_dark")
    f = Shape(name + "_fire")      # tongues of flame licking up round the ball: scale it to flicker
    flames(f, [(-0.13, 0.12, 0.04, 0.09, 0.3), (0.03, 0.17, -0.06, 0.11, 0.4), (0.14, 0.12, 0.07, 0.08, 0.27)])
    ball = Shape(name + "_ball")   # the fire ball cradled between the prongs: swell it to charge, world throws it on the shot
    rng = random.Random(41)
    ball.lump((0.0, 0.0, 0.0), 0.26, (1.0, 1.0, 1.0), "flame", rng)
    ball.lump((0.0, 0.04, 0.02), 0.19, (1.0, 1.0, 1.0), "flame_light", rng)
    br = Shape(name + "_breath")   # the shot, a cone of flame along +z from the ball (the sim's flame cone, 60 degrees): hidden
    # at rest; show it and stretch it along local z to reach the target, the ball stays between the prongs
    br.lathe((0.0, 0.0, 0.18), (0.0, 0.0, 0.95), [(0, 0.12), (0.5, 0.3), (0.85, 0.42), (1, 0.2)], "flame", sides=8, smooth=False)
    br.lathe((0.0, 0.0, 0.18), (0.0, 0.0, 0.8), [(0, 0.08), (0.6, 0.2), (1, 0.08)], "flame_light", sides=8, smooth=False)
    return [t, f, ball, br]


def build_frost_tower(name, stone=False):
    """The frost spire: slender, three columns twisting round an ice core, bound by blue rings and studded with ice,
    two fine prongs at the top cradling the frost ball, three motes of ice turning over it."""
    t = Shape(name + "_frame")
    body = "cut_stone" if stone else "frame"
    trim = "cut_stone_dark" if stone else "table"
    t.box((0.0, 0.12, 0.0), (1.44, 0.24, 1.44), trim, chamfer=0.03)
    for x, z in ((-0.57, -0.57), (0.57, -0.57), (0.57, 0.57), (-0.57, 0.57)):
        t.box((x, 0.17, z), (0.3, 0.34, 0.3), body, chamfer=0.025)
    for sx, sz in ((0, 1), (0, -1), (1, 0), (-1, 0)):   # a blue band with an ice stud on each face of the plinth
        c = (sx * 0.73, 0.13, sz * 0.73)
        t.box(c, (0.03 if sx else 0.8, 0.09, 0.8 if sx else 0.03), "lapis", chamfer=0.0)
        t.lathe(c, (c[0] + sx * 0.07, c[1], c[2] + sz * 0.07), [(0, 0.05), (1, 0)], "crystal_light", sides=4, smooth=False)
    top = 2.56
    t.cyl((0.0, 0.24, 0.0), (0.0, top, 0.0), 0.06, "crystal", sides=6, chamfer=0.0)   # the ice core between the columns
    steps = 16
    for k in range(3):
        pts = []
        for i in range(steps + 1):
            u = i / steps
            a = 2 * math.pi * k / 3 + 1.6 * math.pi * u
            r = 0.36 - 0.18 * u
            pts.append((r * math.sin(a), 0.24 + (top - 0.24) * u, r * math.cos(a)))
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            t.beam(a, b, 0.1 - 0.03 * i / steps, body)
            if i % 4 == 2:   # an ice stud on the column's outer side
                d = Vector(a)
                d.y = 0.0
                out = d.normalized() * 0.07
                t.lathe(a, (a[0] + out.x, a[1], a[2] + out.z), [(0, 0.035), (1, 0)], "crystal_light", sides=4, smooth=False)
    for y, u in ((0.95, (0.95 - 0.24) / (top - 0.24)), (1.75, (1.75 - 0.24) / (top - 0.24))):   # blue hoops binding the columns
        r = 0.36 - 0.18 * u + 0.05
        hoop = [(r * math.sin(2 * math.pi * k / 14), y, r * math.cos(2 * math.pi * k / 14)) for k in range(15)]
        for a, b in zip(hoop, hoop[1:]):
            t.beam(a, b, 0.04, "lapis")
    t.lathe((0.0, top - 0.04, 0.0), (0.0, top + 0.08, 0.0), [(0, 0.2), (0.5, 0.24), (1, 0.2)], "lapis", sides=12)
    for sign in (-1.0, 1.0):
        prong(t, [(sign * 0.1, top + 0.06, 0.0), (sign * 0.3, 2.88, 0.0), (sign * 0.29, 3.18, 0.0), (sign * 0.18, 3.31, 0.0)],
              0.065, body, "crystal_light")
    c = Shape(name + "_crystal")   # the frost ball cradled between the prongs: spin it about local y
    c.lump((0.0, 0.0, 0.0), 0.21, (1.0, 1.0, 1.0), "crystal", random.Random(43))
    c.lump((0.05, 0.05, 0.06), 0.13, (1.0, 1.0, 1.0), "crystal_light", random.Random(44))
    m = Shape(name + "_motes")     # three motes of ice over the ball: turn them about local y
    for k in range(3):
        a = 2 * math.pi * k / 3
        x, z = 0.13 * math.sin(a), 0.13 * math.cos(a)
        m.lathe((x, 0.28, z), (x, 0.44, z), [(0, 0), (0.5, 0.04), (1, 0)], "crystal_light", sides=4, smooth=False)
    sh = Shape(name + "_shard")    # an ice shard inside the ball, pointing +z: world flies it out on the shot
    sh.lathe((0.0, 0.0, -0.12), (0.0, 0.0, 0.26), [(0, 0), (0.4, 0.09), (1, 0)], "crystal_light", sides=5, smooth=False)
    return [t, c, m, sh]


def pole_frame(s, top, p=0.6, body=None):
    """An open frame of four round poles on a stone footing, X braces on each side, a ring of beams at the top.
    With body, the stone version (option D): a cut stone tower up to body, short oak posts from there to the top ring."""
    if body is None:
        s.box((0.0, 0.08, 0.0), (1.6, 0.16, 1.6), "stone", chamfer=0.03)
    else:
        stone_body(s, body, wide=1.4)
    posts = [(-p, -p), (p, -p), (p, p), (-p, p)]
    for x, z in posts:
        s.cyl((x, 0.0 if body is None else body + 0.06, z), (x, top, z), 0.09, "frame", sides=10, chamfer=0.03)
    for a, b in zip(posts, posts[1:] + posts[:1]):
        if body is None:
            s.beam((a[0], 0.3, a[1]), (b[0], top - 0.3, b[1]), 0.06, "frame")
            s.beam((b[0], 0.3, b[1]), (a[0], top - 0.3, a[1]), 0.06, "frame")
        s.beam((a[0], top - 0.06, a[1]), (b[0], top - 0.06, b[1]), 0.07, "frame")
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        s.cyl((mid[0] * 1.08, top - 0.06, mid[1] * 1.08), (mid[0] * 1.16, top - 0.06, mid[1] * 1.16), PEG_R + 0.012, "peg", chamfer=0.01)


TESLA_BASE = {"wood": 0.16, "plank": 0.5, "stone": 0.9, "iron": 0.9}   # the top of each step's footing, where the mast stands
TESLA_RINGS = {"wood": 3, "plank": 4, "stone": 5, "iron": 6}           # copper rings stacked up the mast, more with each step


def tesla_rings(step):
    """(height, radius) of each copper ring, bottom first: wide low, narrowing up toward the crown, like a coil's cone."""
    n = TESLA_RINGS[step]
    y0, y1 = 1.15, TESLA_CROWN - 0.32
    out = []
    for k in range(n):
        f = k / max(1, n - 1)
        out.append((y0 + (y1 - y0) * f, 0.46 - 0.2 * f))
    return out


def tesla_hoop(s, y, r, thick, colour, n=16):
    """A round hoop of beams lying flat at height y."""
    pts = [(r * math.cos(2 * math.pi * k / n), y, r * math.sin(2 * math.pi * k / n)) for k in range(n + 1)]
    for a, b in zip(pts, pts[1:]):
        s.beam(a, b, thick, colour)


def tesla_arc(s, path, rng, wide=0.032, jag=0.06):
    """A jagged arc of light along the path (points), each stretch broken in two with a sideways kink."""
    for a, b in zip(path, path[1:]):
        m = tuple((a[i] + b[i]) / 2 + rng.uniform(-jag, jag) for i in range(3))
        s.beam(a, m, wide, "crystal_light")
        s.beam(m, b, wide, "crystal_light")


def build_tesla_tower(name, stone=False, step=None):
    """The lightning tower (26 Nov, card lightning-tower-look, his ask on FTT-140: "more like a big Tesla coil, really looking
    scary because it hits hard"; our own design). A tall black iron mast on a footing, braced by four legs, with copper rings
    stacked up it in a narrowing cone, and on top a spiked crown holding a glowing ball. Arcs of light jump from the ball to
    the rings and between the rings while it charges. Steps: wood (field stone footing, log legs, three rings), plank (a
    boarded plinth, sawn legs, four rings), stone (a cut stone plinth, stone legs, five rings), iron (the stone plinth strapped
    in iron, black iron legs with spikes at the corners, six rings, a crown with more spikes).
    Parts, the same in every step: _frame (still), _coil (the crown and ball: world spins it about local y and pulses its
    scale as it charges), _spark_1.._3 (one arc each, joint at the crown's middle: world shows them in turn and turns them
    about local y). The rings stay on the frame, round the mast, so an arc turned about the mast still lands on its ring."""
    step = step or ("stone" if stone else "wood")
    rng = random.Random(71)
    t = Shape(name + "_frame")
    base = TESLA_BASE[step]
    leg = {"wood": "frame", "plank": "table", "stone": "cut_stone_dark", "iron": "coal"}[step]
    if step == "wood":
        t.box((0.0, 0.08, 0.0), (1.6, 0.16, 1.6), "stone", chamfer=0.03)
        for x, z in ((-0.62, -0.62), (0.62, -0.62), (0.62, 0.62), (-0.62, 0.62)):
            t.lump((x, 0.2, z), 0.12, (1.0, 0.7, 1.0), "stone_dark", rng)
    elif step == "plank":
        t.box((0.0, 0.08, 0.0), (1.6, 0.16, 1.6), "stone", chamfer=0.03)
        t.box((0.0, 0.33, 0.0), (1.4, 0.34, 1.4), "plank", chamfer=0.02)
        for y in (0.2, 0.32, 0.44):                                     # the board seams
            for sx in (-1.0, 1.0):
                t.box((sx * 0.705, y, 0.0), (0.012, 0.012, 1.4), "seam", chamfer=0.0)
                t.box((0.0, y, sx * 0.705), (1.4, 0.012, 0.012), "seam", chamfer=0.0)
        t.box((0.0, base - 0.01, 0.0), (1.5, 0.04, 1.5), "table", chamfer=0.01)
    else:
        stone_body(t, base, wide=1.4, door=False)
        if step == "iron":
            for y in (0.35, 0.75):                                      # iron straps round the plinth
                for sx in (-1.0, 1.0):
                    t.box((sx * 0.715, y, 0.0), (0.03, 0.08, 1.46), "iron_dark", chamfer=0.0)
                    t.box((0.0, y, sx * 0.715), (1.46, 0.08, 0.03), "iron_dark", chamfer=0.0)
            for x, z in ((-0.66, -0.66), (0.66, -0.66), (0.66, 0.66), (-0.66, 0.66)):   # a spike on each corner
                t.lathe((x, base, z), (x * 1.04, base + 0.42, z * 1.04), [(0, 0.06), (1, 0.0)], "iron_dark", sides=6, smooth=False)
    # the mast: black iron, with a dark collar at its foot
    t.lathe((0.0, base, 0.0), (0.0, base + 0.16, 0.0), [(0, 0.2), (1, 0.13)], "iron_dark", sides=10, smooth=False)
    t.cyl((0.0, base + 0.1, 0.0), (0.0, TESLA_CROWN - 0.05, 0.0), 0.085, "coal", sides=10, chamfer=0.0)
    # four legs bracing the mast, from the footing's corners to its middle height
    foot = 0.6 if step in ("stone", "iron") else 0.64
    for x, z in ((-foot, -foot), (foot, -foot), (foot, foot), (-foot, foot)):
        t.beam((x, base, z), (x * 0.18, 1.55, z * 0.18), 0.07 if step != "iron" else 0.055, leg)
        if step == "iron":
            for f in (0.3, 0.6):                                        # rivets down the iron legs
                t.lump((x * (1 - f * 0.82), base + (1.55 - base) * f, z * (1 - f * 0.82)), 0.03, (1.0, 1.0, 1.0), "iron", rng)
    if step == "wood":
        tesla_hoop(t, 0.85, 0.45, 0.04, "rope", n=12)                         # a rope lashing round the log legs
    # the copper rings, each on four short dark arms with an insulator knob, a dark disc on the mast under it
    for y, r in tesla_rings(step):
        tesla_hoop(t, y, r, 0.032, "copper")
        t.lathe((0.0, y - 0.05, 0.0), (0.0, y + 0.01, 0.0), [(0, 0.13), (1, 0.15)], "coal_light", sides=10, smooth=False)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            ux, uz = math.cos(a), math.sin(a)
            t.beam((ux * 0.1, y, uz * 0.1), (ux * (r - 0.02), y, uz * (r - 0.02)), 0.014, "iron_dark")
            t.lump((ux * r * 0.55, y, uz * r * 0.55), 0.03, (1.0, 1.3, 1.0), "coal_light", rng)
    t.lathe((0.0, TESLA_CROWN - 0.2, 0.0), (0.0, TESLA_CROWN - 0.06, 0.0), [(0, 0.1), (1, 0.16)], "iron_dark", sides=10, smooth=False)

    coil = Shape(name + "_coil")   # the crown and the ball, joint at the crown's middle: spin it about local y, pulse its scale
    spikes = 8 if step == "iron" else 6
    coil.lathe((0.0, -0.06, 0.0), (0.0, 0.06, 0.0), [(0, 0.16), (0.5, 0.2), (1, 0.12)], "iron_dark", sides=12, smooth=False)
    tesla_hoop(coil, 0.0, 0.3, 0.05, "copper", n=18)
    for k in range(spikes):
        a = 2 * math.pi * k / spikes
        ux, uz = math.cos(a), math.sin(a)
        coil.beam((ux * 0.16, 0.0, uz * 0.16), (ux * 0.3, 0.0, uz * 0.3), 0.02, "iron_dark")
        coil.lathe((ux * 0.3, 0.0, uz * 0.3), (ux * 0.47, 0.1, uz * 0.47), [(0, 0.035), (1, 0.0)], "iron_dark", sides=5, smooth=False)
    ball = [(k / 10, 0.22 * math.sin(math.pi * k / 10)) for k in range(11)]
    coil.lathe((0.0, 0.03, 0.0), (0.0, 0.47, 0.0), ball, "crystal_light", sides=14)                 # the glowing ball
    coil.lathe((0.0, 0.04, 0.0), (0.0, 0.12, 0.0), [(0, 0.1), (1, 0.13)], "copper", sides=10, smooth=False)

    rings = tesla_rings(step)
    rel = [(y - TESLA_CROWN, r) for y, r in rings]
    top, nxt, low = rel[-1], rel[-2], rel[max(0, len(rel) - 4)]
    sparks = []
    for k, path in enumerate((
            [(0.12, 0.3, 0.12), (0.34, 0.12, 0.2), (0.42, 0.0, 0.08), (top[1], top[0], 0.0)],            # ball to the top ring
            [(nxt[1] * 0.2, top[0], top[1] * 0.98), (0.1, (top[0] + nxt[0]) / 2, nxt[1] * 1.15), (0.0, nxt[0], nxt[1])],   # down a ring
            [(top[1] * 0.98, top[0], 0.0), (low[1] * 1.15, (top[0] + low[0]) / 2, -0.12), (low[1] * 0.9, low[0], -low[1] * 0.42)])):   # a long jump
        sp = Shape(f"{name}_spark_{k + 1}")
        tesla_arc(sp, path, random.Random(80 + k))
        sparks.append(sp)
    return [t, coil] + sparks


HOLY_TOP = 2.1


def build_holy_tower(name, stone=False):
    """The light tower: an open pole frame, a roof beam across the top, a silver bell hanging under it, a light inside."""
    t = Shape(name + "_frame")
    pole_frame(t, HOLY_TOP, body=1.15 if stone else None)
    t.box((0.0, HOLY_TOP + 0.08, 0.0), (1.42, 0.12, 0.14), "frame", chamfer=0.015)
    for sign in (-1.0, 1.0):
        t.beam((sign * 0.6, HOLY_TOP - 0.06, -0.6), (sign * 0.3, HOLY_TOP + 0.36, 0.0), 0.06, "frame")
        t.beam((sign * 0.6, HOLY_TOP - 0.06, 0.6), (sign * 0.3, HOLY_TOP + 0.36, 0.0), 0.06, "frame")
    t.box((0.0, HOLY_TOP + 0.38, 0.0), (0.72, 0.08, 0.08), "frame", chamfer=0.01)
    t.lathe((0.0, HOLY_TOP + 0.42, 0.0), (0.0, HOLY_TOP + 0.62, 0.0), [(0, 0.08), (1, 0)], "silver", sides=8, smooth=False)
    t.cyl((0.0, HOLY_TOP + 0.02, 0.0), (0.0, HOLY_TOP - 0.12, 0.0), 0.02, "iron_dark", sides=6, chamfer=0.0)
    t.lathe((0.0, HOLY_TOP - 0.52, 0.0), (0.0, HOLY_TOP - 0.1, 0.0), [(0, 0.3), (0.15, 0.27), (0.5, 0.2), (0.85, 0.15), (1, 0.06)], "silver", sides=12)
    t.lathe((0.0, HOLY_TOP - 0.56, 0.0), (0.0, HOLY_TOP - 0.5, 0.0), [(0, 0.31), (1, 0.3)], "iron", sides=12, smooth=False)
    t.lump((0.0, HOLY_TOP - 0.55, 0.0), 0.05, (1.0, 1.0, 1.0), "iron_dark", random.Random(43))   # the clapper

    light = Shape(name + "_light")  # a glow sphere in the bell's mouth: scale 0 at rest, world swells it on the pulse
    light.lump((0.0, 0.0, 0.0), 0.28, (1.0, 1.0, 1.0), "holy_light", random.Random(47))
    return [t, light]

# ---- The second wave (8 Nov evening, DESIGN.md "The second wave of content"): the ballista mast and the harpoon pier.
# Both fire from a flat bow on a stock, the arrow tower's rig: two limbs pinned at a grip, each with its half cord tied at
# its tip, the two halves meeting at the nock (an empty node). bow_draw() poses it with the cord never stretching.

MAST_NEST = 2.55                       # the crow's nest floor
BAL_ARC, BAL_FRONT, BAL_SPREAD, BAL_Y = 0.44, 0.36, math.radians(60), 0.08   # the ballista's arms, in the cradle's frame
BAL_SWIVEL = (0.0, MAST_NEST, 0.0)     # the turntable on the nest floor: turn it about local y to aim
BAL_CRADLE = (0.0, MAST_NEST + 0.46, 0.0)   # the trunnion in the yoke: tilt it about local x, negative raises the bolt
PIER_DECK = 0.5                        # the pier's deck, half over land (-z), half over water (+z)
PROD_ARC, PROD_FRONT, PROD_SPREAD, PROD_Y = 0.34, 0.4, math.radians(55), 0.07   # the harpoon gun's steel prod
PIER_LAUNCHER = (0.0, PIER_DECK, 0.05)  # the post's foot on the deck: turn it about local y to aim along the water
PIER_GUN = (0.0, PIER_DECK + 0.55, 0.05)     # the gun's trunnion in the fork: tilt it about local x
LINE_EYE_Z = -0.28                     # the eye on the gun the harpoon's line runs from, in the gun's frame
LINE_LONG = limb_tip(PROD_ARC, PROD_FRONT, PROD_SPREAD, PROD_Y)[2] - LINE_EYE_Z   # eye to the harpoon's tail at rest


def bow_parts(prefix, arc, front, spread, colour, thick, cord_r):
    """Two limbs pinned at the grip, each with its half cord tied at its tip and running to the middle."""
    shapes = []
    tip_x = arc * math.sin(spread)
    for side, a0, a1 in (("l", -spread, 0.0), ("r", 0.0, spread)):
        def half(u, a0=a0, a1=a1):
            a = a0 + (a1 - a0) * u
            return (arc * math.sin(a), 0.0, arc * (math.cos(a) - 1.0)), (math.cos(a), 0.0, -math.sin(a))
        limb = Shape(f"{prefix}_limb_{side}")   # pinned at the grip: turn it about local y to bend it on the draw
        limb.sweep(half, 6, -thick, thick, -thick * 1.15, thick * 1.15, colour, chamfer=0.012)
        cord = Shape(f"{prefix}_cord_{side}")   # tied at its limb's tip (its origin): point it at the nock, stretch along x
        sign = 1.0 if side == "l" else -1.0
        cord.cyl((0.0, 0.0, 0.0), (sign * tip_x, 0.0, 0.0), cord_r, "rope", sides=6, chamfer=0.0)
        cord.lathe((-sign * 0.02, 0.0, 0.0), (sign * 0.035, 0.0, 0.0), [(0, cord_r * 2.2), (1, cord_r * 2.2)], "rope", sides=6, smooth=False)
        shapes += [limb, cord]
    return shapes


def bow_pivots(prefix, base, arc, front, spread, y):
    """World pivots of a flat bow whose frame origin is at base."""
    tx, ty, tz = limb_tip(arc, front, spread, y)
    bx, by, bz = base
    return {f"{prefix}_limb_l": (bx, by + y, bz + front), f"{prefix}_limb_r": (bx, by + y, bz + front),
            f"{prefix}_cord_l": (bx - tx, by + ty, bz + tz), f"{prefix}_cord_r": (bx + tx, by + ty, bz + tz),
            f"{prefix}_nock": (bx, by + ty, bz + tz)}


def build_ballista_mast(name):
    """A tall mast on a stone footing, four struts, a ladder, a crow's nest, and a swivel ballista on the nest."""
    t = Shape(name + "_frame")
    t.box((0.0, 0.08, 0.0), (1.5, 0.16, 1.5), "stone", chamfer=0.03)
    t.cyl((0.0, 0.16, 0.0), (0.0, MAST_NEST - 0.06, 0.0), 0.13, "frame", sides=10, chamfer=0.03)
    for x, z in ((-0.6, -0.6), (0.6, -0.6), (0.6, 0.6), (-0.6, 0.6)):
        t.beam((x, 0.16, z), (x * 0.12, 1.5, z * 0.12), 0.07, "frame")
        t.box((x, 0.21, z), (0.18, 0.1, 0.18), "peg", chamfer=0.015)
    for sign in (-1.0, 1.0):   # the ladder up the south face
        t.cyl((sign * 0.13, 0.16, -0.22), (sign * 0.13, MAST_NEST - 0.04, -0.22), 0.025, "frame", sides=6, chamfer=0.0)
    for k in range(8):
        y = 0.4 + k * 0.27
        t.cyl((-0.13, y, -0.22), (0.13, y, -0.22), 0.02, "peg", sides=6, chamfer=0.0)
    for k in range(4):   # brackets under the nest
        a = math.pi / 4 + k * math.pi / 2
        t.beam((0.0, MAST_NEST - 0.6, 0.0), (0.46 * math.sin(a), MAST_NEST - 0.08, 0.46 * math.cos(a)), 0.05, "frame")
    t.lathe((0.0, MAST_NEST - 0.09, 0.0), (0.0, MAST_NEST, 0.0), [(0, 0.62), (1, 0.62)], "table", sides=12, smooth=False)
    t.lathe((0.0, MAST_NEST - 0.11, 0.0), (0.0, MAST_NEST - 0.07, 0.0), [(0, 0.65), (1, 0.65)], "frame", sides=12, smooth=False)
    posts = []
    for k in range(10):   # the crow's nest rail, open at the ladder (south)
        a = 2 * math.pi * k / 10
        if abs(math.sin(a)) < 0.2 and math.cos(a) < 0:
            posts.append(None)
            continue
        x, z = 0.58 * math.sin(a), 0.58 * math.cos(a)
        t.cyl((x, MAST_NEST, z), (x, MAST_NEST + 0.38, z), 0.024, "frame", sides=6, chamfer=0.0)
        posts.append((x, z))
    for a, b in zip(posts, posts[1:] + posts[:1]):
        if a and b:
            for y in (MAST_NEST + 0.2, MAST_NEST + 0.38):
                t.beam((a[0], y, a[1]), (b[0], y, b[1]), 0.035, "frame")

    sw = Shape(name + "_swivel")   # the turntable and yoke: turn it about local y to aim
    sw.lathe((0.0, 0.0, 0.0), (0.0, 0.06, 0.0), [(0, 0.24), (1, 0.22)], "iron_dark", sides=12)
    sw.box((0.0, 0.2, 0.0), (0.16, 0.28, 0.16), "frame", chamfer=0.015)
    for sign in (-1.0, 1.0):
        sw.box((sign * 0.11, 0.44, 0.0), (0.04, 0.2, 0.14), "frame", chamfer=0.01)

    c = Shape(name + "_cradle")    # the stock on its trunnion in the yoke: tilt it about local x, negative raises the bolt
    c.cyl((-0.14, 0.0, 0.0), (0.14, 0.0, 0.0), 0.03, "iron", sides=8, chamfer=0.0)
    c.box((0.0, 0.0, 0.0), (0.13, 0.1, 0.92), "frame", chamfer=0.015)
    c.box((0.0, 0.055, 0.04), (0.05, 0.012, 0.8), "peg", chamfer=0.0)
    c.box((0.0, BAL_Y, BAL_FRONT - 0.02), (0.14, 0.13, 0.1), "peg", chamfer=0.012)
    c.cyl((-0.11, -0.02, -0.4), (0.11, -0.02, -0.4), 0.045, "peg", sides=8, chamfer=0.0)   # the winch that pulls the cord back
    c.cyl((0.11, -0.02, -0.4), (0.11, -0.14, -0.46), 0.015, "iron_dark", sides=6, chamfer=0.0)
    shapes = [t, sw, c] + bow_parts(name, BAL_ARC, BAL_FRONT, BAL_SPREAD, "frame", 0.045, 0.014)
    d = Shape(name + "_bolt")      # child of the nock, its tail on the cord: it rides the draw; hide it on the shot
    d.cyl((0.0, 0.03, 0.0), (0.0, 0.03, 0.66), 0.026, "cut", sides=6, chamfer=0.0)
    d.lathe((0.0, 0.03, 0.64), (0.0, 0.03, 0.82), [(0, 0.06), (1, 0)], "iron", sides=6, smooth=False)
    for sign in (-1.0, 1.0):
        d.box((sign * 0.035, 0.03, 0.1), (0.05, 0.008, 0.14), "plank", chamfer=0.0)
    return shapes + [d]


def build_harpoon_pier(name):
    """Planks on piles at the water's edge, half over land (-z) and half over water (+z), with a harpoon gun on a post."""
    t = Shape(name + "_frame")
    for x in (-0.78, 0.78):
        for z in (-0.85, 0.0, 0.85):
            t.cyl((x, 0.0, z), (x, PIER_DECK - 0.02, z), 0.1, "bark", sides=8, chamfer=0.02)
            t.lathe((x, PIER_DECK - 0.02, z), (x, PIER_DECK + 0.05, z), [(0, 0.1), (1, 0.06)], "cut", sides=8, smooth=False)
        t.box((x, PIER_DECK - 0.2, 0.0), (0.12, 0.1, 1.9), "frame", chamfer=0.012)
        for z0, z1 in ((-0.85, 0.0), (0.0, 0.85)):   # cross braces between the piles, down into the water
            t.beam((x, 0.06, z0), (x, PIER_DECK - 0.26, z1), 0.05, "frame")
            t.beam((x, 0.06, z1), (x, PIER_DECK - 0.26, z0), 0.05, "frame")
    for z in (-0.85, 0.0, 0.85):
        t.box((0.0, PIER_DECK - 0.1, z), (1.72, 0.12, 0.14), "frame", chamfer=0.012)
    for k in range(5):
        t.box((-0.68 + k * 0.34, PIER_DECK - 0.025, 0.0), (0.32, 0.05, 1.96), "table", chamfer=0.008)
    t.cyl((0.62, PIER_DECK, 0.82), (0.62, PIER_DECK + 0.22, 0.82), 0.06, "peg", sides=8, chamfer=0.012)   # a bollard
    for y in (PIER_DECK + 0.02, PIER_DECK + 0.06):   # a coil of spare line
        t.lathe((-0.55, y, -0.62), (-0.55, y + 0.035, -0.62), [(0, 0.17), (1, 0.17)], "rope", sides=10, smooth=False)
    t.crate(0.5, PIER_DECK, -0.6, 0.34, 0.34, 0.22)
    for dx in (-0.08, 0.08):   # harpoons waiting in the crate
        t.cyl((0.5 + dx, PIER_DECK + 0.05, -0.75), (0.5 + dx, PIER_DECK + 0.3, -0.45), 0.018, "iron_dark", sides=6, chamfer=0.0)

    la = Shape(name + "_launcher")   # base plate, post and fork: turn it about local y to aim along the water
    la.lathe((0.0, 0.0, 0.0), (0.0, 0.06, 0.0), [(0, 0.22), (1, 0.2)], "iron_dark", sides=10)
    la.cyl((0.0, 0.06, 0.0), (0.0, 0.46, 0.0), 0.07, "frame", sides=8, chamfer=0.015)
    for sign in (-1.0, 1.0):
        la.box((sign * 0.1, 0.52, 0.0), (0.04, 0.2, 0.12), "frame", chamfer=0.01)

    g = Shape(name + "_gun")       # the stock on its trunnion in the fork: tilt it about local x
    g.cyl((-0.13, 0.0, 0.0), (0.13, 0.0, 0.0), 0.03, "iron", sides=8, chamfer=0.0)
    g.box((0.0, 0.0, 0.0), (0.13, 0.1, 0.95), "frame", chamfer=0.015)
    g.box((0.0, 0.052, 0.06), (0.05, 0.012, 0.8), "iron_dark", chamfer=0.0)
    g.box((0.0, PROD_Y, PROD_FRONT - 0.02), (0.13, 0.12, 0.09), "iron_dark", chamfer=0.012)
    g.lathe((0.0, PROD_Y - 0.03, LINE_EYE_Z), (0.0, PROD_Y + 0.03, LINE_EYE_Z), [(0, 0.03), (1, 0.03)], "iron", sides=8, smooth=False)   # the line's eye

    reel = Shape(name + "_reel")   # the line's drum under the stock's tail: spin it about local x to pay out or wind in
    reel.cyl((-0.09, 0.0, 0.0), (0.09, 0.0, 0.0), 0.07, "rope", sides=10, chamfer=0.0)
    for x in (-0.1, 0.1):
        reel.cyl((x - 0.01, 0.0, 0.0), (x + 0.01, 0.0, 0.0), 0.1, "peg", sides=10, chamfer=0.0)
    reel.cyl((0.11, 0.0, 0.0), (0.11, -0.12, -0.04), 0.014, "iron_dark", sides=6, chamfer=0.0)

    line = Shape(name + "_line")   # tied at the eye (its origin) and to the harpoon's tail: stretch it along local z as the harpoon flies
    line.cyl((0.0, 0.0, 0.0), (0.0, 0.0, LINE_LONG), 0.01, "rope", sides=6, chamfer=0.0)

    h = Shape(name + "_harpoon")   # child of the nock, its tail on the cord: fly it out along local z on the shot
    h.cyl((0.0, 0.0, 0.0), (0.0, 0.0, 0.5), 0.022, "iron_dark", sides=6, chamfer=0.0)
    h.lathe((0.0, 0.0, 0.47), (0.0, 0.0, 0.64), [(0, 0.05), (1, 0)], "iron", sides=6, smooth=False)
    for sign in (-1.0, 1.0):
        h.beam((0.0, 0.0, 0.54), (sign * 0.07, 0.0, 0.44), 0.018, "iron")
    h.lathe((0.0, 0.0, -0.02), (0.0, 0.0, 0.02), [(0, 0.03), (1, 0.03)], "rope", sides=6, smooth=False)
    return [t, la, g, reel, line] + bow_parts(name, PROD_ARC, PROD_FRONT, PROD_SPREAD, "iron", 0.032, 0.012) + [h]


PIVOTS.update({"ballista_mast_swivel": BAL_SWIVEL, "ballista_mast_cradle": BAL_CRADLE,
               **bow_pivots("ballista_mast", BAL_CRADLE, BAL_ARC, BAL_FRONT, BAL_SPREAD, BAL_Y),
               "ballista_mast_bolt": bow_pivots("ballista_mast", BAL_CRADLE, BAL_ARC, BAL_FRONT, BAL_SPREAD, BAL_Y)["ballista_mast_nock"],
               "harpoon_pier_launcher": PIER_LAUNCHER, "harpoon_pier_gun": PIER_GUN,
               "harpoon_pier_reel": (PIER_GUN[0], PIER_GUN[1] - 0.09, PIER_GUN[2] - 0.36),
               "harpoon_pier_line": (PIER_GUN[0], PIER_GUN[1] + PROD_Y, PIER_GUN[2] + LINE_EYE_Z),
               **bow_pivots("harpoon_pier", PIER_GUN, PROD_ARC, PROD_FRONT, PROD_SPREAD, PROD_Y),
               "harpoon_pier_harpoon": bow_pivots("harpoon_pier", PIER_GUN, PROD_ARC, PROD_FRONT, PROD_SPREAD, PROD_Y)["harpoon_pier_nock"]})
for _p, _frame in (("ballista_mast", "ballista_mast_cradle"), ("harpoon_pier", "harpoon_pier_gun")):
    CHILDREN.update({f"{_p}_limb_l": _frame, f"{_p}_limb_r": _frame, f"{_p}_cord_l": f"{_p}_limb_l", f"{_p}_cord_r": f"{_p}_limb_r",
                     f"{_p}_nock": _frame})
    EMPTIES[f"{_p}_nock"] = _p
CHILDREN.update({"ballista_mast_cradle": "ballista_mast_swivel", "ballista_mast_bolt": "ballista_mast_nock",
                 "harpoon_pier_gun": "harpoon_pier_launcher", "harpoon_pier_reel": "harpoon_pier_gun",
                 "harpoon_pier_line": "harpoon_pier_gun", "harpoon_pier_harpoon": "harpoon_pier_nock"})


WALL_HIGH = 1.4             # walls stand higher since 8 Nov (DESIGN.md "Walls stand higher"): a little under a tower's floor at 1.55


def build_palisade(name):
    """One tile of wall, long along z as WallRenderer lays it, 0.5 thick, a little lower than a tower."""
    s = Shape(name)
    logs = 4
    r = 0.12
    for k in range(logs):
        z = -HALF + TILE * (k + 0.5) / logs
        top = WALL_HIGH + (0.07 if k % 2 else 0.0)
        s.lathe((0.03, 0.0, z), (0.03, top, z), [(0, r), (0.86, r), (1, 0.03)], "frame" if k % 3 else "table", sides=6)
    for y in (0.36, 0.98):
        s.box((-0.15, y, 0.0), (0.07, 0.1, TILE), "peg", chamfer=0.012)
        for z in (-0.3, 0.3):
            s.cyl((-0.18, y, z), (-0.22, y, z), PEG_R, "frame", sides=6, chamfer=0.0)
    return [s]


def build_wall_plank(name):
    """One tile of plank wall (S6 top row): sawn boards laid flat along z, a square oak post through the middle, a cap rail."""
    s = Shape(name)
    boards, low = 5, 0.06
    h = (WALL_HIGH - 0.06 - low) / boards
    for k in range(boards):
        s.box((0.0, low + h * (k + 0.5), 0.0), (0.08, h - 0.025, TILE), "frame" if k % 3 == 1 else "table", chamfer=0.012)
    s.box((0.0, WALL_HIGH - 0.03, 0.0), (0.14, 0.06, TILE), "frame", chamfer=0.012)
    s.box((0.0, (WALL_HIGH + 0.12) / 2, 0.0), (0.17, WALL_HIGH + 0.12, 0.17), "frame", chamfer=0.02)
    pyramid(s, 0.0, WALL_HIGH + 0.12, 0.0, 0.1, 0.09, "peg")
    for y in (0.35, WALL_HIGH - 0.35):
        for x in (-0.09, 0.09):
            s.cyl((x, y, 0.0), (x * 1.5, y, 0.0), PEG_R - 0.01, "peg", sides=6, chamfer=0.0)
    return [s]


def build_wall_stone(name):
    """One tile of stone wall (S6 option B): cut blocks, a coping course, one merlon a tile, so a run reads as battlements."""
    s = Shape(name)
    body = WALL_HIGH - 0.3
    masonry(s, 0.0, 0.0, 0.44, TILE, 0.0, body, course=0.27, block=0.5)
    s.box((0.0, body + 0.04, 0.0), (0.5, 0.08, TILE), "cut_stone", chamfer=0.02)
    s.box((0.0, body + 0.08 + 0.13, -0.25), (0.44, 0.26, 0.42), "cut_stone_dark", chamfer=0.03)
    return [s]


GATE_LONG = 3.0             # the whole gate, three wall pieces long since the grid was halved (8 Nov)
GATE_HINGE = 1.34           # the bar's hinge, off the middle along z


def pyramid(s, x, y, z, half, high, colour):
    """A square pointed cap, its sides along x and z."""
    verts = [(x - half, y, z - half), (x + half, y, z - half), (x + half, y, z + half), (x - half, y, z + half), (x, y + high, z)]
    s.add(verts, [(0, 1, 2, 3), (0, 4, 1), (1, 4, 2), (2, 4, 3), (3, 4, 0)], colour)


def gate_bar(name, z0, z1, colour):
    """The bar, on its hinge at z0 and lying along +z to z1 where it rests: swing it up about local x to open."""
    b = Shape(name + "_bar")
    long = z1 - z0
    b.box((0.0, 0.0, long / 2), (0.1, 0.16, long + 0.04), colour, chamfer=0.015)
    for k in range(5):
        b.box((0.0, 0.0, 0.25 + k * (long - 0.5) / 4), (0.12, 0.18, 0.08), "iron_dark" if colour != "table" else "peg", chamfer=0.01)
    return b


def build_gate(name, kind="wood"):
    """The whole gate, 3 long along z like the wall, origin in its middle. kind: wood (logs), plank (square oak posts),
    stone (two cut stone pillars, an oak bar). Every one keeps its nodes named gate_frame and gate_bar, so world swaps them."""
    s = Shape(name + "_frame")
    end = GATE_HINGE
    if kind == "wood":
        for z, high in ((-end, WALL_HIGH + 0.3), (end, WALL_HIGH + 0.15)):
            s.lathe((0.0, 0.0, z), (0.0, high, z), [(0, 0.13), (0.9, 0.13), (1, 0.04)], "frame", sides=10)
            for y in (0.4, 1.2):
                s.lathe((0.0, y, z), (0.0, y + 0.07, z), [(0, 0.145), (1, 0.145)], "rope", sides=10, smooth=False)
        s.cyl((-0.1, 0.95, -end), (0.1, 0.95, -end), 0.04, "peg", sides=6, chamfer=0.0)
        for x in (-0.09, 0.09):
            s.box((x, 0.98, end), (0.04, 0.2, 0.1), "frame", chamfer=0.0)   # the fork the bar rests in
        return [s, gate_bar(name, -end, end + 0.09, "table")]
    if kind == "plank":
        for z in (-end, end):
            s.box((0.0, (WALL_HIGH + 0.25) / 2, z), (0.24, WALL_HIGH + 0.25, 0.24), "frame", chamfer=0.025)
            pyramid(s, 0.0, WALL_HIGH + 0.25, z, 0.13, 0.12, "peg")
            for y in (0.3, WALL_HIGH - 0.1):
                s.box((0.0, y, z), (0.26, 0.05, 0.26), "iron_dark", chamfer=0.0)
        s.cyl((-0.14, 0.95, -end), (0.14, 0.95, -end), 0.04, "iron_dark", sides=6, chamfer=0.0)
        for x in (-0.09, 0.09):
            s.box((x, 0.98, end - 0.17), (0.04, 0.2, 0.1), "iron_dark", chamfer=0.0)
        return [s, gate_bar(name, -end, end - 0.12, "table")]
    # stone: the pillars stand at the gate's ends; the bar hinges on the inner face of the south pillar
    half, c = 0.3, GATE_LONG / 2 - 0.34      # the cap course, 0.68 wide, ends on the gate's end line
    for z in (-c, c):
        masonry(s, 0.0, z, 0.6, 0.6, 0.0, WALL_HIGH + 0.2, course=0.3, block=0.6)
        s.box((0.0, WALL_HIGH + 0.25, z), (0.68, 0.1, 0.68), "cut_stone", chamfer=0.025)
        pyramid(s, 0.0, WALL_HIGH + 0.3, z, 0.33, 0.24, "cut_stone_dark")
    inner = STONE_GATE_HINGE
    s.box((0.0, 0.95, -inner - 0.04), (0.2, 0.2, 0.08), "iron_dark", chamfer=0.01)   # the hinge plate
    for x in (-0.09, 0.09):
        s.box((x, 0.98, inner + 0.05), (0.04, 0.2, 0.1), "iron_dark", chamfer=0.0)
    return [s, gate_bar(name, -inner, inner, "table")]


def export(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_apply=False, export_materials="EXPORT", export_animations=False, export_cameras=False, export_lights=False)



# ---- Motion strips: each mechanism in its rest, drawn (or loaded) and shot poses, side by side, to check every part
# turns on its real joint. A pose is {part: [moves]}, each move in the game's axes about the part's own pivot:
# ("rx" | "ry" | "rz", degrees), ("move", (x, y, z)), ("scale", s), ("sx" | "sy", s) along one local axis, ("hide",).

GAME = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, -1.0), (0.0, 1.0, 0.0)))   # game to Blender, as game_to_blender


def game_matrix(moves):
    m = Matrix.Identity(3)
    t = Vector((0.0, 0.0, 0.0))
    for move in moves:
        kind = move[0]
        if kind in ("rx", "ry", "rz"):
            a = math.radians(move[1])
            c, sn = math.cos(a), math.sin(a)
            r = {"rx": ((1, 0, 0), (0, c, -sn), (0, sn, c)), "ry": ((c, 0, sn), (0, 1, 0), (-sn, 0, c)),
                 "rz": ((c, -sn, 0), (sn, c, 0), (0, 0, 1))}[kind]
            m = m @ Matrix(r)
        elif kind == "move":
            t += Vector(move[1])
        elif kind == "scale":
            m = m @ Matrix.Diagonal((move[1],) * 3)
        elif kind in ("sx", "sy", "sz"):
            d = [1.0, 1.0, 1.0]
            d["xyz".index(kind[1])] = move[1]
            m = m @ Matrix.Diagonal(d)
    b = GAME @ m @ GAME.inverted()
    out = b.to_4x4()
    out.translation = GAME @ t
    return out


def bow_draw(pull, prefix="arrow_tower", arc=None, front=None, spread=None, y=None):
    """The arrow tower drawn by pull: the nock back along -z, each limb bent at the grip so its tip comes in just enough
    that the cord, which does not stretch, still reaches the nock; each half cord pointed from its tip at the nock.
    The ballista and the harpoon launcher use the same rig under their own prefix and sizes."""
    arc, front = BOW_ARC if arc is None else arc, BOW_FRONT if front is None else front
    spread, y = BOW_SPREAD if spread is None else spread, BOW_Y if y is None else y
    tip = Vector(limb_tip(arc, front, spread, y))
    grip = Vector((0.0, y, front))
    nock = Vector((0.0, y, tip.z - pull))
    long = abs(tip.x)
    best = 0.0
    for k in range(0, 600):
        bend = math.radians(k * 0.05)
        rel = tip - grip
        c, sn = math.cos(bend), math.sin(bend)      # the right limb bends at the grip, its tip in toward the middle and back
        moved = grip + Vector((c * rel.x + sn * rel.z, rel.y, -sn * rel.x + c * rel.z))
        if (nock - moved).length <= long:
            best = bend
            break
        best = bend
    rel = tip - grip
    c, sn = math.cos(best), math.sin(best)
    t_r = grip + Vector((c * rel.x + sn * rel.z, rel.y, -sn * rel.x + c * rel.z))
    d = nock - t_r
    # the right cord runs along local -x at rest; in the bent limb's frame it must point along d
    phi_world = math.atan2(d.z, -d.x)            # ry by phi maps -x to (-cos, 0, sin)
    phi = phi_world - best
    deg_bend, deg_phi = math.degrees(best), math.degrees(phi)
    return {f"{prefix}_nock": [("move", (0.0, 0.0, -pull))],
            f"{prefix}_limb_r": [("ry", deg_bend)], f"{prefix}_limb_l": [("ry", -deg_bend)],
            f"{prefix}_cord_r": [("ry", deg_phi), ("sx", d.length / long)],
            f"{prefix}_cord_l": [("ry", -deg_phi), ("sx", d.length / long)]}


HIDE = [("hide",)]
STRIPS = [
    ("motion_arrow_tower", "arrow_tower", [{}, bow_draw(0.22), {"arrow_tower_bolt": HIDE}], 2.0, 1.95, 6.8, 62.0),
    ("motion_catapult", "catapult", [{}, {"catapult_turn": [("ry", 45.0)]},
                                     {"catapult_turn": [("ry", 45.0)], "catapult_arm": [("rx", 78.0)], "catapult_stone": HIDE}], 3.6, CAT_DECK + 0.6, 12.0, 30.0),
    *[(f"motion_flame_tower{v}", f"flame_tower{v}", [{"flame_tower_breath": HIDE},
                                                     {"flame_tower_ball": [("scale", 1.35)], "flame_tower_fire": [("scale", 1.4)], "flame_tower_breath": HIDE},
                                                     {"flame_tower_ball": [("scale", 1.25)], "flame_tower_fire": [("rx", 35.0), ("scale", 1.3)],
                                                      "flame_tower_breath": [("sz", 2.0)]}], 3.2, 1.7, 9.5, 24.0)
      for v in ("", "_stone")],
    *[(f"motion_frost_tower{v}", f"frost_tower{v}", [{}, {"frost_tower_crystal": [("ry", 45.0), ("scale", 1.2)], "frost_tower_motes": [("ry", 90.0)]},
                                                     {"frost_tower_crystal": [("ry", 90.0), ("scale", 0.6)], "frost_tower_motes": [("ry", 180.0)],
                                                      "frost_tower_shard": [("move", (0.0, -0.15, 1.5))]}], 2.6, 1.9, 9.5, 24.0)
      for v in ("", "_stone")],
    ("motion_tesla_tower", "tesla_tower", [{f"tesla_tower_spark_{k}": HIDE for k in (1, 2, 3)},
                                           {"tesla_tower_coil": [("ry", 30.0)]},
                                           {"tesla_tower_coil": [("ry", 60.0)], "tesla_tower_spark_1": [("ry", 40.0), ("scale", 1.4)],
                                            "tesla_tower_spark_2": HIDE, "tesla_tower_spark_3": HIDE}], 2.4, 2.0, 8.0, 28.0),
    ("motion_holy_tower", "holy_tower", [{"holy_tower_light": [("scale", 0.0)]}, {"holy_tower_light": [("scale", 0.6)]},
                                         {"holy_tower_light": [("scale", 1.6)]}], 2.4, 1.8, 7.5, 28.0),
    ("motion_forge", "forge", [{}, {"forge_hammer": [("rz", -40.0)]}, {"forge_hammer": [("rz", 8.0)]}], 3.4, 1.0, 12.0, 28.0),
    ("motion_saw_and_mason", "saw_table", [{}, {"saw_table_blade": [("rx", 15.0)]}, {"saw_table_blade": [("rx", 30.0)]}], 3.4, 0.4, 11.0, 40.0),
    ("motion_mine", "mine", [{}, {"mine_windlass": [("rx", 140.0)], "mine_rope": [("sy", (MINE_ROPE - 0.24) / MINE_ROPE)], "mine_bucket": [("move", (0.0, 0.24, 0.0))]},
                             {"mine_windlass": [("rx", 260.0)], "mine_rope": [("sy", (MINE_ROPE - 0.44) / MINE_ROPE)], "mine_bucket": [("move", (0.0, 0.44, 0.0))]}], 2.4, 0.6, 8.0, 30.0),
    ("motion_gate", "gate", [{}, {"gate_bar": [("rx", -40.0)]}, {"gate_bar": [("rx", -80.0)]}], 3.0, 0.8, 7.5, 30.0),
    ("motion_gate_plank", "gate_plank", [{}, {"gate_bar": [("rx", -40.0)]}, {"gate_bar": [("rx", -80.0)]}], 3.0, 0.8, 7.5, 30.0),
    ("motion_gate_stone", "gate_stone", [{}, {"gate_bar": [("rx", -40.0)]}, {"gate_bar": [("rx", -80.0)]}], 3.0, 0.8, 7.5, 30.0),
    ("motion_catapult_stone", "catapult_stone", [{}, {"catapult_turn": [("ry", 45.0)]},
                                                 {"catapult_turn": [("ry", 45.0)], "catapult_arm": [("rx", 78.0)], "catapult_stone": HIDE}], 3.6, CAT_DECK + 0.6, 12.0, 30.0),
    ("motion_unloader", "unloader", [{}, {"unloader_crate": [("rx", -20.0)]}, {"unloader_crate": [("rx", 25.0)]}], 2.4, 0.6, 7.5, 30.0),
]


_BAL_AIM = {"ballista_mast_swivel": [("ry", 35.0)], "ballista_mast_cradle": [("rx", -30.0)]}
_PIER_AIM = {"harpoon_pier_launcher": [("ry", 25.0)], "harpoon_pier_gun": [("rx", -6.0)]}
_PIER_SHOT = 0.9   # how far the harpoon has flown in the third picture, the line paid out behind it
STRIPS += [
    ("motion_ballista_mast", "ballista_mast", [{}, {**bow_draw(0.24, "ballista_mast", BAL_ARC, BAL_FRONT, BAL_SPREAD, BAL_Y), **_BAL_AIM},
                                               {**_BAL_AIM, "ballista_mast_bolt": HIDE}], 3.0, MAST_NEST, 10.0, 22.0),
    ("motion_harpoon_pier", "harpoon_pier", [{}, {**bow_draw(0.18, "harpoon_pier", PROD_ARC, PROD_FRONT, PROD_SPREAD, PROD_Y), **_PIER_AIM,
                                                  "harpoon_pier_line": [("sz", (LINE_LONG - 0.18) / LINE_LONG)]},
                                             {**_PIER_AIM, "harpoon_pier_harpoon": [("move", (0.0, 0.0, _PIER_SHOT))],
                                              "harpoon_pier_line": [("sz", (LINE_LONG + _PIER_SHOT) / LINE_LONG)],
                                              "harpoon_pier_reel": [("rx", 140.0)]}], 4.6, PIER_DECK + 0.5, 13.0, 26.0),
]
# Close up on the two launchers alone (the camera at the weapon, the rest of the tower out of the frame).
STRIPS += [
    ("motion_ballista_close", "ballista_mast", [STRIPS[-2][2][0], STRIPS[-2][2][1], STRIPS[-2][2][2]], 3.0, BAL_CRADLE[1] + 0.05, 2.1, 30.0),
    ("motion_harpoon_close", "harpoon_pier", [STRIPS[-1][2][0], STRIPS[-1][2][1],
                                              {**_PIER_AIM, "harpoon_pier_harpoon": [("move", (0.0, 0.0, 0.35))],
                                               "harpoon_pier_line": [("sz", (LINE_LONG + 0.35) / LINE_LONG)],
                                               "harpoon_pier_reel": [("rx", 60.0)]}], 3.5, PIER_GUN[1] + 0.05, 2.4, 30.0),
]
YAW = {"motion_gate": 90.0, "motion_gate_plank": 90.0, "motion_gate_stone": 90.0, "motion_unloader": 90.0,
       "motion_flame_tower": 40.0, "motion_flame_tower_stone": 40.0, "motion_frost_tower": 40.0, "motion_frost_tower_stone": 40.0,
       "motion_ballista_mast": 50.0, "motion_harpoon_pier": 70.0, "motion_ballista_close": 50.0, "motion_harpoon_close": 60.0}   # turned so the camera sees the swing from the side


def tie_report(file, i, copies):
    """Prints how far each cord half's free end is from its nock, and the harpoon line's ends from the eye and the tail."""
    bpy.context.view_layer.update()
    by = {ob.name.split("#")[0]: c for ob, c in copies.items()}

    def far_end(c):
        v = max(c.data.vertices, key=lambda v: v.co.length)
        return c.matrix_world @ v.co

    for name, c in by.items():
        if "_cord_" in name:
            nock = by[name.split("_cord_")[0] + "_nock"]
            print(f"{file} {i}: {name} free end {(far_end(c) - nock.matrix_world.translation).length * 100:.1f} cm from the nock")
    if "harpoon_pier_line" in by:
        line, harpoon = by["harpoon_pier_line"], by["harpoon_pier_harpoon"]
        print(f"{file} {i}: line far end {(far_end(line) - harpoon.matrix_world.translation).length * 100:.1f} cm from the harpoon's tail")


def close_up(scene, cam, file, xs, high, far, pitch):
    """One square picture per pose, the camera on that pose alone, joined side by side into one file."""
    import numpy
    keep = scene.render.resolution_x, scene.render.resolution_y
    scene.render.resolution_x = scene.render.resolution_y = 900
    parts = []
    for k, x in enumerate(xs):
        target = Vector(game_to_blender((x, high, 0.0)))
        cam.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * far
        cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
        path = os.path.join(RENDERS, f".{file}_{k}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        px = numpy.empty(900 * 900 * 4, dtype=numpy.float32)
        img.pixels.foreach_get(px)
        parts.append(px.reshape(900, 900, 4))
        bpy.data.images.remove(img)
        os.remove(path)
    joined = numpy.concatenate(parts, axis=1)
    out = bpy.data.images.new(file, joined.shape[1], joined.shape[0], alpha=False)
    out.pixels.foreach_set(joined.ravel())
    out.filepath_raw = os.path.join(RENDERS, file + ".png")
    out.file_format = "PNG"
    out.save()
    scene.render.resolution_x, scene.render.resolution_y = keep


def render_strips(models, scene, cam):
    root_x = -150.0   # on the ground, apart from the other pictures
    for k, (file, model, poses, gap, high, far, degrees) in enumerate(STRIPS):
        if model not in models:   # 17 Nov: the ballista mast moved to Art/Feel/ballista; its strips go with it
            continue
        base = root_x - k * 14.0
        yaw = YAW.get(file, 0.0)
        made = []
        for i, pose in enumerate(poses):
            holder = bpy.data.objects.new(f"{file}_{i}", None)
            holder.location = game_to_blender((base + i * gap, 0.0, 0.0))
            holder.rotation_euler = (0.0, 0.0, -math.radians(yaw))
            scene.collection.objects.link(holder)
            made.append(holder)
            copies = {}
            for ob in models[model]:
                c = ob.copy()
                c.hide_render = False
                c.hide_viewport = False
                scene.collection.objects.link(c)
                copies[ob] = c
                made.append(c)
            for ob, c in copies.items():
                c.parent = copies[ob.parent] if ob.parent in copies else holder
                part = ob.name.split("#")[0]
                if part in pose:
                    if ("hide",) in pose[part]:
                        c.hide_render = True
                    c.matrix_basis = ob.matrix_basis @ game_matrix(pose[part])
            if file.endswith("_close"):
                tie_report(file, i, copies)
        bpy.context.view_layer.update()
        pitch = math.radians(degrees)
        if file.endswith("_close"):
            close_up(scene, cam, file, [base + i * gap for i in range(len(poses))], high, far, pitch)
        else:
            target = Vector(game_to_blender((base + gap, high, 0.0)))
            cam.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * far * 1.3
            cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
            scene.render.filepath = os.path.join(RENDERS, file + ".png")
            bpy.ops.render.render(write_still=True)
        for ob in made:
            ob.hide_render = True


AXIS_X, AXIS_GAP = 240.0, 6.0
# maker, item in, (height, z) of the item shown inside it, item out
AXIS = [("saw_table", "wood", (TOP, 0.45), "plank"), ("mason", "stone", (TOP, 0.45), "block"),
        ("forge", "iron_ore", (0.49, 0.5), "iron"),
        ("combiner", "wood", (0.65, 0.58), "iron_arrow")]


def stage(models, palette_mat):
    """Everything laid out in a single picture from the game's camera: Yaw 0, pitch 50."""
    scene = bpy.context.scene
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-400, -300, -0.002), (300, -300, -0.002), (300, 300, -0.002), (-400, 300, -0.002)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", ground)
    grass = bpy.data.materials.new("grass")
    grass.use_nodes = True
    grass.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    grass.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    ground.materials.append(grass)
    scene.collection.objects.link(g)

    def place(name, x, z, yaw=0.0, y=0.0, show=None):
        for ob in models.get(name, []):   # a model built elsewhere now (the ballista mast, feel) is left off the stage
            if show is not None and not show(ob.name):
                continue
            if "_breath" in ob.name:   # the flame tower's shot is hidden at rest
                continue
            copy = ob.copy()
            copy.parent = None     # a loaded bolt or stone: placed from where it really stands, not under the hidden original
            copy.matrix_basis = Matrix.Translation((-x, -z, y)) @ Matrix.Rotation(-math.radians(yaw), 4, "Z") @ ob.matrix_world
            scene.collection.objects.link(copy)

    # Every piece on its own, back row. Belt tiles are 1 by 1 since the grid was halved (8 Nov).
    def junction(only):
        return lambda n: not n.startswith("belt_junction_arm") and not n.startswith("belt_junction_arrow") or any(
            n in (f"belt_junction_arm_{k}", f"belt_junction_arm_{k}_{w}", f"belt_junction_arrow_{k}_{w}") for k, w in only)

    for i, name in enumerate(("belt_straight", "belt_turn_from_right", "belt_turn_from_left", "belt_bridge", "belt_end")):
        place(name, -4.5 + i * 1.5, 3.25)
    place("belt_junction", 3.0, 3.25, show=junction([('s', 'in'), ('e', 'out'), ('w', 'out'), ('n', 'out')]))       # one in, three out
    place("belt_junction", 4.5, 3.25, show=junction([('n', 'in'), ('e', 'in'), ('w', 'in'), ('s', 'out')]))         # three in, one out
    # A joined run: four tiles to the right, over a crossing belt, round a turn, with an end roller at each end.
    for x in (-4, -3, -1):
        place("belt_straight", x, 0, 90)
    place("belt_bridge", -2, 0, 90)
    place("belt_end", -4, 0, 270)
    place("belt_turn_from_left", 0, 0)
    place("belt_straight", 0, 1)
    place("belt_end", 0, 1)
    for z in (-1, 0, 1):
        place("belt_straight", -2, z)
    place("belt_end", -2, 1)
    place("belt_end", -2, -1, 180)
    place("item_wood", -3.6, 0, 90, TOP)
    place("item_plank", -2.9, 0, 90, TOP)
    place("item_arrow", -2, 0, 90, TOP + DECK)
    place("item_coal", -2, -0.9, 0, TOP)
    place("item_iron_ore", -1.1, 0, 90, TOP)
    # A junction with three belts, right of the run: in from the south, out east and west, nothing north.
    place("belt_junction", 3, 0, show=junction([('s', 'in'), ('e', 'out'), ('w', 'out')]))
    place("belt_straight", 3, -1)
    place("belt_end", 3, -1, 180)
    place("belt_straight", 4, 0, 90)
    place("belt_end", 4, 0, 90)
    place("belt_straight", 2, 0, 270)
    place("belt_end", 2, 0, 270)
    # The items, front row.
    names = [n for n in models if n.startswith("item_")]
    for i, name in enumerate(names):
        place(name, -7.2 + (i % 9) * 1.8, -5.0 - (i // 9) * 1.6, 20.0)

    # The machines, far off to one side with a view of their own: bundles in, planks out, across the saw's 3 by 3 deck.
    for z in (-2, 2):
        place("belt_straight", 40, z)
    place("belt_end", 40, -2, 180)
    place("belt_end", 40, 2)
    place("saw_table", 40, 0)
    place("item_wood", 40, -1.6, 0, TOP)
    place("item_plank", 40, 1.7, 0, TOP)
    place("storehouse_rack", 45.5, 0)
    place("arrow_tower", 50, 0)

    for i, name in enumerate(("lumber_camp", "mine", "mason", "forge", "kiln", "combiner")):
        place(name, 60.0 + i * 3.6, 0)

    for name, x in (("unloader", 103), ("hearthfire", 108), ("catapult", 113.5), ("flame_tower", 117.5), ("frost_tower", 120.5),
                    ("tesla_tower", 123.5), ("holy_tower", 126.5)):
        place(name, float(x), 0)
    for z in (-3, -2, -1):
        place("palisade", 129.5, float(z))
    place("gate", 129.5, 1.0)

    # Stone upgrades beside their oak model: towers and the catapult, then the makers on stone decks.
    for name, x in (("arrow_tower", 150), ("arrow_tower_stone", 152.5), ("tesla_tower", 155.5), ("tesla_tower_stone", 158),
                    ("holy_tower", 161), ("holy_tower_stone", 163.5), ("catapult", 167.5), ("catapult_stone", 171.5)):
        place(name, float(x), 0)
    for name, x in (("mason_stone", 153.6), ("forge_stone", 157.2), ("kiln_stone", 160.8),
                    ("combiner_stone", 164.4), ("storehouse_rack_stone", 169), ("mine_stone", 176)):
        place(name, float(x), -5.0)

    # The wall check: each wall a run of three pieces and its gate, across the camera's view, a base behind it, a tower beside.
    for k, (wall, gate) in enumerate((("palisade", "gate"), ("wall_plank", "gate_plank"), ("wall_stone", "gate_stone"))):
        x0 = 190.0 + k * 7.0
        for i in range(3):
            place(wall, x0 + i + 0.5, 0.0, 90)
        place(gate, x0 + 4.5, 0.0, 90)
    place("arrow_tower", 212.5, 0.0)
    place("arrow_tower_stone", 212.5, 3.0)
    for x in range(190, 211):
        place("belt_straight", float(x) + 0.5, 1.5, 90)
        if x % 2 == 0:
            place("item_wood" if x % 4 else "item_block", float(x) + 0.5, 1.5, 90, TOP)
    for x in (193.5, 200.5, 207.5):
        place("saw_table", x, 3.5)

    place("outpost", 290.0, 0.0)
    # The spires (8 Nov evening): flame and frost, wood then stone.
    for name, x in (("flame_tower", 380.0), ("flame_tower_stone", 382.5), ("frost_tower", 385.5), ("frost_tower_stone", 388.0)):
        place(name, x, 0.0)
    # The water belt over a strip of water: two straight tiles and a turn.
    place("belt_water_straight", 370.0, -1.0)
    place("belt_water_straight", 370.0, 0.0)
    place("belt_water_turn_from_left", 370.0, 1.0)
    place("belt_water_straight", 371.0, 1.0, 90)
    place("item_wood", 370.0, 0.0, 0, TOP)
    pond = bpy.data.meshes.new("pond")
    pond.from_pydata([(-368.6, 2.0, 0.035), (-372.4, 2.0, 0.035), (-372.4, -2.6, 0.035), (-368.6, -2.6, 0.035)], [], [(0, 1, 2, 3)])
    pond_water = bpy.data.materials.new("pond_water")
    pond_water.use_nodes = True
    pond_water.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.35, 0.62, 1.0)
    pond.materials.append(pond_water)
    scene.collection.objects.link(bpy.data.objects.new("pond", pond))
    # The saw blade along the path (8 Nov evening): rest, and a log half through the blade, from the front and the side.
    for x, yaw in ((340.0, 0.0), (350.0, 90.0)):
        place("saw_table", x, 0.0, yaw)
        place("saw_table", x + 3.6, 0.0, yaw)
        place("item_wood", x + 3.6, 0.0, yaw, TOP)
    # The second wave towers, the pier at a strip of water (its +z half over it).
    place("ballista_mast", 300.0, 0.0)
    place("harpoon_pier", 303.5, 0.0)
    pool = bpy.data.meshes.new("pool")
    pool.from_pydata([(-302.0, 0.0, 0.03), (-305.5, 0.0, 0.03), (-305.5, -3.0, 0.03), (-302.0, -3.0, 0.03)], [], [(0, 1, 2, 3)])
    water = bpy.data.materials.new("water")
    water.use_nodes = True
    water.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.35, 0.62, 1.0)
    pool.materials.append(water)
    scene.collection.objects.link(bpy.data.objects.new("pool", pool))
    place("outpost_stone", 292.5, 0.0)

    # The maker axis (8 Nov): each maker with its in belt at the back (north), its out belt at the front (south), an item
    # on each and one in the machine.
    for k, (maker, item_in, (my, mz), item_out) in enumerate(AXIS):
        x = AXIS_X + k * AXIS_GAP
        place(maker, x, 0.0)
        for z in (2.0, 3.0, -2.0, -3.0):
            place("belt_straight", x, z, 180)
        place("item_" + item_in, x, 2.5, 0, TOP)
        place("item_" + item_in, x, mz, 0, my)
        place("item_" + item_out, x, -2.6, 0, TOP)

    for obs in models.values():
        for ob in obs:
            ob.hide_render = True
            ob.hide_viewport = True

    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 1.6
    sun.angle = math.radians(8)
    s = bpy.data.objects.new("sun", sun)
    s.rotation_euler = (math.radians(50), math.radians(25), math.radians(-30))
    scene.collection.objects.link(s)
    world = bpy.data.worlds.new("world")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.62
    scene.world = world

    cam = bpy.data.cameras.new("cam")
    c = bpy.data.objects.new("cam", cam)
    c.rotation_mode = "QUATERNION"
    scene.collection.objects.link(c)
    scene.camera = c
    scene.render.resolution_x, scene.render.resolution_y = 1800, 1200
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.render.engine = "BLENDER_EEVEE"
    cam.lens = 50
    # File, spot looked at (Blender x, y), distance, pitch. The camera's pitch goes from 34 close up to 68 far out.
    for name, x, y, far, degrees in (("oak_family", 0.0, 0.8, 22.0, 46.0), ("oak_close", 1.0, 0.0, 8.0, 34.0), ("oak_items", 0.0, 5.8, 22.0, 40.0), ("oak_machines", -45.0, 0.0, 17.0, 38.0), ("oak_makers", -68.0, 0.3, 33.0, 40.0), ("oak_defence", -116.0, 0.3, 50.0, 40.0), ("oak_towers", -122.0, 0.8, 21.0, 34.0), ("oak_catapult", -113.5, 0.0, 10.0, 36.0), ("oak_unloader", -103.0, 0.0, 9.0, 36.0), ("oak_router", -3.75, -3.25, 5.0, 52.0),
                                     ("stone_towers", -161.0, -0.8, 34.0, 36.0), ("stone_makers", -163.0, 5.0, 36.0, 42.0),
                                     ("stone_walls_60", -201.5, -1.8, 34.0, 60.0), ("stone_walls_close", -204.0, -1.0, 14.0, 60.0),
                                     ("axis_makers", -(AXIS_X + AXIS_GAP * 2.5), 0.0, 46.0, 60.0),
                                     ("oak_outpost", -291.25, -0.6, 11.0, 42.0), ("wave2_towers", -301.75, -1.2, 15.0, 36.0),
                                     ("saw_blade_front", -341.8, 0.0, 9.5, 30.0), ("belt_water", -370.5, -0.3, 5.5, 26.0), ("spires", -384.0, -1.6, 15.0, 22.0), ("belt_water_low", -370.5, -0.3, 4.2, 9.0), ("catapult_turntable", -113.5, 0.0, 9.0, 40.0), ("saw_blade_side", -351.8, 0.0, 9.5, 30.0)) + tuple(
                                     ("axis_" + m, -(AXIS_X + AXIS_GAP * k), 0.0, 12.0, 60.0) for k, (m, *_) in enumerate(AXIS)):
        target = Vector((x, y, 0.0))
        pitch = math.radians(degrees)
        c.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * far
        c.rotation_quaternion = (target - c.location).to_track_quat("-Z", "Y")
        scene.render.filepath = os.path.join(RENDERS, name + ".png")
        bpy.ops.render.render(write_still=True)
    render_strips(models, scene, c)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    palette, slats = write_pictures()
    oak = material("oak", palette)
    band = material("oak_tread", slats)
    pieces = {
        "belt_straight": build_straight("belt_straight"),
        "belt_turn_from_right": build_turn("belt_turn_from_right", "right"),
        "belt_turn_from_left": build_turn("belt_turn_from_left", "left"),
        "belt_bridge": build_bridge("belt_bridge"),
        "belt_junction": build_junction("belt_junction"),
        "belt_overflow": build_overflow("belt_overflow"),
        "belt_end": build_end("belt_end"),
        "belt_water_straight": build_water_belt("belt_water_straight"),
        "belt_water_turn_from_right": build_water_belt("belt_water_turn_from_right", "right"),
        "belt_water_turn_from_left": build_water_belt("belt_water_turn_from_left", "left"),
        # saw_table, lumber_camp and their stone versions: built by feel since 18 Nov (Art/Feel/wood-set, soft edges and a lantern);
        # build_saw_table, build_lumber_camp, maker_deck and stump stay here, feel's builder imports them
        "storehouse_rack": build_rack("storehouse_rack"),
        # arrow_tower, arrow_tower_stone, catapult: built by feel since 17 Nov (Art/Feel/wood-set); their builders stay for reference
        # mine, mine_stone, combiner, combiner_stone: built with all their steps by docs/art/wood-set/gather_headless.py since
        # 27 Nov (the nodding pick, card FTT-338; the fletcher, FTT-299), so a rerun here cannot bring the old ones back;
        # build_mine and build_combiner stay for reference
        "mason": build_mason("mason"),
        "forge": build_forge("forge"),
        "outpost": build_outpost("outpost"),
        "unloader": build_unloader("unloader"),
        "hearthfire": build_hearthfire("hearthfire"),
        # 17 Nov (Yassine, one special): the flame, frost and light towers, harpoon pier, kiln, pot maker and their items are no
        # longer built; their builders stay for reference.
        "tesla_tower": build_tesla_tower("tesla_tower"),
        # ballista_mast: built by feel since 17 Nov (Art/Feel/ballista/ballista_mast.glb); build_ballista_mast stays for reference
        "palisade": build_palisade("palisade"),
        "gate": build_gate("gate"),
        "wall_plank": build_wall_plank("wall_plank"),
        "wall_stone": build_wall_stone("wall_stone"),
        "gate_plank": build_gate("gate", "plank"),
        "gate_stone": build_gate("gate", "stone"),
        # Stone upgrades (8 Nov, DESIGN.md "The stone picks"): the same part names and pivots as the oak model.
        "tesla_tower_stone": build_tesla_tower("tesla_tower", True),
        # catapult_stone: built by feel since 18 Nov (Art/Feel/wood-set), like the oak catapult
        "mason_stone": build_mason("mason", True),
        "forge_stone": build_forge("forge", True),
        "outpost_stone": build_outpost("outpost", True),
        "storehouse_rack_stone": build_rack("storehouse_rack", True),
        "item_wood": build_wood("item_wood"),
        "item_plank": build_plank("item_plank"),
        "item_stone": build_stone("item_stone"),
        "item_coal": build_coal("item_coal"),
        "item_iron_ore": build_ore("item_iron_ore", "rust", 11),
        "item_copper": build_ore("item_copper", "copper", 31),
        "item_silver": build_ore("item_silver", "silver", 41),
        "item_iron": build_ingots("item_iron"),
        "item_block": build_blocks("item_block"),
        "item_arrow": build_arrow("item_arrow", "frame", "plank"),
        "item_stone_arrow": build_arrow("item_stone_arrow", "stone", "stone"),
        "item_iron_arrow": build_arrow("item_iron_arrow", "iron_dark", "iron_dark"),
    }
    models = {}
    for name, shapes in pieces.items():
        if name.startswith("item_"):
            low = min(p[1] for p in shapes[0].v)
            high = max(p[1] for p in shapes[0].v) - low
            squash = min(1.0, ITEM_HIGH / high)   # low enough to pass under a bridge deck
            shapes[0].v = [(p[0], (p[1] - low) * squash, p[2]) for p in shapes[0].v]
        # A variant file (a stone upgrade, the plank or stone gate) uses the oak model's part names. Blender names must be
        # unique, so the oak objects step aside while the variant is made and exported, then the variant steps aside.
        base = name[:-len("_stone")] if name.endswith("_stone") and name not in ("item_stone", "wall_stone") else name
        base = "gate" if name in ("gate_plank", "gate_stone") else base
        taken = [sh.name for sh in shapes] + [e for e, owner in EMPTIES.items() if owner == base]
        held = []
        for n in taken if base != name else []:
            for store in (bpy.data.objects, bpy.data.meshes):
                if n in store:
                    store[n].name = n + "#held"
                    held.append((store[n + "#held"], n))
        models[name] = [s.object(band if s.vuv is not None else oak, tread=s.vuv is not None) for s in shapes]
        for empty, owner in EMPTIES.items():
            if owner == base:
                e = bpy.data.objects.new(empty, None)
                e.empty_display_size = 0.05
                bpy.context.scene.collection.objects.link(e)
                models[name].append(e)
        pivots = {**PIVOTS, **VARIANT_PIVOTS.get(name, {})}
        for ob in models[name]:
            if ob.name in pivots:
                ob.location = game_to_blender(pivots[ob.name])
        for child, parent in CHILDREN.items():
            if child in bpy.data.objects and bpy.data.objects[child] in models[name]:
                c, p = bpy.data.objects[child], bpy.data.objects[parent]
                c.parent = p
                c.matrix_parent_inverse = Matrix()   # the child's node holds its pivot as seen from its parent's pivot
                c.location = Vector(game_to_blender(pivots[child])) - Vector(game_to_blender(pivots[parent]))
        bpy.context.view_layer.update()
        export(os.path.join(HERE, name + ".glb"), models[name])
        if base != name:
            for ob in models[name]:
                if ob.data is not None:
                    ob.data.name = ob.data.name + "#" + name
                ob.name = ob.name + "#" + name
            for thing, n in held:
                thing.name = n
    stage(models, oak)


if __name__ == "__main__":   # build_creatures.py imports this file for its shapes and must not run it
    main()
