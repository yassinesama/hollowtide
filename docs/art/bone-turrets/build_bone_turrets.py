# Builds the enemy's three bone turrets in the open Blender file and exports one .glb each.
# Run inside Blender: exec(open(this_file).read()). Bone versions of our arrow tower, catapult and
# flame tower: same footprint and height as docs/oak/*.glb, flat bone white, the bosses' blue on the
# parts named *_glow. Blender faces -Y here, which the glTF export turns into +Z (world's format).
# Parts: <name> (the fixed body), <name>_aim (the head that turns, pivot on its turning point),
# <name>_aim_glow (glowing bits of the head, child of _aim), <name>_glow (glowing bits of the body).
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Quaternion

OUT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Resources/Decor/"
EXPORT = globals().get("EXPORT", False)

def mat(name, rgb, glow=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = 0.8
    if glow:
        p.inputs["Emission Color"].default_value = (*rgb, 1)
        p.inputs["Emission Strength"].default_value = glow
    m.diffuse_color = (*rgb, 1)
    return m

BONE = mat("bone", (0.86, 0.82, 0.70))
GLOW = mat("bone_glow", (0.12, 0.45, 1.0), glow=3.0)

class Part:
    def __init__(self): self.bm = bmesh.new()
    def tube(self, a, b, r1, r2=None, seg=6):
        a, b = Vector(a), Vector(b); d = b - a
        q = d.to_track_quat('Z', 'Y')
        m = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
        bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2 if r2 is not None else r1, depth=d.length, matrix=m)
    def ball(self, c, r, scale=(1, 1, 1), sub=1):
        m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((*scale, 1))
        bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=r, matrix=m)
    def box(self, c, size, rot_z=0.0):
        m = Matrix.Translation(Vector(c)) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal((*size, 1))
        bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
    def bone(self, a, b, r):
        # a long bone: a shaft with two knuckles at each end
        a, b = Vector(a), Vector(b); d = (b - a).normalized()
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 0.1: side = Vector((1, 0, 0))
        side.normalize()
        self.tube(a, b, r, r * 0.85)
        for end in (a, b):
            for s in (-1, 1): self.ball(end + side * s * r * 0.9, r * 1.35)
    def arc(self, c, radius, a0, a1, r, axis='Y', steps=6, tilt=0.0):
        # a rib: a curved tube around c, angles in degrees, in the plane across axis
        pts = []
        for i in range(steps + 1):
            t = math.radians(a0 + (a1 - a0) * i / steps)
            if axis == 'Y': p = Vector((math.cos(t) * radius, 0, math.sin(t) * radius))
            elif axis == 'X': p = Vector((0, math.cos(t) * radius, math.sin(t) * radius))
            else: p = Vector((math.cos(t) * radius, math.sin(t) * radius, 0))
            pts.append(Matrix.Rotation(tilt, 3, 'Z') @ p + Vector(c))
        for i in range(steps): self.tube(pts[i], pts[i + 1], r, r * 0.92, seg=5)
        return pts
    def skull(self, c, s, look=Vector((0, -1, 0)), glow=None):
        # a cranium, a muzzle, a jaw, two glowing eyes looking along look (-Y by default)
        c = Vector(c)
        self.ball(c, s, (0.9, 1.0, 0.85), sub=2)
        self.box(c + Vector((0, -0.62 * s, -0.42 * s)), (0.95 * s, 0.7 * s, 0.55 * s))
        self.box(c + Vector((0, -0.55 * s, -0.78 * s)), (0.8 * s, 0.75 * s, 0.18 * s))
        for t in range(-2, 3): self.box(c + Vector((t * 0.17 * s, -0.95 * s, -0.66 * s)), (0.1 * s, 0.08 * s, 0.14 * s))
        if glow is not None:
            for x in (-0.32, 0.32): glow.ball(c + Vector((x * s, -0.86 * s, 0.05 * s)), 0.17 * s, (1, 0.6, 0.8), sub=1)
    def vertebra(self, c, r, h):
        c = Vector(c)
        self.tube(c - Vector((0, 0, h / 2)), c + Vector((0, 0, h / 2)), r, r * 0.9, seg=8)
        for k in range(4):
            t = k * math.pi / 2 + math.pi / 4
            d = Vector((math.cos(t), math.sin(t), 0))
            self.tube(c + d * r * 0.8, c + d * r * 1.55 + Vector((0, 0, h * 0.35)), r * 0.22, r * 0.06, seg=4)

