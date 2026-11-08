"""Undead bosses on Quaternius animal rigs: the body mesh is dropped, bone pieces of our own are skinned rigidly to the
rig's bones, so every animation in the pack still plays. Bone white in the KayKit palette, glowing blue eyes.

Run: /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P build_bosses.py -- <vendor folder> <out folder> <renders folder> [boss ...]

Each bone's piece is placed from the vertices that bone moved most in the original body (its "cluster"), so the
skeleton follows the animal's real shape: legs become long bones, the chest becomes ribs, the tail vertebrae, the
head a skull. Round two (8 Nov): every piece about twice as thick, chunky and rounded like the look sheet B1, and the
dragon on the Apatosaurus rig. Each boss also gets a "compare" picture: the sheet's panel and our render side by side.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
VENDOR, OUT, RENDERS = ARGS[0], ARGS[1], ARGS[2]
ONLY = set(ARGS[3:])
HERE = os.path.dirname(os.path.abspath(__file__))
SHEET = os.environ.get("BOSS_SHEET") or os.path.normpath(os.path.join(HERE, "../../../../../../docs/art/belt-themes/B1.png"))

COLOURS = {
    "bone": (0.91, 0.85, 0.74),
    "bone_dark": (0.76, 0.69, 0.58),
    "band": (0.24, 0.34, 0.34),
    "claw": (0.36, 0.37, 0.42),
    "socket": (0.08, 0.09, 0.12),
    "tooth": (0.97, 0.95, 0.88),
    "wood": (0.55, 0.36, 0.22),
    "wood_dark": (0.40, 0.25, 0.15),
    "iron": (0.38, 0.40, 0.45),
}
GLOW = (0.1, 0.55, 1.0)
GRID, CELL = 4, 16
UP = Vector((0, 0, 1))
FWD = Vector((0, -1, 0))   # every creature faces Blender -y (+z after import)


# ---------------------------------------------------------------- materials

def palette_material():
    size = GRID * CELL
    names = list(COLOURS)
    px = [0.0] * (size * size * 4)
    for y in range(size):
        for x in range(size):
            i = x // CELL + y // CELL * GRID
            c = COLOURS[names[i]] if i < len(names) else (1.0, 0.0, 1.0)
            px[(y * size + x) * 4:(y * size + x) * 4 + 4] = [c[0], c[1], c[2], 1.0]
    img = bpy.data.images.new("boss_palette", size, size, alpha=False)
    img.pixels = px
    img.filepath_raw = os.path.join(OUT, "boss_palette.png")
    img.file_format = "PNG"
    img.save()
    m = bpy.data.materials.new("boss_bone")
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.8
    bsdf.inputs["Specular IOR Level"].default_value = 0.2
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def glow_material():
    m = bpy.data.materials.new("boss_glow")
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*GLOW, 1.0)
    bsdf.inputs["Emission Color"].default_value = (*GLOW, 1.0)
    bsdf.inputs["Emission Strength"].default_value = 1.2
    return m


def cell_uv(name):
    i = list(COLOURS).index(name)
    return ((i % GRID + 0.5) / GRID, (i // GRID + 0.5) / GRID)


# ---------------------------------------------------------------- mesh building, in Blender world space

class Skin:
    """One mesh of bone pieces. Each piece belongs wholly to one bone (rigid skinning) and has one colour."""

    def __init__(self):
        self.v, self.f, self.colour, self.bone, self.smooth = [], [], [], [], []

    def add_bm(self, bm, matrix, colour, bone, smooth=False):
        n = len(self.v)
        index = {}
        for i, p in enumerate(bm.verts):
            index[p] = i
            self.v.append(tuple(matrix @ p.co))
            self.bone.append(bone)
        for face in bm.faces:
            self.f.append(tuple(n + index[p] for p in face.verts))
            self.colour.append(colour)
            self.smooth.append(smooth)
        bm.free()

    def box(self, centre, size, colour, bone, rot=Matrix.Identity(3), bevel=0.0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.verts) + list(bm.edges), offset=bevel, segments=1, affect="EDGES", profile=0.5)
        m = Matrix.Translation(centre) @ rot.to_4x4() @ Matrix.Diagonal((*size, 1.0))
        self.add_bm(bm, m, colour, bone)

    def ball(self, centre, radius, colour, bone, squash=(1.0, 1.0, 1.0), rough=0.0, seed=0, rot=None, subdiv=2):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        rng = random.Random(seed)
        for p in bm.verts:
            p.co *= 1.0 + rng.uniform(-rough, rough)
        r = (rot or Matrix.Identity(3)).to_4x4()
        m = Matrix.Translation(centre) @ r @ Matrix.Diagonal((radius * squash[0], radius * squash[1], radius * squash[2], 1.0))
        self.add_bm(bm, m, colour, bone, smooth=True)

    def rod(self, a, b, r0, r1, colour, bone, sides=10, knobs=0.0):
        """A tapered round piece from a to b; knobs adds a round end at each tip, as on a leg bone."""
        a, b = Vector(a), Vector(b)
        d = b - a
        if d.length < 1e-5:
            return
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r0, radius2=max(r1, 0.0005), depth=d.length)
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        self.add_bm(bm, Matrix.Translation((a + b) / 2) @ rot, colour, bone, smooth=True)
        if knobs > 0:
            for p, r in ((a, r0), (b, r1)):
                self.ball(p, max(r, 0.001) * knobs, colour, bone, squash=(1.0, 1.0, 0.85))

    def blade(self, base, tip, width, thick, colour, bone, side=Vector((1, 0, 0))):
        """A flat four sided point from base to tip: wide across `side`, thin the other way (an ear, a flame)."""
        z = (Vector(tip) - Vector(base))
        length = z.length
        z.normalize()
        x = (side - z * side.dot(z)).normalized()
        y = z.cross(x)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=4, radius1=1.0, radius2=0.001, depth=1.0)
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 4, 3, "Z"))
        rot = Matrix((x, y, z)).transposed().to_4x4()
        m = Matrix.Translation((Vector(base) + Vector(tip)) / 2) @ rot @ Matrix.Diagonal((width, thick, length, 1.0))
        self.add_bm(bm, m, colour, bone)

    def tube(self, points, r, colour, bone, sides=8, taper=None):
        """A round tube through a list of points, ends closed. taper lists a radius per point."""
        pts = [Vector(p) for p in points]
        rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            u = t.orthogonal().normalized()
            w = t.cross(u)
            rr = taper[i] if taper else r
            rings.append([p + (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)) * rr for k in range(sides)])
        n = len(self.v)
        for ring in rings:
            for q in ring:
                self.v.append(tuple(q))
                self.bone.append(bone)
        for i in range(len(rings) - 1):
            for k in range(sides):
                k1 = (k + 1) % sides
                self.f.append((n + i * sides + k, n + i * sides + k1, n + (i + 1) * sides + k1, n + (i + 1) * sides + k))
                self.colour.append(colour)
                self.smooth.append(True)
        for i in (0, len(rings) - 1):
            self.f.append(tuple(n + i * sides + k for k in range(sides)))
            self.colour.append(colour)
            self.smooth.append(False)

    def part(self, keep):
        """A new Skin holding only the faces whose colour passes keep, with just the points they use."""
        out = Skin()
        index = {}
        for f, c, sm in zip(self.f, self.colour, self.smooth):
            if not keep(c):
                continue
            for i in f:
                if i not in index:
                    index[i] = len(out.v)
                    out.v.append(self.v[i])
                    out.bone.append(self.bone[i])
            out.f.append(tuple(index[i] for i in f))
            out.colour.append(c)
            out.smooth.append(sm)
        return out

    def to_object(self, name, arm, bone_mat, glow_mat):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        glow_only = all(c == "glow" for c in self.colour)
        me.materials.append(glow_mat if glow_only else bone_mat)
        if not glow_only and "glow" in self.colour:
            me.materials.append(glow_mat)
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            c = self.colour[poly.index]
            poly.material_index = 1 if c == "glow" and not glow_only else 0
            poly.use_smooth = self.smooth[poly.index]
            for li in poly.loop_indices:
                uv.uv[li].vector = cell_uv("bone" if c == "glow" else c)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        groups = {}
        for i, b in enumerate(self.bone):
            if b not in groups:
                groups[b] = ob.vertex_groups.new(name=b)
            groups[b].add([i], 1.0, "REPLACE")
        ob.parent = arm
        ob.matrix_parent_inverse = arm.matrix_world.inverted()
        mod = ob.modifiers.new("Armature", "ARMATURE")
        mod.object = arm
        return ob


# ---------------------------------------------------------------- reading a rig

class Rig:
    def __init__(self, path):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=path)
        self.arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        body = max((o for o in bpy.data.objects if o.type == "MESH" and o.vertex_groups), key=lambda o: len(o.data.vertices))
        names = {g.index: g.name for g in body.vertex_groups}
        own = {}
        for v in body.data.vertices:
            if v.groups:
                g = max(v.groups, key=lambda g: g.weight)
                own.setdefault(names[g.group], []).append(tuple(body.matrix_world @ v.co))
        self.cluster = {k: np.array(v) for k, v in own.items()}
        for o in list(bpy.data.objects):
            if o.type == "MESH":
                bpy.data.objects.remove(o, do_unlink=True)
        mw = self.arm.matrix_world
        self.head = {b.name: mw @ b.head_local for b in self.arm.data.bones}

    def has(self, bone):
        return bone in self.cluster and len(self.cluster[bone]) >= 6

    def box(self, bone):
        c = self.cluster[bone]
        return Vector(c.min(axis=0)), Vector(c.max(axis=0))

    def centre(self, bone):
        return Vector(self.cluster[bone].mean(axis=0))

    def axis(self, bone):
        """The cluster's long axis: its two ends and its thickness across."""
        c = self.cluster[bone]
        mid = c.mean(axis=0)
        u, s, vt = np.linalg.svd(c - mid, full_matrices=False)
        d = vt[0]
        t = (c - mid) @ d
        lo, hi = Vector(mid + d * np.percentile(t, 4)), Vector(mid + d * np.percentile(t, 96))
        across = np.percentile(np.abs((c - mid) @ vt[1]), 90)
        return lo, hi, float(across)

    def fit(self, length, skip=()):
        """Scales the whole rig so it measures this long from nose to tail, standing on the ground, centred.
        Bones in skip are left out of the measure (the dragon's last tail bones carry no pieces)."""
        allp = np.concatenate([v for k, v in self.cluster.items() if k not in skip])
        lo, hi = allp.min(axis=0), allp.max(axis=0)
        k = length / (hi[1] - lo[1])
        centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))
        m = Matrix.Diagonal((k, k, k, 1.0)) @ Matrix.Translation(-centre)
        self.arm.matrix_world = m @ self.arm.matrix_world
        for key in self.cluster:
            c = self.cluster[key]
            self.cluster[key] = (c - np.array(centre)) * k
        for key in self.head:
            self.head[key] = m @ self.head[key]
        self.skip = set(skip)
        return k

    def bend(self, bone, angle):
        """Turns a bone and every bone after it about the x axis through the bone's joint, in the rest pose, so the
        animations play from the new shape. Positive lifts a part that points back (+y), negative one that points forward."""
        arm = self.arm
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        eb = arm.data.edit_bones
        W = arm.matrix_world.copy()
        p = self.head[bone]
        R = Matrix.Translation(p) @ Matrix.Rotation(math.radians(angle), 4, "X") @ Matrix.Translation(-p)
        local = W.inverted() @ R @ W
        names = [bone] + [c.name for c in eb[bone].children_recursive]
        for n in names:
            eb[n].transform(local, scale=False, roll=True)
        bpy.ops.object.mode_set(mode="OBJECT")
        R3 = np.array(R)
        for n in names:
            self.head[n] = R @ self.head[n]
            if n in self.cluster:
                c = self.cluster[n]
                self.cluster[n] = c @ R3[:3, :3].T + R3[:3, 3]

    def shift(self, bone, move):
        """Moves a bone and every bone after it in the rest pose (to shorten a neck)."""
        arm = self.arm
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        eb = arm.data.edit_bones
        W = arm.matrix_world.copy()
        local = W.inverted() @ Matrix.Translation(move) @ W
        names = [bone] + [c.name for c in eb[bone].children_recursive]
        for n in names:
            eb[n].transform(local, scale=False, roll=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        for n in names:
            self.head[n] = self.head[n] + move
            if n in self.cluster:
                self.cluster[n] = self.cluster[n] + np.array(move)

    def points(self):
        return np.concatenate([v for k, v in self.cluster.items() if k not in getattr(self, "skip", ())])


# ---------------------------------------------------------------- bone pieces shared by every boss

def spike(skin, base, length, r, bone, back=Vector((0, 1, 0)), up=UP, colour="bone"):
    """A fat curved spike: up from its base, bending back toward the tail."""
    mid = base + up * length * 0.55 + back * length * 0.12
    tip = base + up * length * 0.95 + back * length * 0.55
    skin.rod(base - up * r * 0.3, mid, r, r * 0.6, colour, bone, sides=8)
    skin.rod(mid, tip, r * 0.6, 0.0, colour, bone, sides=8)


def vertebra(skin, at, r, bone, spike_len=0.0, seed=0, back=Vector((0, 1, 0)), disc=True):
    """A chunky round vertebra with a dark disc behind it, and a spike on top if asked."""
    skin.ball(at, r, "bone", bone, squash=(1.05, 0.85, 0.95), rough=0.04, seed=seed)
    if disc:
        skin.ball(at + back * r * 0.85, r * 0.78, "bone_dark", bone, squash=(1.0, 0.5, 1.0))
    if spike_len > 0:
        spike(skin, at + UP * r * 0.7, spike_len, r * 0.5, bone, back=back)


def hoop(skin, y, half_w, top, bottom, r, bone, gap=0.12, colour="bone"):
    """One pair of fat ribs from the spine round each side, nearly closing under the belly."""
    for side in (-1.0, 1.0):
        pts = []
        for k in range(11):
            a = math.pi * (0.03 + (1.0 - gap) * k / 10)
            pts.append((side * half_w * math.sin(a) * (1.0 + 0.08 * math.sin(a)), y, bottom + (top - bottom) * (0.5 + 0.5 * math.cos(a))))
        skin.tube(pts, r, colour, bone, sides=8, taper=[r * (1.0 - 0.25 * k / 10) for k in range(11)])


def ribs(skin, rig, bone, count, spine_z=None, width=1.1, thick=0.24):
    lo, hi = rig.box(bone)
    w = (hi.x - lo.x) / 2 * width
    top = spine_z if spine_z is not None else hi.z - (hi.z - lo.z) * 0.15
    bottom = lo.z + (hi.z - lo.z) * 0.1
    for i in range(count):
        y = lo.y + (hi.y - lo.y) * (i + 0.5) / count
        hoop(skin, y, w, top, bottom, max(0.02, w * thick), bone)


def leg_chain(skin, rig, chain, r, band_at=None, band_t=0.5, knob=1.45, end_knob=True):
    """A leg along the rig's joints: chain is [(bone, joint it starts at, joint it ends at)]. Every joint gets a big knob."""
    for i, (bone, a, b) in enumerate(chain):
        pa, pb = rig.head[a], rig.head[b]
        rr = r * (1.0 - 0.1 * i)
        skin.rod(pa, pb, rr, rr * 0.85, "bone", bone, sides=10)
        skin.ball(pa, rr * knob, "bone", bone, squash=(1.0, 1.0, 0.9))
        if end_knob:
            skin.ball(pa.lerp(pb, 0.82), rr * 1.15, "bone", bone, squash=(1.0, 1.0, 0.8))   # the knobbed lower end
        if band_at == bone:
            m = pa.lerp(pb, band_t)
            d = (pb - pa).normalized()
            skin.rod(m - d * rr * 0.75, m + d * rr * 0.75, rr * 1.35, rr * 1.35, "band", bone, sides=10)


def paw(skin, rig, bone, claws=3, size=None):
    lo, hi = rig.box(bone)
    c = rig.centre(bone)
    w = size or (hi.x - lo.x) / 2
    pad = Vector((c.x, c.y, lo.z + w * 0.4))
    skin.ball(pad, w * 1.0, "bone", bone, squash=(1.0, 1.15, 0.5))
    for k in range(claws):
        x = c.x + (k - (claws - 1) / 2) * w * 0.62
        base = Vector((x, pad.y, lo.z + w * 0.3)) + FWD * w * 0.6
        skin.rod(base, base + FWD * w * 0.75 + Vector((0, 0, -w * 0.28)), w * 0.3, 0.0, "claw", bone, sides=6)


def eyes(skin, centre, half_gap, r, bone, forward=FWD):
    for side in (-1.0, 1.0):
        p = centre + Vector((side * half_gap, 0, 0))
        skin.ball(p - forward * r * 0.2, r * 1.4, "socket", bone, squash=(1.0, 0.6, 0.9))
        skin.ball(p + forward * r * 0.25, r, "glow", bone, squash=(1.0, 0.7, 0.85))


def teeth(skin, y0, y1, x, z, size, bone, down=True, count=4):
    for k in range(count):
        y = y0 + (y1 - y0) * (k + 0.5) / count
        for side in (-1.0, 1.0):
            p = Vector((side * x, y, z))
            skin.rod(p, p + Vector((0, 0, -size if down else size)), size * 0.4, 0.0, "tooth", bone, sides=5)


def collar(skin, centre, radius, r, bone, cloth=0.0):
    """A studded dark band round the neck, a torn cloth hanging under it when cloth > 0."""
    ring = [centre + Vector((math.cos(a) * radius, math.sin(a) * radius * 0.25, math.sin(a) * radius)) for a in [2 * math.pi * i / 14 for i in range(15)]]
    skin.tube(ring, r, "band", bone, sides=8)
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        skin.ball(centre + Vector((math.cos(a) * (radius + r * 0.8), math.sin(a) * radius * 0.25, math.sin(a) * (radius + r * 0.8))), r * 0.55, "iron", bone)
    if cloth > 0:
        for i, (dx, drop) in enumerate(((-0.55, 1.0), (-0.18, 0.75), (0.18, 1.1), (0.55, 0.8))):
            top = centre + Vector((dx * radius, 0, -radius * 0.7))
            skin.box(top + Vector((0, 0, -cloth * drop / 2)), Vector((radius * 0.4, r * 0.5, cloth * drop)), "band", bone)


def skull(skin, c, r, face, bone, seed=0):
    """A round skull looking along face: cranium, cheek block, dark sockets with blue eyes, a nose hole, teeth."""
    face = Vector(face).normalized()
    side = Vector((-face.y, face.x, 0)).normalized() if abs(face.z) < 0.9 else Vector((1, 0, 0))
    skin.ball(c, r, "bone", bone, squash=(1.0, 1.0, 0.92), rough=0.03, seed=seed)
    jaw = c + face * r * 0.55 + Vector((0, 0, -r * 0.55))
    skin.ball(jaw, r * 0.62, "bone", bone, squash=(1.0, 1.0, 0.75))
    for sx in (-1.0, 1.0):
        e = c + face * r * 0.72 + side * sx * r * 0.38 + Vector((0, 0, r * 0.05))
        skin.ball(e, r * 0.3, "socket", bone)
        skin.ball(e + face * r * 0.1, r * 0.22, "glow", bone)
    skin.ball(c + face * r * 0.95 + Vector((0, 0, -r * 0.28)), r * 0.1, "socket", bone, squash=(1.0, 1.0, 1.4))
    for k in range(4):
        p = jaw + face * r * 0.5 + side * (k - 1.5) * r * 0.17 + Vector((0, 0, -r * 0.05))
        skin.box(p, Vector((r * 0.12, r * 0.08, r * 0.2)), "tooth", bone)


def polyline(nodes, step):
    """Points every `step` along a smooth line through nodes [(bone, point)]; each point takes its nearest node's bone.
    Returns [(bone, point, tangent toward the end, share of the way 0..1)]."""
    pts = [p for _, p in nodes]
    dense = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(20):
            t = k / 20
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)
            dense.append((i + t, q))
    dense.append((len(pts) - 1, pts[-1]))
    length = [0.0]
    for (_, a), (_, b) in zip(dense, dense[1:]):
        length.append(length[-1] + (b - a).length)
    total = length[-1]
    out = []
    s = 0.0
    j = 0
    while s <= total:
        while length[j + 1] < s:
            j += 1
        f = (s - length[j]) / max(length[j + 1] - length[j], 1e-9)
        u, q = dense[j][0] + f * (dense[j + 1][0] - dense[j][0]), dense[j][1].lerp(dense[j + 1][1], f)
        tan = (dense[j + 1][1] - dense[j][1]).normalized()
        out.append((nodes[int(round(u))][0], q, tan, s / total))
        s += step(s / total) if callable(step) else step
        if j + 1 >= len(length) - 1:
            break
    return out


