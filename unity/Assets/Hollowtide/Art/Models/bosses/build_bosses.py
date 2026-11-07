"""Undead bosses on Quaternius animal rigs: the body mesh is dropped, bone pieces of our own are skinned rigidly to the
rig's bones, so every animation in the pack still plays. Bone white in the KayKit palette, glowing blue eyes.

Run: /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P build_bosses.py -- <vendor folder> <out folder> <renders folder> [boss ...]

Each bone's piece is placed from the vertices that bone moved most in the original body (its "cluster"), so the
skeleton follows the animal's real shape: legs become long bones, the chest becomes ribs, the tail vertebrae, the
head a skull.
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

    def ball(self, centre, radius, colour, bone, squash=(1.0, 1.0, 1.0), rough=0.0, seed=0):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
        rng = random.Random(seed)
        for p in bm.verts:
            p.co *= 1.0 + rng.uniform(-rough, rough)
        m = Matrix.Translation(centre) @ Matrix.Diagonal((radius * squash[0], radius * squash[1], radius * squash[2], 1.0))
        self.add_bm(bm, m, colour, bone, smooth=rough == 0.0)

    def rod(self, a, b, r0, r1, colour, bone, sides=8, knobs=0.0):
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
                self.ball(p, max(r, 0.001) * knobs, colour, bone, squash=(1.0, 1.0, 0.8))

    def tube(self, points, r, colour, bone, sides=6):
        """A round tube through a list of points, ends closed."""
        pts = [Vector(p) for p in points]
        rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            u = t.orthogonal().normalized()
            w = t.cross(u)
            rings.append([p + (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)) * r for k in range(sides)])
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

    def to_object(self, name, arm, bone_mat, glow_mat):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        me.materials.append(bone_mat)
        me.materials.append(glow_mat)
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            c = self.colour[poly.index]
            poly.material_index = 1 if c == "glow" else 0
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

    def fit(self, length):
        """Scales the whole rig so it measures this long from nose to tail, standing on the ground, centred."""
        allp = np.concatenate(list(self.cluster.values()))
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
        return k


# ---------------------------------------------------------------- bone pieces shared by every boss

def vertebra(skin, at, r, bone, spike=0.0, seed=0):
    skin.ball(at, r, "bone", bone, squash=(1.0, 0.8, 0.9), rough=0.06, seed=seed)
    if spike > 0:
        skin.rod(at + Vector((0, 0, r * 0.6)), at + Vector((0, r * 0.5, r * 0.6 + spike)), r * 0.45, 0.0, "bone", bone, sides=5)


def ribs(skin, rig, bone, count, spine_z=None, gap=0.25):
    """Rib hoops round a chest cluster: from the spine down each side, open at the belly."""
    lo, hi = rig.box(bone)
    w = (hi.x - lo.x) / 2 * 0.95
    top = spine_z if spine_z is not None else hi.z - (hi.z - lo.z) * 0.12
    bottom = lo.z + (hi.z - lo.z) * 0.12
    r = max(0.02, w * 0.11)
    for i in range(count):
        y = lo.y + (hi.y - lo.y) * (i + 0.5) / count
        for side in (-1.0, 1.0):
            pts = []
            for k in range(9):
                a = math.pi * (0.04 + (1.0 - gap) * k / 8)   # from the top round to near the belly
                pts.append((side * w * math.sin(a), y, bottom + (top - bottom) * (0.5 + 0.5 * math.cos(a))))
            skin.tube(pts, r, "bone", bone)


def long_bone(skin, rig, bone, scale=0.32, band=False):
    a, b, across = rig.axis(bone)
    r = max(0.02, across * scale)
    skin.rod(a, b, r, r * 0.85, "bone", bone, sides=8, knobs=1.45)
    if band:
        m = a.lerp(b, 0.55)
        d = (b - a).normalized()
        skin.rod(m - d * r * 0.6, m + d * r * 0.6, r * 1.45, r * 1.45, "band", bone, sides=8)


def leg_chain(skin, rig, chain, r, band_at=None):
    """A leg along the rig's joints: chain is [(bone, joint it starts at, joint it ends at)]. Every joint gets a knob."""
    for i, (bone, a, b) in enumerate(chain):
        pa, pb = rig.head[a], rig.head[b]
        rr = r * (1.0 - 0.12 * i)
        skin.rod(pa, pb, rr, rr * 0.85, "bone", bone, sides=8)
        skin.ball(pa, rr * 1.35, "bone", bone, squash=(1.0, 1.0, 0.9))
        if band_at == bone:
            m = pa.lerp(pb, 0.5)
            d = (pb - pa).normalized()
            skin.rod(m - d * rr * 0.7, m + d * rr * 0.7, rr * 1.5, rr * 1.5, "band", bone, sides=8)


