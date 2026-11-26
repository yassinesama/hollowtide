# Where the necromancer's meteor lands (card meteor-impact-art, 26 Nov: "if art could do smtg a little more fancy for
# the meteor impact, I would accept it"). The blast is 3 tiles each way (necromancer splashTiles 3), so 6 m across; the
# crater is the hole in its middle, about 3 tiles wide, and the scorch picture covers the whole blast. Three things for
# world, all with the origin on the ground at the point of impact (glTF: metres, Y up):
#   meteor_crater.glb  crater_rim    a ring of thrown up earth 3.2 m across: scorched black inside, brown earth outside,
#                                    turf slabs torn up and tipped with their inner edge raised, loose stones (wood-set
#                                    palette, the oak material, so it sits with the buildings)
#                      crater_floor  the dark floor of the hole, 1.8 m across, its cracks glowing
#                      crater_heart  what is left of the meteor, half buried in the middle, glowing hotter
#                      (floor and heart share the material "meteor_impact": colour map plus glow map, the meteor's recipe
#                      from lava_kit.py; world fades its glow as the crater cools)
#   meteor_debris.glb  debris_1..5   burning chunks thrown out by the blast, each with its origin at its own centre,
#                                    placed where it comes to rest (1.7 to 2.6 m from the middle); same material
#   meteor_scorch.png  the burnt ground, 512 by 512 with see through edges: black in the middle, pale ash ring at the
#                      centre, brown at the edge, a ragged edge at 2 m pushed out in rays to the blast's edge (3 m),
#                      soot specks beyond; drawn flat on the ground 6 m wide
# Saves docs/art/meteor/impact.blend (with a ground and the scorch laid on it, for the pictures; neither is exported).
# Run: blender -b -P docs/art/meteor/build_impact.py [-- --no-export]
import math
import os
import random
import shutil
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
GAME = os.path.join(ROOT, "unity/Assets/Hollowtide/Art/Feel/missiles")
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "unity/Assets/Hollowtide/Art/Models/oak"))
sys.dont_write_bytecode = True
os.environ.setdefault("OAK_OUT", tempfile.mkdtemp(prefix="impact_"))
import build_oak as oak  # noqa: E402
from lava_kit import lava_material, lumpy  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

BLAST = 3.0          # the blast's reach in tiles (metres): the scorch is 2 x BLAST wide
FLOOR_R = 0.88       # the crater floor's radius
SEG = 20             # segments round the crater
# The rim's profile from the inside out: (radius, height, colour of the band outside this ring). The inner foot dips
# under the floor's edge so there is no gap; the crest is 0.3 m high, the outer foot meets the ground at 1.62 m.
RIM = [(0.80, 0.03, "coal"), (1.0, 0.2, "coal"), (1.12, 0.3, "coal_light"), (1.25, 0.26, "clay_dark"),
       (1.38, 0.16, "clay_dark"), (1.5, 0.07, "sand_foot"), (1.62, 0.0, None)]
DEBRIS = 5
rng = random.Random(26)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
palette, _ = oak.write_pictures(os.environ["OAK_OUT"])
oak_mat = oak.material("oak", palette)


def wobble(x, z, seed, amount):
    return amount * noise.noise(Vector((x * 1.7 + seed, z * 1.7 - seed, seed * 0.3)))


# ---------------------------------------------------------------- the rim (game coordinates: x right, y up, z forward)
rim = oak.Shape("crater_rim")
ring = []
for k, (r, h, _) in enumerate(RIM):
    row = []
    for i in range(SEG):
        a = 2 * math.pi * (i + 0.5 * (k % 2)) / SEG
        rr = r * (1 + wobble(math.cos(a), math.sin(a), 3 + k, 0.07)) if 0 < k < len(RIM) - 1 else r
        hh = max(0.0, h * (1 + wobble(math.cos(a) * 2, math.sin(a) * 2, 9, 0.45)))
        row.append((math.cos(a) * rr, hh, math.sin(a) * rr))
    ring.append(row)
verts = [p for row in ring for p in row]
for k in range(len(RIM) - 1):
    for i in range(SEG):
        j = (i + 1) % SEG
        a, b, c, d = k * SEG + i, k * SEG + j, (k + 1) * SEG + j, (k + 1) * SEG + i
        rim.add([verts[a], verts[b], verts[c]], [(0, 1, 2)], RIM[k][2])
        rim.add([verts[a], verts[c], verts[d]], [(0, 1, 2)], RIM[k][2])