def make(name, part, origin=(0, 0, 0), parent=None, material=BONE):
    old = bpy.data.objects.get(name)
    if old: bpy.data.objects.remove(old)
    for m in [m for m in bpy.data.meshes if m.name == name or m.name.startswith(name + ".")]:
        if m.users == 0: bpy.data.meshes.remove(m)
    me = bpy.data.meshes.new(name)
    bmesh.ops.remove_doubles(part.bm, verts=part.bm.verts, dist=0.0005)
    bmesh.ops.translate(part.bm, vec=-Vector(origin), verts=part.bm.verts)
    part.bm.to_mesh(me); part.bm.free()
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new(name, me)
    me.materials.append(material)
    col = bpy.data.collections.get("bone_turrets") or bpy.data.collections.new("bone_turrets")
    if col.name not in bpy.context.scene.collection.children: bpy.context.scene.collection.children.link(col)
    col.objects.link(o)
    if parent is not None:
        o.parent = parent
        o.location = Vector(origin) - parent.location
    else:
        o.location = Vector(origin)
    return o

# ---------------------------------------------------------------- bone spitter (arrow tower)
def arrow():
    n = "bone_arrow_tower"
    body, glow, aim, aimglow = Part(), Part(), Part(), Part()
    w, top = 0.72, 1.55
    for sx in (-1, 1):
        for sy in (-1, 1):
            body.bone((sx * w, sy * w, 0.05), (sx * w * 0.8, sy * w * 0.8, top), 0.075)
            body.ball((sx * w, sy * w, 0.05), 0.16, (1, 1, 0.5))
    # crossed rib braces on each side
    for k in range(4):
        t = k * math.pi / 2
        a = Vector((math.cos(t), math.sin(t), 0)); s = Vector((-a.y, a.x, 0))
        body.tube(a * w * 0.95 + s * w * 0.95 + Vector((0, 0, 0.3)), a * w * 0.85 - s * w * 0.85 + Vector((0, 0, 1.2)), 0.04)
        body.tube(a * w * 0.95 - s * w * 0.95 + Vector((0, 0, 0.3)), a * w * 0.85 + s * w * 0.85 + Vector((0, 0, 1.2)), 0.04)
    # the deck: a ring of flat shoulder blades round a big vertebra
    body.vertebra((0, 0, top), 0.55, 0.16)
    for k in range(8):
        t = k * math.pi / 4
        body.box((math.cos(t) * 0.62, math.sin(t) * 0.62, top + 0.02), (0.42, 0.2, 0.06), rot_z=t + math.pi / 2)
    # a hanging blue lantern skull-of-wisps under the deck
    glow.ball((0, 0, top - 0.32), 0.12, sub=1)
    # head: a skull holding a rib bow, bolt nocked, pivot on the deck centre
    piv = Vector((0, 0, top + 0.1))
    aim.vertebra(piv + Vector((0, 0, 0.08)), 0.18, 0.18)
    aim.skull(piv + Vector((0, 0.12, 0.45)), 0.3, glow=aimglow)
    bow_c = piv + Vector((0, -0.42, 0.42))
    aim.tube(piv + Vector((0, 0.0, 0.2)), bow_c + Vector((0, 0.06, 0)), 0.05)
    aim.arc(bow_c + Vector((0, 0.42, 0)), 0.62, 180 + 40, 360 - 40, 0.075, axis='Z', steps=6)
    # cords drawn back to the nock, bolt along -Y
    tips = [bow_c + Vector((0, 0.42, 0)) + Vector((math.cos(math.radians(a)) * 0.62, math.sin(math.radians(a)) * 0.62, 0)) for a in (220, 320)]
    nock = bow_c + Vector((0, 0.32, 0))
    for t in tips: aimglow.tube(t, nock, 0.02, seg=4)
    aimglow.tube(nock, bow_c + Vector((0, -0.55, 0)), 0.045, 0.045, seg=5)
    aimglow.tube(bow_c + Vector((0, -0.55, 0)), bow_c + Vector((0, -0.8, 0)), 0.1, 0.0, seg=5)
    b = make(n, body); make(n + "_glow", glow, material=GLOW)
    a = make(n + "_aim", aim, origin=piv); make(n + "_aim_glow", aimglow, origin=piv, parent=a, material=GLOW)
    bpy.data.objects[n + "_glow"].location = (0, 0, 0)
    return n