def paw(skin, rig, bone, forward=Vector((0, -1, 0)), claws=3):
    lo, hi = rig.box(bone)
    c = rig.centre(bone)
    w = (hi.x - lo.x) / 2
    pad = Vector((c.x, c.y, lo.z + w * 0.35))
    skin.ball(pad, w * 0.9, "bone", bone, squash=(1.0, 1.1, 0.45))
    for k in range(claws):
        x = c.x + (k - (claws - 1) / 2) * w * 0.55
        base = Vector((x, pad.y, lo.z + w * 0.25)) + forward * w * 0.55
        skin.rod(base, base + forward * w * 0.7 + Vector((0, 0, -w * 0.2)), w * 0.2, 0.0, "claw", bone, sides=5)


def eyes(skin, centre, half_gap, r, bone, forward=Vector((0, -1, 0))):
    for side in (-1.0, 1.0):
        p = centre + Vector((side * half_gap, 0, 0))
        skin.ball(p - forward * r * 0.2, r * 1.35, "socket", bone, squash=(1.0, 0.6, 0.9))
        skin.ball(p + forward * r * 0.25, r, "glow", bone, squash=(1.0, 0.7, 0.85))


def teeth(skin, y0, y1, x, z, size, bone, down=True, count=4):
    for k in range(count):
        y = y0 + (y1 - y0) * (k + 0.5) / count
        for side in (-1.0, 1.0):
            p = Vector((side * x, y, z))
            skin.rod(p, p + Vector((0, 0, -size if down else size)), size * 0.35, 0.0, "tooth", bone, sides=4)


# ---------------------------------------------------------------- the hound