# ---------------------------------------------------------------- the hound and the ox (Quaternius animal rig)

def sleeve(skin, centre, axis, radius, length, bone, cloth=0.0):
    """A wide studded collar round the neck (a short dark sleeve with a rim at each end), a torn cloth under it."""
    axis = Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    skin.rod(centre - axis * length / 2, centre + axis * length / 2, radius, radius * 0.92, "band", bone, sides=14)
    for e in (-0.5, 0.5):
        ring = [centre + axis * length * e + (u * math.cos(a) + v * math.sin(a)) * radius * 1.04 for a in [2 * math.pi * i / 16 for i in range(17)]]
        skin.tube(ring, radius * 0.1, "band", bone, sides=6)
    for i in range(10):
        a = 2 * math.pi * (i + 0.5) / 10
        skin.ball(centre + (u * math.cos(a) + v * math.sin(a)) * radius * 1.02, radius * 0.16, "iron", bone, subdiv=1)
    if cloth > 0:
        down = -UP
        for i, (dx, drop) in enumerate(((-0.6, 1.0), (-0.2, 0.7), (0.2, 1.15), (0.6, 0.8))):
            top = centre + Vector((dx * radius, 0, 0)) + down * radius * 0.75
            skin.box(top + down * cloth * drop / 2, Vector((radius * 0.42, length * 0.6, cloth * drop)), "band", bone)