# ---------------------------------------------------------------- bone thrower (catapult)
def catapult():
    n = "bone_catapult"
    body, glow, aim, aimglow = Part(), Part(), Part(), Part()
    w, top = 1.2, 0.95
    for sx in (-1, 1):
        for sy in (-1, 1):
            body.bone((sx * w * 1.05, sy * w * 1.05, 0.05), (sx * w, sy * w, top), 0.1)
            body.ball((sx * w * 1.05, sy * w * 1.05, 0.05), 0.2, (1, 1, 0.5))
            body.ball((sx * w, sy * w, top + 0.12), 0.16, sub=1)
    # deck: a spine along each side and ribs across, like a beast lying on its back
    for sx in (-1, 1): body.tube((sx * w, -w, top), (sx * w, w, top), 0.09, seg=6)
    for k in range(7):
        y = -w + k * (2 * w / 6)
        body.arc((0, y, top + 2.05), 2.2, 237, 303, 0.06, axis='Y', steps=4)
    # turning ring, a vertebra wheel
    piv = Vector((0, 0, top + 0.22))
    aim.tube(piv - Vector((0, 0, 0.07)), piv + Vector((0, 0, 0.07)), 0.72, 0.68, seg=10)
    for k in range(10):
        t = k * math.pi / 5
        aim.ball(piv + Vector((math.cos(t) * 0.72, math.sin(t) * 0.72, 0.05)), 0.09, sub=1)
    # two upright jaw bones carrying the axle
    for sx in (-1, 1):
        aim.bone(piv + Vector((sx * 0.45, 0.25, 0.05)), piv + Vector((sx * 0.45, 0.05, 0.85)), 0.07)
    axle = piv + Vector((0, 0.05, 0.85))
    aim.tube(axle + Vector((-0.55, 0, 0)), axle + Vector((0.55, 0, 0)), 0.06)
    # throwing arm: a long thigh bone swung up forward (firing pose), skull cup at the end
    tip = axle + Vector((0, -0.7, 0.55))
    aim.bone(axle + Vector((0, 0.5, -0.4)), tip, 0.08)
    aim.ball(axle + Vector((0, 0.55, -0.48)), 0.22, (1.2, 1, 1), sub=1)   # counterweight knuckle
    aim.skull(tip + Vector((0, -0.08, 0.12)), 0.22, glow=aimglow)
    aimglow.ball(tip + Vector((0, -0.6, 0.3)), 0.2, sub=2)                # the blue shot leaving the cup
    aimglow.ball(tip + Vector((0, -0.32, 0.2)), 0.09, sub=1)
    # blue coals in a rib basket on the deck back
    glow.ball((0, w * 0.7, top + 0.18), 0.16, sub=1)
    glow.ball((0.2, w * 0.75, top + 0.14), 0.12, sub=1)
    make(n, body); make(n + "_glow", glow, material=GLOW)
    a = make(n + "_aim", aim, origin=piv); make(n + "_aim_glow", aimglow, origin=piv, parent=a, material=GLOW)
    return n