def slab(centre, along, wide, deep, thick, tilt, yaw):
    """A torn up piece of turf: a thick plate, grass on top, earth under and round it, tipped so its inner edge (towards
    the crater) is raised by `tilt` degrees, turned `yaw` degrees about its own middle."""
    ux, uz = math.cos(along), math.sin(along)        # out from the crater
    tx, tz = -uz, ux                                 # along the rim
    ta, ya = math.radians(tilt), math.radians(yaw)
    pts = []
    for dy in (thick, 0.0):
        for su, st in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            u, t = su * deep / 2, st * wide / 2
            u, t = u * math.cos(ya) - t * math.sin(ya), u * math.sin(ya) + t * math.cos(ya)
            y = dy - u * math.sin(ta)                # the inner edge (u < 0) goes up
            u = u * math.cos(ta)
            pts.append((centre[0] + ux * u + tx * t, centre[1] + y, centre[2] + uz * u + tz * t))
    rim.add(pts, [(0, 1, 2, 3)], "grass_dark")
    rim.add(pts, [(7, 6, 5, 4)], "clay_dark")
    for q in range(4):
        n = (q + 1) % 4
        rim.add(pts, [(q, q + 4, n + 4, n)], "clay")


for i in range(8):
    a = 2 * math.pi * i / 8 + rng.uniform(-0.25, 0.25)
    r = rng.uniform(1.18, 1.42)
    base = 0.24 - (r - 1.12) * 0.55
    slab((math.cos(a) * r, base, math.sin(a) * r), a, rng.uniform(0.34, 0.5), rng.uniform(0.26, 0.38), 0.08,
         rng.uniform(28, 55), rng.uniform(-20, 20))
for i in range(11):
    a = rng.uniform(0, 2 * math.pi)
    r = rng.uniform(1.05, 1.75)
    size = rng.uniform(0.06, 0.13)
    h = 0.28 * max(0.0, 1 - abs(r - 1.15) / 0.5)
    rim.lump((math.cos(a) * r, h + size * 0.4, math.sin(a) * r), size, (1.0, 0.7, 1.0), rng.choice(("stone", "stone_dark")), rng)
rim_ob = rim.object(oak_mat)

# ---------------------------------------------------------------- the floor and the heart (Blender coordinates, z up)
fv, ff = [(0.0, 0.0, 0.025)], []
RINGS = 5
for k in range(1, RINGS + 1):
    r = FLOOR_R * k / RINGS
    for i in range(SEG):
        a = 2 * math.pi * (i + 0.5 * (k % 2)) / SEG
        z = 0.025 + 0.03 * (r / FLOOR_R) ** 2 + (wobble(math.cos(a) * 3, math.sin(a) * 3, 17, 0.012) if k < RINGS else 0)
        fv.append((math.cos(a) * r, math.sin(a) * r, z))
for i in range(SEG):
    ff.append((0, 1 + i, 1 + (i + 1) % SEG))
for k in range(RINGS - 1):
    for i in range(SEG):
        j = (i + 1) % SEG
        a, b, c, d = 1 + k * SEG + i, 1 + k * SEG + j, 1 + (k + 1) * SEG + j, 1 + (k + 1) * SEG + i
        ff += [(a, b, c), (a, c, d)]
me = bpy.data.meshes.new("crater_floor")
me.from_pydata(fv, [], ff)
floor = bpy.data.objects.new("crater_floor", me)
scene.collection.objects.link(floor)

heart = lumpy("crater_heart", 3, 0.44, 0.14, 4, squash=(1.0, 0.9, 0.6), chips=4)
heart.location = (0.05, -0.04, 0.08)              # half buried: its middle sits just on the floor

debris = []
for i in range(DEBRIS):
    size = rng.uniform(0.13, 0.27)
    d = lumpy(f"debris_{i + 1}", 2, size, 0.25, 40 + i, squash=(1.2, 1.0, 0.7), chips=3)
    a = 2 * math.pi * i / DEBRIS + rng.uniform(-0.4, 0.4)
    r = rng.uniform(1.7, 2.6)
    d.location = (math.cos(a) * r, math.sin(a) * r, size * 0.55)
    d.rotation_euler = (rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), rng.uniform(0, math.pi))
    debris.append(d)

for ob in [floor, heart] + debris:
    for p in ob.data.polygons:
        p.use_smooth = False

