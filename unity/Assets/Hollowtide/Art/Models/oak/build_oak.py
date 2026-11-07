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

HERE = os.path.dirname(os.path.abspath(__file__))

# Sizes in Unity units. One tile is 2 by 2.
TILE = 2.0
HALF = TILE / 2
WIDTH = 0.9          # BeltRenderer.Width
TOP = 0.24           # BeltRenderer.Top: items ride at this height
RAIL = 0.09          # side rail width
RAIL_LOW = 0.12      # underside of the frame
RAIL_UP = 0.04       # how far a rail stands above the tread
LEG_X = 0.37         # legs, off the middle line
LEG_R = 0.075
PEG_R = 0.05
FORK = 1.0           # BeltRenderer.ForkSize
DECK = 0.55          # BeltRenderer.Deck
DECK_FLAT = 0.55     # BeltRenderer.DeckFlat
POST = 0.62          # BeltRenderer.Post
SEG_TURN = 10        # BeltRenderer.TileSeg
SEG_BRIDGE = 12      # BeltRenderer.BridgeSeg is 20; 12 follows the same curve closely enough
ITEM_LONG = 0.6      # item length in Unity units
ITEM_HIGH = 0.42     # tallest an item may stand: 0.24 tread + 0.42 is under the deck at 0.67
SLATS = 4            # slats drawn in one tile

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
    "rust": (0.70, 0.38, 0.22),
    "iron": (0.56, 0.59, 0.64),
    "leaf": (0.18, 0.66, 0.31),
    "crystal": (0.31, 0.72, 0.91),
    "crystal_light": (0.62, 0.89, 0.98),
}
CELL = 16
GRID = 8