# ---------------------------------------------------------------- blue fire (flame tower)
def flame():
    n = "bone_flame_tower"
    body, glow, aim, aimglow = Part(), Part(), Part(), Part()
    # a foot of crossed thigh bones, then a column of stacked vertebrae narrowing up
    for k in range(4):
        t = k * math.pi / 2 + math.pi / 4
        d = Vector((math.cos(t), math.sin(t), 0))
        body.bone(d * 0.95 + Vector((0, 0, 0.08)), d * 0.25 + Vector((0, 0, 0.75)), 0.09)
    body.tube((0, 0, 0), (0, 0, 0.18), 0.85, 0.8, seg=8)
    z, r = 0.3, 0.55
    for i in range(7):
        body.vertebra((0, 0, z), r, 0.26); z += 0.32; r *= 0.93
    # a ribcage cradle round the top
    cage = z + 0.05
    for k in range(6):
        t = k * math.pi / 3
        body.arc((0, 0, cage - 0.5), 0.55, 0, 80, 0.045, axis='X', steps=4, tilt=t)
    body.tube((0, 0, cage - 0.05), (0, 0, cage + 0.05), 0.5, 0.5, seg=8)
    # blue fire burning inside the column gaps
    for i in range(3): glow.ball((0, 0, 0.62 + i * 0.64), 0.2, (1.5, 1.5, 0.5), sub=1)
    # head: a big skull breathing blue fire forward (firing pose)
    piv = Vector((0, 0, cage + 0.05))
    head = piv + Vector((0, 0, 0.4))
    aim.skull(head, 0.38, glow=aimglow)
    for sx in (-1, 1):   # horns
        aim.tube(head + Vector((sx * 0.3, 0.05, 0.2)), head + Vector((sx * 0.55, 0.25, 0.55)), 0.07, 0.01, seg=5)
    mouth = head + Vector((0, -0.4, -0.25))
    for i, (dy, dz, s) in enumerate([(-0.1, 0, 0.16), (-0.35, -0.02, 0.2), (-0.65, -0.05, 0.24), (-0.95, -0.1, 0.22)]):
        aimglow.ball(mouth + Vector((0, dy, dz)), s, (1, 1.4, 0.8), sub=1)
    for sx in (-1, 1):
        aimglow.tube(mouth + Vector((sx * 0.08, -0.3, 0.05)), mouth + Vector((sx * 0.28, -1.15, 0.25)), 0.08, 0.0, seg=5)
    make(n, body); make(n + "_glow", glow, material=GLOW)
    a = make(n + "_aim", aim, origin=piv); make(n + "_aim_glow", aimglow, origin=piv, parent=a, material=GLOW)
    return n

names = [arrow(), catapult(), flame()]
bpy.context.view_layer.update()
for i, n in enumerate(names):
    for o in bpy.data.collections["bone_turrets"].objects:
        if o.parent is None and o.name.startswith(n): o["turret"] = n

def tris(n):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.name.startswith(n) and o.type == 'MESH')

for n in names:
    objs = [o for o in bpy.data.objects if o.name.startswith(n)]
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = [min(p[i] for p in pts) for i in range(3)]; hi = [max(p[i] for p in pts) for i in range(3)]
    print(n, "tris", tris(n), "size", [round(hi[i] - lo[i], 2) for i in range(3)], "z", round(lo[2], 2), round(hi[2], 2))

if EXPORT:
    for n in names:
        bpy.ops.object.select_all(action='DESELECT')
        for o in bpy.data.objects:
            if o.name.startswith(n): o.select_set(True)
        bpy.ops.export_scene.gltf(filepath=OUT + n + ".glb", use_selection=True, export_yup=True, export_apply=True, export_materials='EXPORT')
        print("exported", OUT + n + ".glb")