# One picture for the seven burning parts: the floor and the heart side by side at the bottom, the five chunks above.
# The floor is cooling ground: thin cracks. The heart is the meteor's core: wide hot cracks. The chunks: cooler crust.
lava = [floor, heart] + debris
CELLS = [(0.0, 0.0, 0.5), (0.5, 0.0, 0.5)] + [(0.25 * (k % 4), 0.5 + 0.25 * (k // 4), 0.25) for k in range(DEBRIS)]
GROUPS = ((("crater_floor",), 0.025, 0.3), (("crater_heart",), 0.12, 0.85), (tuple(d.name for d in debris), 0.045, 0.5))
lava_material("meteor_impact", lava, CELLS, GROUPS, HERE, crack_scale=4.0)


# ---------------------------------------------------------------- the scorch picture
def scorch_picture(path, size=512):
    """Burnt ground, seen from above: alpha 1 in the middle, a ragged edge pushed out in rays, soot specks beyond it."""
    px = np.zeros((size, size, 4), dtype=np.float32)
    char, edge_col, ash = np.array((0.03, 0.025, 0.02)), np.array((0.17, 0.095, 0.05)), np.array((0.24, 0.22, 0.2))
    for y in range(size):
        v = (y + 0.5) / size * 2 - 1
        for x in range(size):
            u = (x + 0.5) / size * 2 - 1
            r = math.hypot(u, v)
            if r > 1.0:
                continue
            a = math.atan2(v, u)
            ray = max(0.0, noise.noise(Vector((math.cos(a) * 7.0, math.sin(a) * 7.0, 7.0))))
            edge = 0.66 + 0.06 * noise.noise(Vector((u * 3.5, v * 3.5, 1.0))) + 0.3 * ray ** 1.2
            alpha = min(1.0, max(0.0, (edge - r) / 0.07))
            if alpha < 0.05 and r < edge + 0.18 and noise.noise(Vector((u * 22, v * 22, 3.0))) > 0.5:
                alpha = 0.55                                     # soot specks beyond the edge
            t = min(1.0, r / max(edge, 0.01))
            col = char * (1 - t) + edge_col * t
            ash_k = max(0.0, 1 - abs(r - 0.16) / 0.1) * (0.5 + 0.5 * noise.noise(Vector((u * 9, v * 9, 5.0))))
            col = col * (1 - ash_k) + ash * ash_k
            col = col * (0.85 + 0.3 * (0.5 + 0.5 * noise.noise(Vector((u * 8, v * 8, 2.0)))))
            px[y, x] = (*col, alpha)
    img = bpy.data.images.new("meteor_scorch", size, size, alpha=True)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    img.filepath = path
    return img


scorch_img = scorch_picture(os.path.join(HERE, "meteor_scorch.png"))

# For the pictures only: a ground, and the scorch laid on it 6 m wide (not exported).
g = 9.0
ground = bpy.data.objects.new("ground", bpy.data.meshes.new("ground"))
ground.data.from_pydata([(-g, -g, -0.002), (g, -g, -0.002), (g, g, -0.002), (-g, g, -0.002)], [], [(0, 1, 2, 3)])
gm = bpy.data.materials.new("ground")
gm.use_nodes = True
next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.2, 0.3, 0.1, 1)
ground.data.materials.append(gm)
scene.collection.objects.link(ground)
bpy.ops.mesh.primitive_plane_add(size=2 * BLAST, location=(0, 0, 0.004))
scorch = bpy.context.active_object
scorch.name = "scorch"
sm = bpy.data.materials.new("scorch")
sm.use_nodes = True
sb = next(n for n in sm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
st = sm.node_tree.nodes.new("ShaderNodeTexImage")
st.image = scorch_img
sm.node_tree.links.new(st.outputs["Color"], sb.inputs["Base Color"])
sm.node_tree.links.new(st.outputs["Alpha"], sb.inputs["Alpha"])
for attr, val in (("blend_method", "BLEND"), ("surface_render_method", "BLENDED")):
    try:
        setattr(sm, attr, val)
    except (AttributeError, TypeError):
        pass
scorch.data.materials.append(sm)

crater = [rim_ob, floor, heart]
for group in (crater, debris):
    tris = {p.name: sum(len(f.vertices) - 2 for f in p.data.polygons) for p in group}
    print("triangles", tris, "total", sum(tris.values()))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "impact.blend"))


def export(path, obs):
    for ob in bpy.context.view_layer.objects:
        ob.select_set(ob in obs)
    bpy.ops.export_scene.gltf(filepath=path, use_selection=True, export_yup=True, export_apply=True,
                              export_materials="EXPORT", export_image_format="AUTO")
    print("exported", path)


if "--no-export" not in args:
    export(os.path.join(GAME, "meteor_crater.glb"), crater)
    export(os.path.join(GAME, "meteor_debris.glb"), debris)
    shutil.copyfile(os.path.join(HERE, "meteor_scorch.png"), os.path.join(GAME, "meteor_scorch.png"))
    print("copied", os.path.join(GAME, "meteor_scorch.png"))