def chest_line(s, rig, k, vert, rib_thick):
    """One row of fat vertebrae from the head joint back to the hips, and rib hoops round the chest from the
    shoulders back, each piece on the bone nearest to it."""
    def top(b, d):
        lo, hi = rig.box(b)
        return Vector((0, (lo.y + hi.y) / 2, hi.z - d * k))
    nodes = [("Neck3", rig.head["Head"]), ("Neck3", rig.centre("Neck3") + UP * 0.05 * k), ("Neck2", rig.centre("Neck2") + UP * 0.1 * k),
             ("Neck1", top("Neck1", 0.2)), ("Torso3", top("Torso3", 0.2)), ("Torso2", top("Torso2", 0.18)), ("Torso", top("Torso", 0.18)),
             ("Back", top("Back", 0.22))]
    r = vert * k
    chain = polyline(nodes, r * 1.45)
    for i, (b, p, tan, t) in enumerate(chain):
        vertebra(s, p, r * (1.1 if t < 0.35 else 1.0), b, seed=60 + i, back=tan)
    lo3, hi3 = rig.box("Torso3")
    y0 = rig.box("FrontUpperLeg.L")[0].y + 0.15 * k
    y1 = rig.box("Torso")[1].y - 0.1 * k
    half = (hi3.x - lo3.x) / 2 * 1.12
    bottom = min(lo3.z, rig.box("Torso2")[0].z) + 0.05 * k
    owners = [b for b in ("Torso3", "Torso2", "Torso") if rig.has(b)]
    n = 4
    for i in range(n):
        y = y0 + (y1 - y0) * i / (n - 1)
        spine = min(chain, key=lambda e: abs(e[1].y - y))[1].z
        bone = min(owners, key=lambda b: abs(rig.centre(b).y - y))
        bulge = 1.0 - 0.18 * abs(i - (n - 1) * 0.4) / n
        hoop(s, y, half * bulge, spine, bottom + 0.06 * k * abs(i - 2), half * rib_thick, bone, gap=0.14)