def build_animal(file, length, bulk=1.0, spikes=True, ears=True, horns=False, ribs_on=(("Torso2", 3), ("Torso", 2)), snout=0.42, collar=True):
    """A skeleton on Quaternius's animal rig (wolf, husky, bull, cow share its bone names)."""
    rig = Rig(os.path.join(VENDOR, file))
    rig.fit(length)
    s = Skin()
    k = length / 5.3 * bulk
    for i, b in enumerate(("Back", "Torso", "Torso2", "Torso3")):
        if rig.has(b):
            lo, hi = rig.box(b)
            spike = (0.32 * k if b != "Back" else 0.2 * k) if spikes else 0.0
            vertebra(s, Vector((0, (lo.y + hi.y) / 2, hi.z - 0.12 * k)), 0.14 * k, b, spike=spike, seed=i)
    for b, n in ribs_on:
        if rig.has(b):
            ribs(s, rig, b, n)
    lo, hi = rig.box("Back")
    s.ball(Vector((0, (lo.y + hi.y) / 2, hi.z - 0.22 * k)), min((hi.x - lo.x) * 0.36, 0.3 * k), "bone_dark", "Back", squash=(1.0, 1.1, 0.45), rough=0.05, seed=7)
    necks = [b for b in ("Neck1", "Neck2", "Neck3") if rig.has(b)]
    for i, b in enumerate(necks):
        lo, hi = rig.box(b)
        vertebra(s, Vector((0, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 + 0.05 * k)), 0.13 * k, b, spike=0.18 * k if spikes else 0.0, seed=10 + i)
    lo, hi = rig.box(necks[0])
    c = Vector((0, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 + 0.05 * k))
    ring = [c + Vector((math.cos(a) * 0.22 * k, 0, math.sin(a) * 0.22 * k)) for a in [2 * math.pi * i / 10 for i in range(11)]]
    if collar:
        s.tube(ring, 0.05 * k, "band", necks[0], sides=6)
    tails = [b for b in (f"Tail{i}" for i in range(1, 9)) if rig.has(b)]
    for i, b in enumerate(tails):
        r = (0.12 - i * 0.008) * k
        vertebra(s, rig.centre(b), r, b, spike=r * 1.4 if spikes and i < len(tails) - 2 else 0.0, seed=20 + i)
    tip = rig.centre(tails[-1])
    s.rod(tip, tip + Vector((0, 0.3 * k, -0.05 * k)), 0.06 * k, 0.0, "bone", tails[-1], sides=5)
    for side in ("L", "R"):
        if rig.has(f"FrontShoulder.{side}"):
            lo, hi = rig.box(f"FrontShoulder.{side}")
            c = rig.centre(f"FrontShoulder.{side}")
            s.ball(c, (hi.z - lo.z) * 0.3, "bone", f"FrontShoulder.{side}", squash=(0.35, 0.8, 1.0))
        x = f".{side}"
        leg_chain(s, rig, [("FrontUpperLeg" + x, "FrontUpperLeg" + x, "FrontLowerLeg" + x), ("FrontLowerLeg" + x, "FrontLowerLeg" + x, "IKFrontLeg" + x),
                           ("IKFrontLeg" + x, "IKFrontLeg" + x, "FF" + x)], 0.075 * k, band_at="FrontLowerLeg" + x)
        leg_chain(s, rig, [("BackLeg" + x, "BackLeg" + x, "BackUpperLeg" + x), ("BackUpperLeg" + x, "BackUpperLeg" + x, "BackLowerLeg" + x),
                           ("BackLowerLeg" + x, "BackLowerLeg" + x, "IKBackLeg" + x), ("IKBackLeg" + x, "IKBackLeg" + x, "FFB" + x)], 0.085 * k, band_at="BackLowerLeg" + x)
        for b in ("FF", "FFB"):
            paw(s, rig, f"{b}.{side}", claws=3 if not horns else 2)
    lo, hi = rig.box("Head")
    w = (hi.x - lo.x) / 2 * (0.6 if horns else 1.0)
    back, front = hi.y, lo.y
    cz = lo.z + (hi.z - lo.z) * 0.55
    s.ball(Vector((0, back - (back - front) * 0.28, cz + 0.08 * k)), w * 0.78, "bone", "Head", squash=(1.0, 1.05, 0.85), rough=0.05, seed=3)
    snout_back = Vector((0, back - (back - front) * snout, cz))
    s.rod(snout_back, Vector((0, front, cz - 0.04 * k)), w * 0.62, w * (0.46 if horns else 0.36), "bone", "Head", sides=6)
    s.rod(snout_back + Vector((0, 0, -w * 0.45)), Vector((0, front + 0.05 * k, cz - w * 0.55)), w * 0.4, w * 0.24, "bone_dark", "Head", sides=6)
    if not horns:
        s.ball(Vector((0, front + 0.06 * k, cz + 0.02 * k)), w * 0.2, "socket", "Head", squash=(1.2, 0.5, 0.7))
        teeth(s, front + 0.1 * k, front + (back - front) * 0.5, w * 0.38, cz - w * 0.33, 0.13 * k, "Head")
        teeth(s, front + 0.12 * k, front + (back - front) * 0.45, w * 0.3, cz - w * 0.48, 0.1 * k, "Head", down=False, count=3)
    else:
        for side in (-1.0, 1.0):   # nostrils
            s.ball(Vector((side * w * 0.18, front + 0.04 * k, cz - 0.02 * k)), w * 0.12, "socket", "Head", squash=(1.0, 0.5, 1.2))
    eyes(s, Vector((0, back - (back - front) * 0.46, cz + 0.16 * k)), w * 0.42, w * 0.17, "Head")
    if ears:
        for side in (-1.0, 1.0):
            base = Vector((side * w * 0.55, back - (back - front) * 0.2, cz + w * 0.55))
            s.rod(base, base + Vector((side * 0.08 * k, 0.08 * k, 0.32 * k)), w * 0.2, 0.0, "bone", "Head", sides=4)
    if horns:
        # Big horns sweeping out and up, an iron band near each root, and a blue flame over each eye.
        for side in (-1.0, 1.0):
            pts = []
            for i in range(8):
                t = i / 7
                pts.append(Vector((side * w * (0.5 + 1.9 * t), back - (back - front) * (0.3 + 0.35 * t * t), cz + w * (0.55 + 0.25 * t + 1.6 * t * t))))
            for i in range(len(pts) - 1):
                r = w * 0.28 * (1.0 - i / 7) + 0.01 * k
                s.rod(pts[i], pts[i + 1], r, w * 0.28 * (1.0 - (i + 1) / 7) + 0.005 * k, "bone", "Head", sides=7)
            s.tube([pts[1] + Vector((0, 0, 0)), pts[1] + Vector((side * 0.001, 0, 0))], w * 0.33, "iron", "Head", sides=8)
            flame = Vector((side * w * 0.42, back - (back - front) * 0.5, cz + 0.3 * k))
            s.rod(flame, flame + Vector((0, 0.05 * k, 0.32 * k)), w * 0.16, 0.0, "glow", "Head", sides=5)
    return rig, s