def cell_uv(name):
    i = list(COLOURS).index(name)
    return ((i % GRID + 0.5) / GRID, (i // GRID + 0.5) / GRID)


def write_pictures():
    """The palette and the slat strip, both tiny. Returns the two Blender images."""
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
    palette.filepath_raw = os.path.join(HERE, "oak_palette.png")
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
    slats.filepath_raw = os.path.join(HERE, "oak_slats.png")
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
        return (w * w * x, 0.0, u * u), (ax / d, 0.0, az / d)
    return path


def rise(along):
    t = max(0.0, min(1.0, (1.0 - abs(along)) / (1.0 - DECK_FLAT)))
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


def build_straight(name):
    frame = Shape(name + "_frame")
    rails(frame, straight(), 1)
    leg_pair(frame, (0.0, 0.0, 0.0), (0.0, 0.0, 1.0))
    return [frame, tread(name + "_tread", straight(), 1)]


def build_turn(name, kind):
    path = curve(kind)
    frame = Shape(name + "_frame")
    rails(frame, path, SEG_TURN)
    p, along = path(0.5)
    leg_pair(frame, p, along)
    return [frame, tread(name + "_tread", path, SEG_TURN)]


def build_bridge(name):
    frame = Shape(name + "_frame")
    rails(frame, over, SEG_BRIDGE)
    for z in (-POST, POST):
        lift = rise(z)
        for sign in (-1.0, 1.0):
            x = LEG_X * sign
            frame.cyl((x, 0.0, z), (x, lift + RAIL_LOW + 0.03, z), LEG_R, "frame")
            a = (sign * (WIDTH / 2 - 0.02), lift + RAIL_LOW + 0.075, z)
            b = (sign * (WIDTH / 2 + 0.035), lift + RAIL_LOW + 0.075, z)
            frame.cyl(a, b, PEG_R, "peg", sides=8, chamfer=0.01)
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


def build_hub(name, arms):
    """A low plate with corner posts, and one frame and tread per arm so world can leave an arm out."""
    hub = Shape(name + "_hub")
    low = RAIL_LOW
    hub.box((0.0, (low + TOP - 0.01) / 2, 0.0), (FORK, TOP - 0.01 - low, FORK), "frame")
    hub.box((0.0, TOP - 0.02, 0.0), (FORK - 0.16, 0.04, FORK - 0.16), "slat", chamfer=0.008)
    corner = FORK / 2 - 0.08
    for x in (-corner, corner):
        for z in (-corner, corner):
            hub.cyl((x, 0.0, z), (x, low + 0.03, z), LEG_R, "frame")
    shapes = [hub]
    for side, coming_in in arms:
        path = arm_path(SIDES[side], coming_in)
        frame = Shape(f"{name}_arm_{side}")
        rails(frame, path, 1)
        v0, v1 = (0.0, 0.25) if coming_in else (0.75, 1.0)
        shapes += [frame, tread(f"{name}_arm_{side}_tread", path, 1, v0, v1)]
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


def build_ore(name):
    s = lumps(name, [((-0.05, 0.16, -0.12), 0.2, "stone_dark"), ((0.07, 0.16, 0.12), 0.19, "stone_dark"), ((-0.08, 0.31, 0.05), 0.12, "rust")], 11)
    rng = random.Random(5)
    for centre in ((0.13, 0.25, -0.14), (-0.17, 0.2, -0.1), (0.17, 0.2, 0.2), (0.02, 0.28, 0.16)):
        s[0].lump(centre, 0.075, (1.0, 1.0, 1.0), "rust", rng)
    return s


def build_arrow(name):
    s = Shape(name)
    half = ITEM_LONG / 2
    gap = 0.1
    rows = [(-gap, 0.06), (0.0, 0.06), (gap, 0.06), (-gap / 2, 0.06 + gap * 0.9), (gap / 2, 0.06 + gap * 0.9)]
    for x, y in rows:
        s.cyl((x, y, -half), (x, y, half - 0.1), 0.026, "cut", sides=6, chamfer=0.0)
        s.lathe((x, y, half - 0.11), (x, y, half), [(0, 0.058), (1, 0)], "iron", sides=6, smooth=False)
        s.box((x, y, -half + 0.08), (0.095, 0.014, 0.15), "leaf", chamfer=0.0)
        s.box((x, y, -half + 0.08), (0.014, 0.095, 0.15), "leaf", chamfer=0.0)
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


def export(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_apply=False, export_materials="EXPORT", export_animations=False, export_cameras=False, export_lights=False)


def stage(models, palette_mat):
    """Everything laid out in a single picture from the game's camera: Yaw 0, pitch 50."""
    scene = bpy.context.scene
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-60, -60, -0.002), (60, -60, -0.002), (60, 60, -0.002), (-60, 60, -0.002)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", ground)
    grass = bpy.data.materials.new("grass")
    grass.use_nodes = True
    grass.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    grass.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    ground.materials.append(grass)
    scene.collection.objects.link(g)

    def place(name, x, z, yaw=0.0, y=0.0):
        for ob in models[name]:
            copy = ob.copy()
            copy.location = (-x, -z, y)
            copy.rotation_euler = (0.0, 0.0, -math.radians(yaw))
            scene.collection.objects.link(copy)

    # Every piece on its own, back row.
    for i, name in enumerate(("belt_straight", "belt_turn_from_right", "belt_turn_from_left", "belt_bridge", "belt_fork", "belt_merge", "belt_end")):
        place(name, -9.0 + i * 3.0, 6.5)
    # A joined run: four tiles to the right, over a crossing belt, round a turn, with an end roller at each end.
    for x in (-8, -6, -2):
        place("belt_straight", x, 0, 90)
    place("belt_bridge", -4, 0, 90)
    place("belt_end", -8, 0, 270)
    place("belt_turn_from_left", 0, 0)
    place("belt_straight", 0, 2)
    place("belt_end", 0, 2)
    for z in (-2, 0, 2):
        place("belt_straight", -4, z)
    place("belt_end", -4, 2)
    place("belt_end", -4, -2, 180)
    place("item_wood", -7.0, 0, 90, TOP)
    place("item_plank", -5.9, 0, 90, TOP)
    place("item_arrow", -4, 0, 90, TOP + DECK)
    place("item_coal", -4, -1.2, 0, TOP)
    place("item_iron_ore", -2.2, 0, 90, TOP)
    # A fork with two belts, right of the run.
    place("belt_fork", 6, 0)
    place("belt_straight", 6, -2)
    place("belt_end", 6, -2, 180)
    place("belt_straight", 8, 0, 90)
    place("belt_end", 8, 0, 90)
    place("belt_straight", 4, 0, 270)
    place("belt_end", 4, 0, 270)
    # The items, front row.
    for i, name in enumerate(("item_wood", "item_plank", "item_stone", "item_coal", "item_iron_ore", "item_arrow", "item_crystal")):
        place(name, -5.4 + i * 1.8, -5.0, 20.0)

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
    for name, x, y, far, degrees in (("oak_family", 0.0, -0.4, 34.0, 46.0), ("oak_close", 3.6, 0.0, 15.0, 34.0), ("oak_items", 0.0, 5.0, 20.0, 40.0)):
        target = Vector((x, y, 0.0))
        pitch = math.radians(degrees)
        c.location = target + Vector((0.0, math.cos(pitch), math.sin(pitch))) * far
        c.rotation_quaternion = (target - c.location).to_track_quat("-Z", "Y")
        scene.render.filepath = os.path.join(HERE, name + ".png")
        bpy.ops.render.render(write_still=True)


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
        "belt_fork": build_hub("belt_fork", [("back", True), ("left", False), ("right", False)]),
        "belt_merge": build_hub("belt_merge", [("ahead", True), ("left", True), ("right", True), ("back", False)]),
        "belt_end": build_end("belt_end"),
        "item_wood": build_wood("item_wood"),
        "item_plank": build_plank("item_plank"),
        "item_stone": build_stone("item_stone"),
        "item_coal": build_coal("item_coal"),
        "item_iron_ore": build_ore("item_iron_ore"),
        "item_arrow": build_arrow("item_arrow"),
        "item_crystal": build_crystal("item_crystal"),
    }
    models = {}
    for name, shapes in pieces.items():
        if name.startswith("item_"):
            low = min(p[1] for p in shapes[0].v)
            high = max(p[1] for p in shapes[0].v) - low
            squash = min(1.0, ITEM_HIGH / high)   # low enough to pass under a bridge deck
            shapes[0].v = [(p[0], (p[1] - low) * squash, p[2]) for p in shapes[0].v]
        models[name] = [s.object(band if s.vuv is not None else oak, tread=s.vuv is not None) for s in shapes]
        export(os.path.join(HERE, name + ".glb"), models[name])
    stage(models, oak)


main()