def build_animal(file, length, bulk=1.0, spikes=True, ears=True, horns=False, ribs_on=(("Torso2", 3), ("Torso", 2)),
                 head_scale=1.35, vert=0.25, rib_thick=0.24, sleeve_size=(0.5, 0.42), bends=(), one_spine=False, horn=1.0):
    """A skeleton on Quaternius's animal rig (wolf, husky, bull, cow share its bone names). one_spine runs a single row
    of fat vertebrae from the skull through the neck and the chest to the hips, with the ribs wrapped round the chest
    between the shoulders (the ox)."""
    rig = Rig(os.path.join(VENDOR, file))
    for bone, angle in bends:
        rig.bend(bone, angle)
    rig.fit(length)
    s = Skin()
    k = length / 5.3 * bulk
    if one_spine:
        chest_line(s, rig, k, vert, rib_thick)
        ribs_on = ()
    for i, b in enumerate(("Back", "Torso", "Torso2", "Torso3") if not one_spine else ()):
        if rig.has(b):
            lo, hi = rig.box(b)
            sp = (0.62 * k if b != "Back" else 0.45 * k) if spikes else 0.0
            vertebra(s, Vector((0, (lo.y + hi.y) / 2, hi.z - 0.14 * k)), vert * k, b, spike_len=sp, seed=i)
    for b, n in ribs_on:
        if rig.has(b):
            ribs(s, rig, b, n, thick=rib_thick)
    lo, hi = rig.box("Back")
    s.ball(Vector((0, (lo.y + hi.y) / 2, hi.z - 0.28 * k)), min((hi.x - lo.x) * 0.5, 0.42 * k), "bone_dark", "Back", squash=(1.0, 1.1, 0.5), rough=0.05, seed=7)
    for side in (-1.0, 1.0):   # hip knobs
        s.ball(Vector((side * (hi.x - lo.x) * 0.38, (lo.y + hi.y) / 2, hi.z - 0.35 * k)), 0.2 * k, "bone", "Back")
    necks = [b for b in ("Neck1", "Neck2", "Neck3") if rig.has(b)]
    for i, b in enumerate(necks if not one_spine else ()):
        lo, hi = rig.box(b)
        vertebra(s, Vector((0, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 + 0.05 * k)), vert * 0.92 * k, b, spike_len=0.38 * k if spikes else 0.0, seed=10 + i)
    lo, hi = rig.box(necks[0])
    if sleeve_size:
        c = Vector((0, (lo.y + hi.y) / 2 + 0.05 * k, (lo.z + hi.z) / 2))
        sleeve(s, c, rig.head["Head"] - rig.head[necks[0]], sleeve_size[0] * k, sleeve_size[1] * k, necks[0], cloth=sleeve_size[0] * k)
    tails = [b for b in (f"Tail{i}" for i in range(1, 9)) if rig.has(b)]
    for i, b in enumerate(tails):
        r = max(0.07, 0.2 - i * 0.017) * k
        vertebra(s, rig.centre(b), r, b, spike_len=r * 2.0 if spikes and i < len(tails) - 1 else 0.0, seed=20 + i)
    tip = rig.centre(tails[-1])
    s.rod(tip, tip + Vector((0, 0.38 * k, 0.04 * k)), 0.1 * k, 0.0, "bone", tails[-1], sides=8)
    for side in ("L", "R"):
        if rig.has(f"FrontShoulder.{side}"):
            lo, hi = rig.box(f"FrontShoulder.{side}")
            c = rig.centre(f"FrontShoulder.{side}")
            s.ball(c, (hi.z - lo.z) * 0.36, "bone", f"FrontShoulder.{side}", squash=(0.45, 0.85, 1.0))
        x = f".{side}"
        leg_chain(s, rig, [("FrontUpperLeg" + x, "FrontUpperLeg" + x, "FrontLowerLeg" + x), ("FrontLowerLeg" + x, "FrontLowerLeg" + x, "IKFrontLeg" + x),
                           ("IKFrontLeg" + x, "IKFrontLeg" + x, "FF" + x)], 0.16 * k, band_at="FrontLowerLeg" + x, band_t=0.7, knob=1.3, end_knob=False)
        leg_chain(s, rig, [("BackLeg" + x, "BackLeg" + x, "BackUpperLeg" + x), ("BackUpperLeg" + x, "BackUpperLeg" + x, "BackLowerLeg" + x),
                           ("BackLowerLeg" + x, "BackLowerLeg" + x, "IKBackLeg" + x), ("IKBackLeg" + x, "IKBackLeg" + x, "FFB" + x)], 0.18 * k,
                  band_at="BackLowerLeg" + x, band_t=0.7, knob=1.3, end_knob=False)
        for b in ("FF", "FFB"):
            lo, hi = rig.box(f"{b}.{side}")
            paw(s, rig, f"{b}.{side}", claws=3 if not horns else 2, size=max((hi.x - lo.x) / 2, 0.16 * k))
    lo, hi = rig.box("Head")
    w = (hi.x - lo.x) / 2 * head_scale
    back, front = hi.y, lo.y - (hi.y - lo.y) * (head_scale - 1.0) * 0.5
    D = back - front
    cz = lo.z + (hi.z - lo.z) * 0.55
    if not horns:
        # A wolf's skull: round cranium, a long tapering snout, the jaw a little open on rows of teeth, big ears.
        C = Vector((0, back - D * 0.3, cz + 0.05 * k))
        s.ball(C, w * 0.8, "bone", "Head", squash=(1.0, 1.05, 0.88), rough=0.03, seed=3)
        hl = D * 0.36
        s.ball(Vector((0, back - D * 0.66, cz - 0.02 * k)), w * 0.5, "bone", "Head", squash=(1.0, hl / (w * 0.5), 0.78))
        s.ball(Vector((0, front + w * 0.22, cz - 0.03 * k)), w * 0.34, "bone", "Head", squash=(1.0, 0.9, 0.85))
        s.ball(Vector((0, front + w * 0.02, cz + w * 0.06)), w * 0.14, "socket", "Head", squash=(1.3, 0.6, 0.8))
        ja, jb = Vector((0, back - D * 0.35, cz - w * 0.5)), Vector((0, front + w * 0.25, cz - w * 0.72))
        s.ball(ja.lerp(jb, 0.5), w * 0.3, "bone_dark", "Head", squash=(0.9, ((jb - ja).length / 2) / (w * 0.3), 0.6),
               rot=(jb - ja).normalized().to_track_quat("Y", "Z").to_matrix())
        teeth(s, front + w * 0.3, back - D * 0.5, w * 0.36, cz - w * 0.32, w * 0.3, "Head", count=3)
        teeth(s, front + w * 0.4, back - D * 0.52, w * 0.27, cz - w * 0.62, w * 0.22, "Head", down=False, count=3)
        for side in (-1.0, 1.0):
            s.ball(C + Vector((side * w * 0.42, -w * 0.55, w * 0.32)), w * 0.24, "bone", "Head", squash=(1.2, 1.0, 0.7))   # brows
        eyes(s, C + Vector((0, -w * 0.62, w * 0.12)), w * 0.4, w * 0.2, "Head")
    else:
        # A bull's skull: broad brow, a long face down to a wide muzzle, eye sockets full of blue flame.
        C = Vector((0, back - D * 0.25, cz + 0.02 * k))
        s.ball(C, w * 0.85, "bone", "Head", squash=(1.2, 0.95, 0.9), rough=0.03, seed=3)
        tip = Vector((0, front + w * 0.35, cz - w * 0.35))
        s.ball(C.lerp(tip, 0.5), w * 0.55, "bone", "Head", squash=(1.0, ((tip - C).length / 2) / (w * 0.55), 0.8),
               rot=(tip - C).normalized().to_track_quat("Y", "Z").to_matrix())
        s.ball(tip, w * 0.5, "bone", "Head", squash=(1.15, 0.85, 0.8))
        for side in (-1.0, 1.0):
            s.ball(tip + Vector((side * w * 0.2, -w * 0.36, w * 0.05)), w * 0.12, "socket", "Head", squash=(1.0, 0.5, 1.3))
            e = C + Vector((side * w * 0.5, -w * 0.6, w * 0.15))
            s.ball(e, w * 0.32, "socket", "Head", squash=(1.0, 0.6, 1.0))
            s.ball(e + FWD * w * 0.08, w * 0.24, "glow", "Head", squash=(1.0, 0.7, 1.0))
            s.ball(e + Vector((0, -w * 0.05, w * 0.22)), w * 0.24, "glow", "Head", squash=(1.0, 0.6, 1.2))
            for dx, h in ((-0.1, 0.55), (0.12, 0.38)):
                fb = e + Vector((side * dx * w, -w * 0.08, w * 0.3))
                s.blade(fb, fb + Vector((side * w * 0.08, w * 0.12, w * h)), w * 0.22, w * 0.12, "glow", "Head")
        # Huge horns: out to each side, round and up, the tips turning in; an iron band near each root.
        o = Vector((0, back - D * 0.22, cz + w * 0.1))
        for side in (-1.0, 1.0):
            ctrl = [(0.6, 0.05, 0.15), (1.5, 0.1, 0.2), (2.3, 0.0, 0.55), (2.6, -0.12, 1.1), (2.35, -0.32, 1.75), (1.9, -0.55, 2.1)]
            hw = w * horn
            nodes = [("Head", o + Vector((side * (0.6 * w + (cx - 0.6) * hw), cy * hw, cz_ * hw))) for cx, cy, cz_ in ctrl]
            pts = [e[1] for e in polyline(nodes, w * 0.2)]
            n = len(pts)
            s.tube(pts, 0, "bone", "Head", sides=10, taper=[hw * 0.42 * (1.0 - i / (n - 1)) ** 0.8 + 0.015 * k for i in range(n)])
            j = max(1, n // 5)
            d = (pts[j + 1] - pts[j - 1]).normalized()
            s.rod(pts[j] - d * hw * 0.16, pts[j] + d * hw * 0.16, hw * 0.38, hw * 0.37, "band", "Head", sides=12)
            uu = d.orthogonal().normalized()
            vv = d.cross(uu)
            for q in range(6):
                a = 2 * math.pi * q / 6
                s.ball(pts[j] + (uu * math.cos(a) + vv * math.sin(a)) * hw * 0.38, hw * 0.07, "iron", "Head", subdiv=1)
    if ears:
        for side in (-1.0, 1.0):
            base = Vector((side * w * 0.5, back - D * 0.22, cz + w * 0.5))
            tip = base + Vector((side * w * 0.35, w * 0.2, w * 0.95))
            across = Vector((1, 0, 0))
            s.blade(base, tip, w * 0.6, w * 0.2, "bone", "Head", side=across)
            s.blade(base + FWD * w * 0.1 + UP * w * 0.05, tip + FWD * w * 0.1 + Vector((0, 0, -w * 0.35)), w * 0.3, w * 0.08, "bone_dark", "Head", side=across)
    return rig, s


def build_hound(length):
    return build_animal("Wolf_P1gU3Qkr9r.glb", length, head_scale=1.4)


def build_ox(length):
    return build_animal("Bull_a8PIIYwF7r.glb", length, bulk=1.35, spikes=False, ears=False, horns=True,
                        head_scale=0.82, vert=0.2, rib_thick=0.1, sleeve_size=(0.3, 0.28), one_spine=True,
                        bends=(("Neck1", 42), ("Head", -14)), horn=1.6)


# ---------------------------------------------------------------- the dragon (Quaternius Apatosaurus rig)

def build_dragon(length):
    rig = Rig(os.path.join(VENDOR, "Apatosaurus_fvo0x8Zk3z.glb"))
    # The sheet's dragon holds its neck high and curls its tail up; the Apatosaurus rests with both low.
    for bone, angle in (("Shoulders", -30), ("Neck", -14), ("Head", 40), ("Tail1", 40), ("Tail2", 38), ("Tail3", 50)):
        rig.bend(bone, angle)
    rig.shift("Neck", (rig.head["Shoulders"] - rig.head["Neck"]) * 0.4)    # a shorter neck, as on the sheet
    rig.shift("Head", (rig.head["Neck"] - rig.head["Head"]) * 0.25)
    rig.fit(length, skip=("Tail4", "Tail5"))
    s = Skin()
    H = rig.head
    lo, hi = rig.box("Torso")
    u = (hi.x - lo.x) / 2          # half the chest's width: every size below is a share of it

    def top(b, d=0.5):
        l, h = rig.box(b)
        c = rig.centre(b)
        return Vector((0, c.y, h.z - u * d))

    def mid(b, dz=0.0):
        c = rig.centre(b)
        return Vector((0, c.y, c.z + dz))

    nodes = [("Neck", H["Head"]), ("Neck", mid("Neck", u * 0.2)), ("Shoulders", mid("Shoulders", u * 0.6)),
             ("Torso", Vector((0, rig.box("Torso")[0].y, top("Torso").z - u * 0.15))), ("Torso", top("Torso")), ("Hips", top("Hips")),
             ("Back", top("Back", 0.7)), ("Tail1", mid("Tail1", u * 0.9)), ("Tail2", mid("Tail2", u * 0.3)), ("Tail3", mid("Tail3")),
             ("Tail3", Vector((0, rig.box("Tail3")[1].y, rig.centre("Tail3").z)))]
    neck_end = nodes[3][1]
    neck_share = None

    def radius(t):
        if t < neck_share:                       # neck: fat at the shoulders, a bit thinner at the head
            return u * (0.62 + 0.36 * (t / neck_share) ** 1.5)
        if t < 0.5:
            return u * 0.68
        return u * max(0.3, 0.68 - (t - 0.5) * 0.9)

    # Share of the line taken by the neck, from a first pass.
    first = polyline(nodes, u * 0.2)
    neck_share = min(first, key=lambda e: (e[1] - neck_end).length)[3]
    chain = polyline(nodes, lambda t: radius(t) * (1.3 if t < neck_share else 1.5))
    for i, (b, p, tan, t) in enumerate(chain):
        r = radius(t)
        back = tan if tan.length > 0 else Vector((0, 1, 0))
        if t < neck_share:
            sp = r * (0.7 if i % 2 else 1.0)
        elif t < 0.97:
            sp = r * (1.9 if i % 2 == 0 else 1.2) * (1.0 if t < 0.6 else 0.85)
        else:
            sp = 0.0
        vertebra(s, p, r, b, spike_len=sp, seed=40 + i, back=back)
    end = chain[-1][1]
    s.rod(end, end + chain[-1][2] * u * 1.4, u * 0.3, 0.0, "bone", chain[-1][0], sides=8)

    # Ribcage: wide fat hoops from the shoulders to the hips round a glowing core.
    y0, y1 = rig.box("Torso")[0].y + u * 0.3, H["Hips"].y - u * 0.2
    bottom = rig.box("Torso")[0].z - u * 0.3
    for i in range(5):
        y = y0 + (y1 - y0) * i / 4
        spine = min(chain, key=lambda e: abs(e[1].y - y))[1].z
        bone = "Torso" if y < H["Torso"].y else "Hips"
        hoop(s, y, u * 1.5 * (1.0 - 0.07 * abs(i - 1.5)), spine, bottom + u * 0.15 * abs(i - 1.5), u * 0.27, bone, gap=0.1)
    core = Vector((0, (y0 + y1) / 2 - u * 0.2, (bottom + top("Torso").z) / 2))
    s.ball(core, u * 0.75, "glow", "Torso", squash=(0.85, 1.25, 1.0))
    s.ball(Vector((0, H["Hips"].y + u * 0.3, top("Hips").z - u * 0.45)), u * 0.95, "bone_dark", "Hips", squash=(1.25, 1.0, 0.55), rough=0.05, seed=5)

    for side in ("L", "R"):
        x = "." + side
        sx = 1.0 if side == "L" else -1.0
        # Shoulder blade and hip wing: flat bones on each side, joined to the leg's top joint.
        sh = H["FrontUpLeg" + x]
        s.ball(Vector((sx * u * 1.2, sh.y + u * 0.3, sh.z + u * 1.0)), u * 0.5, "bone", "FrontLeg" + x, squash=(0.35, 1.0, 1.3))
        s.rod(Vector((sx * u * 0.9, sh.y, sh.z + u * 0.5)), sh, u * 0.4, u * 0.4, "bone", "FrontLeg" + x, sides=10)
        hp = H["BackUpLeg" + x]
        s.ball(Vector((sx * u * 1.15, hp.y, hp.z + u * 0.55)), u * 0.6, "bone_dark", "BackLeg" + x, squash=(0.45, 1.2, 0.9))
        s.rod(Vector((sx * u * 1.0, hp.y, hp.z + u * 0.2)), hp, u * 0.45, u * 0.45, "bone", "BackLeg" + x, sides=10)
        leg_chain(s, rig, [("FrontUpLeg" + x, "FrontUpLeg" + x, "FrontLowLeg" + x), ("FrontLowLeg" + x, "FrontLowLeg" + x, "FrontFoot" + x)], u * 0.46,
                  band_at="FrontLowLeg" + x, band_t=0.72, knob=1.35, end_knob=False)
        leg_chain(s, rig, [("BackUpLeg" + x, "BackUpLeg" + x, "BackLowLeg" + x), ("BackLowLeg" + x, "BackLowLeg" + x, "BackFoot" + x)], u * 0.52,
                  band_at="BackLowLeg" + x, band_t=0.72, knob=1.35, end_knob=False)
        for b in ("FrontFoot", "BackFoot"):
            paw(s, rig, b + x, claws=3, size=u * 0.62)

    # The skull, like the sheet's: a blocky head, a wide square upper jaw with big teeth, the lower jaw dropped open on a
    # blue glow, heavy brows, big glowing eyes, horns swept back from the brow.
    J = H["Head"]
    L = u * 4.0
    C = J + FWD * L * 0.22 + UP * L * 0.14
    s.box(C, Vector((L * 0.64, L * 0.56, L * 0.52)), "bone", "Head", bevel=0.18)
    snout = C + FWD * L * 0.58 + UP * (-L * 0.04)
    s.box(snout, Vector((L * 0.54, L * 0.62, L * 0.28)), "bone", "Head", bevel=0.16)
    s.box(snout + FWD * L * 0.3 + UP * L * 0.01, Vector((L * 0.44, L * 0.2, L * 0.26)), "bone", "Head", bevel=0.2)
    for sx in (-1.0, 1.0):
        s.ball(snout + Vector((sx * L * 0.1, -L * 0.38, L * 0.1)), L * 0.05, "socket", "Head")
    under = snout.z - L * 0.14
    for i in range(4):                                     # big upper teeth down each side, the front pair longest
        y = snout.y - L * 0.36 + L * 0.2 * i
        for sx in (-1.0, 1.0):
            p = Vector((sx * L * (0.2 - 0.02 * i), y, under + L * 0.02))
            s.rod(p, p + Vector((0, 0, -L * (0.26 if i == 0 else 0.19))), L * 0.075, 0.0, "tooth", "Head", sides=5)
    hinge = C + FWD * L * 0.12 + UP * (-L * 0.24)
    d = (FWD * math.cos(math.radians(38)) - UP * math.sin(math.radians(38)))
    jaw = hinge + d * L * 0.42
    s.box(jaw, Vector((L * 0.48, L * 0.84, L * 0.16)), "bone", "Head", rot=Matrix.Rotation(math.radians(38), 3, "X"), bevel=0.18)
    for i in range(3):                                     # lower teeth pointing up out of the jaw
        p0 = hinge + d * L * (0.3 + 0.18 * i)
        for sx in (-1.0, 1.0):
            p = Vector((sx * L * 0.16, p0.y, p0.z + L * 0.08))
            s.rod(p, p + UP * L * 0.18, L * 0.065, 0.0, "tooth", "Head", sides=5)
    s.ball(C + FWD * L * 0.38 + UP * (-L * 0.28), L * 0.17, "glow", "Head", squash=(1.0, 1.5, 0.9))
    eyes(s, C + FWD * L * 0.26 + UP * L * 0.08, L * 0.19, L * 0.13, "Head")
    for sx in (-1.0, 1.0):
        s.box(C + Vector((sx * L * 0.2, -L * 0.24, L * 0.24)), Vector((L * 0.26, L * 0.16, L * 0.1)), "bone", "Head",
              rot=Matrix.Rotation(math.radians(-sx * 15), 3, "Y"), bevel=0.2)   # brows
        pts = [C + Vector((sx * L * (0.24 + 0.14 * t), L * (-0.12 + 1.0 * t), L * (0.27 + 0.2 * t + 0.32 * t ** 3))) for t in [i / 8 for i in range(9)]]
        s.tube(pts, 0, "bone", "Head", sides=8, taper=[L * 0.16 * (1 - i / 8) + 0.004 for i in range(9)])
        pts = [C + Vector((sx * L * (0.32 + 0.08 * t), L * (0.0 + 0.55 * t), L * (0.02 + 0.12 * t * t))) for t in [i / 6 for i in range(7)]]
        s.tube(pts, 0, "bone", "Head", sides=8, taper=[L * 0.1 * (1 - i / 6) + 0.003 for i in range(7)])
    return rig, s


# ---------------------------------------------------------------- the colossus and the cart (no rig)

# 8 Nov, bosses break bases: the colossus is size 6 in content, so the model built 4.56 wide grows to 6 wide (about 7 high).
COLOSSUS_SCALE = 6.0 / 4.56


def build_colossus(name):
    """Two tiles a side, about 4.8 high. Blender axes here: z up, the front is -y (+z after import)."""
    parts = []
    body = Skin()
    hip_z, top = 2.0, 3.45
    body.ball(Vector((0, 0, hip_z)), 1.0, "bone_dark", "x", squash=(1.0, 1.0, 0.38), rough=0.04, seed=1)
    body.rod(Vector((0, 0.95, hip_z)), Vector((0, 0.95, top)), 0.2, 0.2, "bone", "x", sides=10)   # the spine at the back
    for i in range(4):
        z = hip_z + 0.35 + (top - hip_z - 0.55) * i / 3
        rr = 1.05 + 0.25 * math.sin(math.pi * (i + 0.5) / 4)
        for side in (-1.0, 1.0):     # each rib from the spine round one side, ending short of the front
            pts = []
            for k in range(10):
                a = math.pi / 2 + side * math.pi * (0.05 + 0.78 * k / 9)
                pts.append((math.cos(a) * rr, math.sin(a) * rr, z - 0.08 * k / 9))
            body.tube(pts, 0, "bone", "x", sides=8, taper=[0.19 * (1.0 - 0.3 * k / 9) for k in range(10)])
    ring = [(math.cos(a) * 1.15, math.sin(a) * 1.15, top) for a in [2 * math.pi * i / 20 for i in range(21)]]
    body.tube(ring, 0.22, "wood_dark", "x", sides=8)
    for i in range(12):
        a = 2 * math.pi * i / 12
        body.ball(Vector((math.cos(a) * 1.36, math.sin(a) * 1.36, top)), 0.1, "iron", "x", subdiv=1)
    skulls = [(Vector((0, -0.1, top + 1.15)), 0.78)]
    skulls += [(Vector((math.cos(a) * 1.08, math.sin(a) * 1.08, top + 0.4 + 0.16 * (i % 2))), 0.48) for i, a in enumerate([2 * math.pi * j / 8 - math.pi / 2 for j in range(8)])]
    skulls += [(Vector((math.cos(a) * 0.5, math.sin(a) * 0.5, top + 0.9)), 0.4) for a in [2 * math.pi * j / 4 + 0.6 for j in range(4)]]
    skulls += [(Vector((math.cos(a) * 0.72, math.sin(a) * 0.72, top + 0.95)), 0.33) for a in [2 * math.pi * j / 5 + 1.1 for j in range(5)]]
    for i, (c, r) in enumerate(skulls):
        face = Vector((c.x, c.y, 0)).normalized() if i else FWD
        face = (face + FWD * 0.6).normalized()
        skull(body, c, r, face, "x", seed=30 + i)
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            body.ball(Vector((sx * 0.62, sy * 0.62, hip_z)), 0.38, "bone", "x", squash=(1.0, 1.0, 0.9))
    parts.append((name, body, None))

    gem = Skin()                   # the blue crystal in the cage: spin it about local z (y after import)
    gem.rod(Vector((0, 0, -0.68)), Vector((0, 0, 0.0)), 0.0005, 0.48, "glow", "x", sides=6)
    gem.rod(Vector((0, 0, 0.0)), Vector((0, 0, 0.68)), 0.48, 0.0005, "glow", "x", sides=6)
    parts.append((name + "_crystal", gem, Vector((0, 0, 2.7))))

    for label, sx, sy in (("fr", -1.0, -1.0), ("fl", 1.0, -1.0), ("br", -1.0, 1.0), ("bl", 1.0, 1.0)):   # facing -y, the right side is -x
        leg = Skin()               # hinged at the hip: swing it about local x to step
        out = Vector((sx, sy, 0)).normalized()
        knee = out * 1.3 + Vector((0, 0, 0.75))
        foot = out * 1.6 + Vector((0, 0, -hip_z + 0.2))
        leg.rod(Vector((0, 0, 0)), knee, 0.3, 0.27, "bone", "x", sides=10)
        leg.ball(Vector((0, 0, 0)), 0.38, "bone", "x")
        leg.ball(knee, 0.44, "bone", "x", squash=(1.0, 1.0, 0.9))
        leg.rod(knee, foot, 0.28, 0.24, "bone", "x", sides=10)
        leg.ball(knee.lerp(foot, 0.88), 0.34, "bone", "x", squash=(1.0, 1.0, 0.8))
        m = knee.lerp(foot, 0.22)
        d = (foot - knee).normalized()
        leg.rod(m - d * 0.2, m + d * 0.2, 0.36, 0.36, "band", "x", sides=10)
        m = knee.lerp(foot, 0.7)
        leg.rod(m - d * 0.14, m + d * 0.14, 0.32, 0.32, "band", "x", sides=10)
        leg.ball(foot, 0.4, "claw", "x", squash=(1.15, 1.15, 0.5))
        for kk in range(3):
            a = math.atan2(out.y, out.x) + (kk - 1) * 0.6
            base = foot + Vector((math.cos(a), math.sin(a), 0)) * 0.3 + Vector((0, 0, -0.08))
            leg.rod(base, base + Vector((math.cos(a), math.sin(a), 0)) * 0.24 + Vector((0, 0, -0.08)), 0.14, 0.0, "claw", "x", sides=6)
        parts.append((f"{name}_leg_{label}", leg, Vector((sx * 0.62, sy * 0.62, hip_z))))
    return parts


def build_cart(name):
    """The rift ox's cart of skulls: no rig, two wheels as their own objects so world can spin them. Long along y,
    its shafts pointing forward (-y) to where the ox walks; origin on the ground under the axle."""
    parts = []
    bed = Skin()
    bed.box(Vector((0, 0.1, 0.55)), Vector((1.3, 1.5, 0.12)), "wood", "x", bevel=0.02)
    for sx in (-1.0, 1.0):
        bed.box(Vector((sx * 0.62, 0.1, 0.78)), Vector((0.08, 1.5, 0.38)), "wood", "x", bevel=0.015)
        bed.rod(Vector((sx * 0.45, -0.6, 0.5)), Vector((sx * 0.3, -1.5, 0.62)), 0.05, 0.04, "wood_dark", "x", sides=6)
        for y in (-0.62, 0.82):
            bed.rod(Vector((sx * 0.62, y, 0.5)), Vector((sx * 0.62, y, 1.05)), 0.05, 0.05, "wood_dark", "x", sides=6)
            bed.rod(Vector((sx * 0.62, y, 1.05)), Vector((sx * 0.62, y, 1.15)), 0.05, 0.0, "iron", "x", sides=4)
    for y in (-0.66, 0.86):
        bed.box(Vector((0, y, 0.78)), Vector((1.3, 0.08, 0.38)), "wood", "x", bevel=0.015)
    bed.rod(Vector((-0.5, 0.0, 0.42)), Vector((0.5, 0.0, 0.42)), 0.05, 0.05, "iron", "x", sides=6)
    rng = random.Random(4)
    for i in range(14):
        layer = 0 if i < 8 else (1 if i < 12 else 2)
        spread = (0.42, 0.3, 0.15)[layer]
        p = Vector((rng.uniform(-spread, spread), rng.uniform(-0.4, 0.6) * (1.0 - 0.3 * layer), 0.72 + layer * 0.2))
        bed.ball(p, 0.17, "bone", "x", squash=(0.9, 1.0, 0.85), rough=0.04, seed=i, subdiv=1)
        for sx in (-1.0, 1.0):
            bed.ball(p + Vector((sx * 0.06, -0.14, 0.02)), 0.045, "socket", "x", subdiv=1)
    bed.rod(Vector((-0.55, 0.75, 0.6)), Vector((-0.55, 0.75, 1.9)), 0.04, 0.035, "wood_dark", "x", sides=6)
    bed.rod(Vector((-0.55, 0.75, 1.85)), Vector((-0.1, 0.55, 1.85)), 0.03, 0.03, "wood_dark", "x", sides=6)
    bed.rod(Vector((-0.1, 0.55, 1.83)), Vector((-0.1, 0.55, 1.62)), 0.012, 0.012, "iron", "x", sides=4)
    lamp = Vector((-0.1, 0.55, 1.5))
    for dx, dy in ((-0.08, -0.08), (0.08, -0.08), (0.08, 0.08), (-0.08, 0.08)):
        bed.rod(lamp + Vector((dx, dy, -0.12)), lamp + Vector((dx, dy, 0.12)), 0.012, 0.012, "iron", "x", sides=4)
    bed.rod(lamp + Vector((0, 0, 0.12)), lamp + Vector((0, 0, 0.22)), 0.12, 0.0, "iron", "x", sides=4)
    bed.box(lamp + Vector((0, 0, -0.13)), Vector((0.2, 0.2, 0.03)), "iron", "x")
    bed.ball(lamp, 0.09, "glow", "x", squash=(1.0, 1.0, 1.4), subdiv=1)
    parts.append((name, bed, None))
    for side, sx in (("l", 1.0), ("r", -1.0)):
        wheel = Skin()
        wheel.rod(Vector((-0.06, 0, 0)), Vector((0.06, 0, 0)), 0.42, 0.42, "wood_dark", "x", sides=12)
        wheel.rod(Vector((-0.08, 0, 0)), Vector((0.08, 0, 0)), 0.1, 0.1, "iron", "x", sides=8)
        for a in range(6):
            ang = math.pi * a / 3
            wheel.rod(Vector((0.07, 0, 0)), Vector((0.07, math.cos(ang) * 0.4, math.sin(ang) * 0.4)), 0.03, 0.03, "wood", "x", sides=4)
        parts.append((f"{name}_wheel_{side}", wheel, Vector((sx * 0.74, 0.0, 0.42))))
    return parts


BOSSES = {
    "bone_hound": (build_hound, 2.4),
    "rift_ox": (build_ox, 3.6),
    "bone_dragon": (build_dragon, 4.0),
}
# (label, action, share of the way through it, camera turn, camera height). "compare" also goes beside the sheet's panel.
POSES = {
    "bone_hound": [("rest", None, 0), ("run", "Gallop", 0.3), ("leap", "Gallop_Jump", 0.45), ("compare", None, 0, -72, 0.32)],
    "rift_ox": [("rest", None, 0), ("walk", "Walk", 0.3), ("headbutt", "Attack_Headbutt", 0.5), ("compare", None, 0, -68, 0.3)],
    "bone_dragon": [("rest", None, 0), ("walk", "Walk", 0.3), ("attack", "Attack", 0.5), ("compare", None, 0, -72, 0.3)],
}
PANEL = {"bone_dragon": (20, 0), "bone_hound": (640, 0), "skull_colossus": (0, 500), "rift_ox": (620, 520)}   # top left corner of a square on the sheet
SHOT = 600


# ---------------------------------------------------------------- export and pictures

def bone_paths(action):
    """Every animated path in an action, for Blender's layered actions and the older flat ones."""
    paths = []
    for layer in getattr(action, "layers", []):
        for strip in layer.strips:
            for bag in getattr(strip, "channelbags", []):
                paths += [fc.data_path for fc in bag.fcurves]
    if not paths and hasattr(action, "fcurves"):
        paths = [fc.data_path for fc in action.fcurves]
    return paths


def drop_body_actions():
    """The import makes a second copy of every animation for the body mesh we removed; only the rig's own stay."""
    names = {a.name for a in bpy.data.actions}
    print("actions before:", sorted(names))
    for act in list(bpy.data.actions):
        twin = any(n.endswith("|" + act.name) for n in names)
        if twin or not any(p.startswith("pose.bones") for p in bone_paths(act)):
            bpy.data.actions.remove(act)


def export(name, rig, skin, bone_mat, glow_mat):
    """Two skinned meshes on the one rig, one material each: name (the bones) and name_glow (eyes, flames, cores).
    glTFast 6.14 fails to import a skinned mesh with two primitives (its bone weight sort job runs over the whole
    vertex buffer once per primitive and the two collide), so each mesh keeps a single primitive."""
    drop_body_actions()
    ob = skin.part(lambda c: c != "glow").to_object(name, rig.arm, bone_mat, glow_mat)
    glow = skin.part(lambda c: c == "glow").to_object(name + "_glow", rig.arm, bone_mat, glow_mat)
    rig.arm.name = name + "_rig"
    bpy.ops.object.select_all(action="DESELECT")
    rig.arm.select_set(True)
    ob.select_set(True)
    glow.select_set(True)
    path = os.path.join(OUT, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_animations=True,
                              export_animation_mode="ACTIONS", export_cameras=False, export_lights=False)
    return ob


def export_static(name, parts, span=3.2, compare=None, scale=1.0):
    """A model with no rig: one object per part, a moving part placed at its pivot. scale grows the whole model, pivots too."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bone_mat, glow_mat = palette_material(), glow_material()
    objs = []
    for pname, skin, at in parts:
        me = bpy.data.meshes.new(pname)
        me.from_pydata([tuple(c * scale for c in v) for v in skin.v], [], skin.f)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        me.materials.append(bone_mat)
        me.materials.append(glow_mat)
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            c = skin.colour[poly.index]
            poly.material_index = 1 if c == "glow" else 0
            poly.use_smooth = skin.smooth[poly.index]
            for li in poly.loop_indices:
                uv.uv[li].vector = cell_uv("bone" if c == "glow" else c)
        ob = bpy.data.objects.new(pname, me)
        if at is not None:
            ob.location = Vector(at) * scale
        bpy.context.scene.collection.objects.link(ob)
        objs.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB", use_selection=True, export_yup=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    print(f"{name}: {sum(len(sk.f) for _, sk, _ in parts)} faces, {len(parts)} objects")
    frames = [("rest", None, 0), ("side", None, 0, 90)] + ([compare] if compare else [])
    render(name, None, frames, span=span)


ZOOM = {"bone_dragon": 0.85}
COMPARE = {"bone_dragon": 1.85, "rift_ox": 1.8}
SHIFT = {"bone_dragon": 0.14}   # moves that picture's centre toward the head   # how far back the camera stands for the picture beside the sheet


def side_by_side(name, shot):
    """The sheet's panel for this boss on the left, our render on the right, one picture."""
    sheet = bpy.data.images.load(SHEET)
    w, h = sheet.size
    px = np.array(sheet.pixels[:], dtype=np.float32).reshape(h, w, 4)
    x0, y0 = PANEL[name]
    half = SHOT
    panel = px[h - y0 - half:h - y0, x0:x0 + half]          # pixel rows run bottom to top
    ours = bpy.data.images.load(shot)
    ow, oh = ours.size
    mine = np.array(ours.pixels[:], dtype=np.float32).reshape(oh, ow, 4)
    if (ow, oh) != (half, half):
        print("compare size", ow, oh, "panel", half)
        return
    both = np.concatenate([panel, mine], axis=1)
    img = bpy.data.images.new(name + "_vs_sheet", half * 2, half, alpha=False)
    img.pixels = both.ravel()
    img.filepath_raw = os.path.join(RENDERS, f"{name}_vs_sheet.png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(sheet)
    bpy.data.images.remove(ours)


def posed_centre(ob):
    """The middle of the model as posed in the current frame."""
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    pts = np.array([tuple(ob.matrix_world @ Vector(c)) for c in ev.bound_box])
    return (pts.min(axis=0) + pts.max(axis=0)) / 2


def render(name, rig, frames, span=None, ob=None):
    """A picture of the boss at rest and in a few poses, from the game camera's angle, plus one beside the sheet."""
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.035, 0.05, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    scene.world = world
    ground = bpy.data.meshes.new("g")
    ground.from_pydata([(-50, -50, 0), (50, -50, 0), (50, 50, 0), (-50, 50, 0)], [], [(0, 1, 2, 3)])
    gm = bpy.data.materials.new("g")
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.08, 0.16, 0.1, 1.0)
    ground.materials.append(gm)
    scene.collection.objects.link(bpy.data.objects.new("g", ground))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.5
    sun.rotation_euler = (math.radians(50), math.radians(20), math.radians(-35))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.engine = "BLENDER_EEVEE"
    scene.view_settings.view_transform = "Standard"
    full = span is None
    if full:
        span = float(max(np.ptp(rig.points(), axis=0)))
    for entry in frames:
        label, action, frame = entry[:3]
        turn = entry[3] if len(entry) > 3 else 35
        elev = entry[4] if len(entry) > 4 else 0.65
        if label == "compare":
            scene.render.resolution_x = scene.render.resolution_y = SHOT
        else:
            scene.render.resolution_x, scene.render.resolution_y = 900, 700
        if rig is None:
            pass
        elif action:
            act = next((a for a in bpy.data.actions if a.name.split("|")[-1].endswith(action)), None)
            if act is None:
                print("no action", action)
                continue
            rig.arm.animation_data_create()
            rig.arm.animation_data.action = act
            scene.frame_set(int(act.frame_range[0] + (act.frame_range[1] - act.frame_range[0]) * frame))
        else:
            if rig.arm.animation_data:
                rig.arm.animation_data.action = None
            for pb in rig.arm.pose.bones:
                pb.matrix_basis = Matrix.Identity(4)
        mid = rig.points().mean(axis=0) if rig is not None else (0, 0, 0)
        target = Vector((0, float(mid[1]), span * 0.25))
        if label == "compare":
            target.y -= span * SHIFT.get(name, 0.0)
        if ob is not None and action:
            c = posed_centre(ob)
            target = Vector((float(c[0]), float(c[1]), max(float(c[2]), span * 0.2)))
        zoom = ZOOM.get(name, 1.0) if full and label != "compare" else 1.0
        d = Vector((math.sin(math.radians(turn)), -math.cos(math.radians(turn)), elev)).normalized() * span * zoom * (1.9 if label != "compare" else COMPARE.get(name, 1.6))
        cam.location = target + d
        cam.rotation_mode = "QUATERNION"
        cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
        path = os.path.join(RENDERS, f"{name}_{label}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        if label == "compare":
            side_by_side(name, path)


def main():
    for name, (build, length) in BOSSES.items():
        if ONLY and name not in ONLY:
            continue
        rig, skin = build(length)
        bone_mat, glow_mat = palette_material(), glow_material()
        ob = export(name, rig, skin, bone_mat, glow_mat)
        print(f"{name}: {len(skin.f)} faces, {len(rig.arm.data.bones)} bones, {len(bpy.data.actions)} actions {sorted(a.name for a in bpy.data.actions)}")
        render(name, rig, POSES[name], ob=ob)
    if not ONLY or "rift_ox_cart" in ONLY:
        export_static("rift_ox_cart", build_cart("rift_ox_cart"))
    if not ONLY or "skull_colossus" in ONLY:
        export_static("skull_colossus", build_colossus("skull_colossus"), span=7.5 * COLOSSUS_SCALE, scale=COLOSSUS_SCALE, compare=("compare", None, 0, -12, 0.3))


main()