def build_hound(length):
    return build_animal("Wolf_P1gU3Qkr9r.glb", length)


def build_ox(length):
    return build_animal("Bull_a8PIIYwF7r.glb", length, bulk=1.35, spikes=False, ears=False, horns=True,
                        ribs_on=(("Torso3", 2), ("Torso2", 2), ("Torso", 2)), snout=0.5, collar=False)


def build_dragon(length):
    rig = Rig(os.path.join(VENDOR, "Stegosaurus_eFcNbOlpvl.glb"))
    rig.fit(length)
    s = Skin()
    lo, hi = rig.box("Torso")
    u = (hi.x - lo.x) / 2          # half the chest's width: every size below is a share of it
    H = rig.head
    # Spine from the hips to the head, then down the tail, a vertebra and a spike every step.
    chain = [("Hips", "Hips"), ("Torso", "Torso"), ("Shoulders", "Shoulders"), ("Neck", "Neck")]
    steps = []
    for (b, j), (_, j2) in zip(chain, chain[1:] + [("Head", "Head")]):
        for t in (0.0, 0.5):
            steps.append((b, H[j].lerp(H[j2], t)))
    tail = ["Back", "Tail1", "Tail2", "Tail3", "Tail4", "Tail5"]
    for a, b in zip(["Hips"] + tail[1:-1], tail[1:]):
        for t in (0.0, 0.34, 0.67):
            steps.append((a if a != "Hips" else "Back", H[a].lerp(H[b], t)))
    for i, (b, at) in enumerate(steps):
        r = u * (0.42 if i < 8 else max(0.16, 0.42 - (i - 8) * 0.025))
        vertebra(s, at, r, b, spike=r * 1.6, seed=40 + i)
    end = H["Tail5"]
    s.rod(end, end + (end - H["Tail4"]).normalized() * u * 1.2, u * 0.12, 0.0, "bone", "Tail5", sides=5)
    for b, n in (("Torso", 3), ("Shoulders", 2)):
        ribs(s, rig, b, n, spine_z=H[b].z)
    core = rig.centre("Torso")
    core.z = (H["Torso"].z + rig.box("Torso")[0].z) / 2
    s.ball(core, u * 0.42, "glow", "Torso", squash=(0.8, 1.0, 1.0))
    lo, hi = rig.box("Hips") if rig.has("Hips") else (H["Hips"] - Vector((u, u, u)), H["Hips"] + Vector((u, u, u)))
    s.ball(H["Hips"] - Vector((0, 0, u * 0.25)), u * 0.6, "bone_dark", "Hips" if rig.has("Hips") else "Back", squash=(1.0, 1.2, 0.5), rough=0.05, seed=5)
    for side in ("L", "R"):
        x = "." + side
        # The rig's hip and shoulder joints sit far out to the side; a short stout bone joins each to the body.
        for top, body in (("FrontUpLeg" + x, "Shoulders"), ("BackUpLeg" + x, "Hips")):
            a = H[top]
            s.rod(Vector((a.x * 0.35, a.y, a.z + u * 0.15)), a, u * 0.3, u * 0.3, "bone_dark", top.replace("Up", ""), sides=8)
        leg_chain(s, rig, [("FrontUpLeg" + x, "FrontUpLeg" + x, "FrontLowLeg" + x), ("FrontLowLeg" + x, "FrontLowLeg" + x, "FrontFoot" + x)], u * 0.22, band_at="FrontLowLeg" + x)
        leg_chain(s, rig, [("BackUpLeg" + x, "BackUpLeg" + x, "BackLowLeg" + x), ("BackLowLeg" + x, "BackLowLeg" + x, "BackFoot" + x)], u * 0.26, band_at="BackLowLeg" + x)
        for b in ("FrontFoot", "BackFoot"):
            paw(s, rig, b + x, claws=3)
    # Skull: bigger than the stegosaurus's little head, long jaws open, teeth, two horns swept back, glowing eyes.
    lo, hi = rig.box("Head")
    c = (lo + hi) / 2
    w = u * 0.85
    back, front = c.y + w * 1.2, c.y - w * 2.4
    cz = c.z + w * 0.2
    s.ball(Vector((0, back - w * 0.5, cz + w * 0.25)), w * 0.95, "bone", "Head", squash=(1.0, 1.1, 0.85), rough=0.05, seed=9)
    s.rod(Vector((0, back - w * 1.0, cz + w * 0.1)), Vector((0, front, cz - w * 0.05)), w * 0.7, w * 0.42, "bone", "Head", sides=6)
    s.rod(Vector((0, back - w * 0.9, cz - w * 0.5)), Vector((0, front + w * 0.2, cz - w * 1.15)), w * 0.45, w * 0.26, "bone_dark", "Head", sides=6)
    teeth(s, front + w * 0.25, back - w * 1.1, w * 0.4, cz - w * 0.42, w * 0.38, "Head", count=4)
    teeth(s, front + w * 0.45, back - w * 1.1, w * 0.3, cz - w * 0.95, w * 0.3, "Head", down=False, count=3)
    eyes(s, Vector((0, back - w * 1.05, cz + w * 0.5)), w * 0.5, w * 0.2, "Head")
    for side in (-1.0, 1.0):
        pts = [Vector((side * w * (0.45 + 0.2 * t), back - w * (0.4 - 1.9 * t), cz + w * (0.7 + 0.9 * t - 0.3 * t * t))) for t in [i / 6 for i in range(7)]]
        for i in range(6):
            s.rod(pts[i], pts[i + 1], w * 0.24 * (1 - i / 6) + 0.01, w * 0.24 * (1 - (i + 1) / 6) + 0.005, "bone", "Head", sides=6)
    return rig, s


def build_colossus(name):
    """Two tiles a side, about 4.4 high. Blender axes here: z up, the front is -y (+z after import)."""
    parts = []
    body = Skin()
    hip_z, top = 2.0, 3.4
    body.ball(Vector((0, 0, hip_z)), 0.95, "bone_dark", "x", squash=(1.0, 1.0, 0.35), rough=0.04, seed=1)
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        pts = []
        for k in range(7):
            t = k / 6
            r = 0.85 + 0.3 * math.sin(math.pi * t)
            pts.append((math.cos(a) * r, math.sin(a) * r, hip_z + 0.15 + (top - hip_z - 0.15) * t))
        body.tube(pts, 0.085, "bone", "x", sides=6)
    ring = [(math.cos(a) * 0.95, math.sin(a) * 0.95, top) for a in [2 * math.pi * i / 16 for i in range(17)]]
    body.tube(ring, 0.13, "band", "x", sides=6)
    for i in range(8):
        a = 2 * math.pi * i / 8
        body.ball(Vector((math.cos(a) * 1.06, math.sin(a) * 1.06, top)), 0.07, "iron", "x")
    rng = random.Random(12)
    skulls = [(Vector((0, -0.05, top + 0.75)), 0.5)] + [(Vector((math.cos(a) * 0.68, math.sin(a) * 0.68, top + 0.28 + 0.12 * (i % 2))), 0.3) for i, a in enumerate([2 * math.pi * j / 7 + 0.3 for j in range(7)])]
    for i, (c, r) in enumerate(skulls):
        body.ball(c, r, "bone", "x", squash=(0.95, 1.0, 0.9), rough=0.04, seed=30 + i)
        face = (Vector((c.x, c.y, 0)).normalized() if i else Vector((0, -1, 0)))
        body.ball(c + face * r * 0.75 + Vector((0, 0, -r * 0.45)), r * 0.42, "bone_dark", "x", squash=(1.0, 1.0, 0.7))
        side = Vector((-face.y, face.x, 0))
        for sx in (-1.0, 1.0):
            e = c + face * r * 0.8 + side * sx * r * 0.36 + Vector((0, 0, r * 0.05))
            body.ball(e, r * 0.24, "socket", "x", squash=(1.0, 1.0, 0.9))
            body.ball(e + face * r * 0.08, r * 0.15, "glow", "x")
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            body.ball(Vector((sx * 0.62, sy * 0.62, hip_z - 0.05)), 0.24, "bone", "x", squash=(1.0, 1.0, 0.9))
    parts.append((name, body, None))

    gem = Skin()                   # the blue crystal in the cage: spin it about local z (y after import)
    gem.rod(Vector((0, 0, -0.62)), Vector((0, 0, 0.0)), 0.0005, 0.42, "glow", "x", sides=6)
    gem.rod(Vector((0, 0, 0.0)), Vector((0, 0, 0.62)), 0.42, 0.0005, "glow", "x", sides=6)
    parts.append((name + "_crystal", gem, Vector((0, 0, 2.7))))

    for label, sx, sy in (("fr", -1.0, -1.0), ("fl", 1.0, -1.0), ("br", -1.0, 1.0), ("bl", 1.0, 1.0)):   # facing -y, the right side is -x
        leg = Skin()               # hinged at the hip: swing it about local x to step
        out = Vector((sx, sy, 0)).normalized()
        knee = out * 0.75 + Vector((0, 0, 0.35))
        foot = out * 1.0 + Vector((0, 0, -hip_z + 0.12))
        leg.rod(Vector((0, 0, 0)), knee, 0.16, 0.13, "bone", "x", sides=8)
        leg.ball(knee, 0.2, "bone", "x")
        leg.rod(knee, foot, 0.14, 0.11, "bone", "x", sides=8)
        m = knee.lerp(foot, 0.3)
        d = (foot - knee).normalized()
        leg.rod(m - d * 0.12, m + d * 0.12, 0.2, 0.2, "band", "x", sides=8)
        leg.ball(foot + Vector((0, 0, 0.0)), 0.2, "bone_dark", "x", squash=(1.1, 1.1, 0.6))
        for k in range(3):
            a = math.atan2(out.y, out.x) + (k - 1) * 0.55
            base = foot + Vector((math.cos(a), math.sin(a), 0)) * 0.14 + Vector((0, 0, -0.06))
            leg.rod(base, base + Vector((math.cos(a), math.sin(a), 0)) * 0.18 + Vector((0, 0, -0.05)), 0.06, 0.0, "claw", "x", sides=5)
        parts.append((f"{name}_leg_{label}", leg, Vector((sx * 0.62, sy * 0.62, hip_z))))
    return parts


def build_cart(name):
    """The rift ox's cart of skulls: no rig, two wheels as their own objects so world can spin them. Long along y,
    its shafts pointing forward (-y) to where the ox walks; origin on the ground under the axle."""
    k = 1.0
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
        bed.ball(p, 0.17, "bone", "x", squash=(0.9, 1.0, 0.85), rough=0.04, seed=i)
        for sx in (-1.0, 1.0):
            bed.ball(p + Vector((sx * 0.06, -0.14, 0.02)), 0.045, "socket", "x")
    bed.rod(Vector((-0.55, 0.75, 0.6)), Vector((-0.55, 0.75, 1.9)), 0.04, 0.035, "wood_dark", "x", sides=6)
    bed.rod(Vector((-0.55, 0.75, 1.85)), Vector((-0.1, 0.55, 1.85)), 0.03, 0.03, "wood_dark", "x", sides=6)
    bed.rod(Vector((-0.1, 0.55, 1.83)), Vector((-0.1, 0.55, 1.62)), 0.012, 0.012, "iron", "x", sides=4)
    lamp = Vector((-0.1, 0.55, 1.5))
    for dx, dy in ((-0.08, -0.08), (0.08, -0.08), (0.08, 0.08), (-0.08, 0.08)):
        bed.rod(lamp + Vector((dx, dy, -0.12)), lamp + Vector((dx, dy, 0.12)), 0.012, 0.012, "iron", "x", sides=4)
    bed.rod(lamp + Vector((0, 0, 0.12)), lamp + Vector((0, 0, 0.22)), 0.12, 0.0, "iron", "x", sides=4)
    bed.box(lamp + Vector((0, 0, -0.13)), Vector((0.2, 0.2, 0.03)), "iron", "x")
    bed.ball(lamp, 0.09, "glow", "x", squash=(1.0, 1.0, 1.4))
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
POSES = {
    "bone_hound": [("rest", None, 0), ("run", "Gallop", 0.3), ("leap", "Gallop_Jump", 0.45)],
    "rift_ox": [("rest", None, 0), ("walk", "Walk", 0.3), ("headbutt", "Attack_Headbutt", 0.5), ("front", None, 0, 0)],
    "bone_dragon": [("rest", None, 0), ("walk", "Walk", 0.3), ("attack", "Attack", 0.5), ("side", None, 0, 90)],
}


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
    drop_body_actions()
    ob = skin.to_object(name, rig.arm, bone_mat, glow_mat)
    rig.arm.name = name + "_rig"
    bpy.ops.object.select_all(action="DESELECT")
    rig.arm.select_set(True)
    ob.select_set(True)
    path = os.path.join(OUT, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_animations=True,
                              export_animation_mode="ACTIONS", export_cameras=False, export_lights=False)
    return ob


def export_static(name, parts, span=3.2):
    """A model with no rig: one object per part, a moving part placed at its pivot."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bone_mat, glow_mat = palette_material(), glow_material()
    objs = []
    for pname, skin, at in parts:
        me = bpy.data.meshes.new(pname)
        me.from_pydata(skin.v if at is None else [tuple(Vector(v)) for v in skin.v], [], skin.f)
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
            ob.location = at
        bpy.context.scene.collection.objects.link(ob)
        objs.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB", use_selection=True, export_yup=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    print(f"{name}: {sum(len(sk.f) for _, sk, _ in parts)} faces, {len(parts)} objects")
    render(name, None, [("rest", None, 0), ("side", None, 0, 90)], span=span)


ZOOM = {"bone_dragon": 0.85}


def render(name, rig, frames, span=None):
    """A picture of the boss at rest and in a few poses, side by side, from the game camera's angle."""
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.07, 0.09, 1.0)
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
    scene.render.resolution_x, scene.render.resolution_y = 900, 700
    if span is None:
        span = float(max(np.ptp(np.concatenate(list(rig.cluster.values())), axis=0))) * ZOOM.get(name, 1.0)
    for entry in frames:
        label, action, frame = entry[:3]
        turn = entry[3] if len(entry) > 3 else 35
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
        mid = np.concatenate(list(rig.cluster.values())).mean(axis=0) if rig is not None else (0, 0, 0)
        target = Vector((0, float(mid[1]), span * 0.25))
        d = Vector((math.sin(math.radians(turn)), -math.cos(math.radians(turn)), 0.65)).normalized() * span * 1.9
        cam.location = target + d
        cam.rotation_mode = "QUATERNION"
        cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
        scene.render.filepath = os.path.join(RENDERS, f"{name}_{label}.png")
        bpy.ops.render.render(write_still=True)


def main():
    for name, (build, length) in BOSSES.items():
        if ONLY and name not in ONLY:
            continue
        rig, skin = build(length)
        bone_mat, glow_mat = palette_material(), glow_material()
        export(name, rig, skin, bone_mat, glow_mat)
        print(f"{name}: {len(skin.f)} faces, {len(rig.arm.data.bones)} bones, {len(bpy.data.actions)} actions")
        render(name, rig, POSES[name])
    if not ONLY or "rift_ox_cart" in ONLY:
        export_static("rift_ox_cart", build_cart("rift_ox_cart"))
    if not ONLY or "skull_colossus" in ONLY:
        export_static("skull_colossus", build_colossus("skull_colossus"), span=7.5)


main()
