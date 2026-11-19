# Pictures of the walls (feel, 18 Nov) from the game camera, one per kind (palisade, plank, stone). Each shows the same
# little wall line four times: fresh (the gate open), hurt, burning, ruined. A line: an end post, two pieces, the 3 m gate,
# two pieces, a corner post, three pieces going north, an end post. Run after build_walls.py (same globals).
import math
import os
import subprocess

import bpy
from mathutils import Matrix, Vector

exec(open(W + "ballista/stage.py").read(), globals())
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
os.makedirs(WPICS, exist_ok=True)

KINDS = {"palisade": ("palisade", "palisade_post", "gate", True), "plank": ("wall_plank", "wall_plank_post", "gate_plank", True),
         "stone": ("wall_stone", "wall_stone_post", "gate_stone", False),
         "reinforced": ("wall_reinforced", "wall_reinforced_post", "gate_reinforced", False)}
CELLS = ("fresh", "hurt", "burning", "ruined")
CELL_W = 9.5


def fire_material():
    m = bpy.data.materials.get("shot_fire") or bpy.data.materials.new("shot_fire")
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.95, 0.4, 0.06, 1)
    b.inputs["Emission Color"].default_value = (1.0, 0.5, 0.1, 1)
    b.inputs["Emission Strength"].default_value = 2.5
    return m


def copy(ob, gx, gz, deg, tag):
    """A linked copy of a posed part, turned deg about game y and moved to game (gx, 0, gz)."""
    c = bpy.data.objects.new("pic_%s_%s" % (tag, ob.name), ob.data)
    sc.collection.objects.link(c)
    c.matrix_world = Matrix.Translation(Vector(game_to_blender((gx, 0.0, gz)))) @ Matrix.Rotation(math.radians(-deg), 4, "Z") @ ob.matrix_world
    return c


def fire(gx, gz, k):
    import bmesh
    for j, (dx, h) in enumerate(((-0.25, 0.7), (0.2, 0.55))):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.16, radius2=0.0, depth=1.0)
        me = bpy.data.meshes.new("pic_fire")
        bm.to_mesh(me)
        bm.free()
        me.materials.append(fire_material())
        o = bpy.data.objects.new("pic_fire_%d_%d" % (k, j), me)
        sc.collection.objects.link(o)
        o.location = Vector(game_to_blender((gx + dx, 0.6 + h / 2, gz)))
        o.scale = (1.0, 1.0, h)


def shoot_kind(kind):
    seg_file, post_file, gate_file, burns = KINDS[kind]
    for o in list(bpy.data.objects):
        if o.type in ("MESH", "EMPTY") and o.name not in ("ground",):
            bpy.data.objects.remove(o)
    built = {}
    for f in (seg_file, post_file, gate_file):
        shapes, piv = build_file(f)
        built[f] = (assemble(shapes, bpy.data.materials["oak"], piv, {}), piv)
    for obs, _ in built.values():
        for o in obs:
            o.hide_render = True
    parts = {o.name: o for obs, _ in built.values() for o in obs}
    gpiv = built[gate_file][1]
    k = 0
    for c, cell in enumerate(CELLS):
        ox = (c - 1.5) * CELL_W - 3.5
        # the gate: open in the fresh line, shut otherwise, fallen when ruined
        pose(gpiv, {}, {gate_file + "_door_a": [("ry", 90.0)], gate_file + "_door_b": [("ry", -90.0)], gate_file + "_bar": [("rx", -80.0)]}
             if cell == "fresh" else {})
        for o in parts.values():
            o.hide_render = True                       # pose shows them again; only the copies are in the picture
        hs = "_hurt" if cell == "hurt" else ""
        gparts = [gate_file + "_ruin"] if cell == "ruined" else [gate_file + "_frame" + hs, gate_file + "_door_a" + hs, gate_file + "_door_b" + hs, gate_file + "_bar"]
        for n in gparts:
            copy(parts[n], ox + 3.5, 0.0, 90.0, "%s%d" % (cell, c))
        pieces = [(ox + 0.5, 0.0, 90.0), (ox + 1.5, 0.0, 90.0), (ox + 5.5, 0.0, 90.0), (ox + 6.5, 0.0, 90.0),
                  (ox + 7.0, 0.5, 0.0), (ox + 7.0, 1.5, 0.0), (ox + 7.0, 2.5, 0.0)]
        for i, (x, z, deg) in enumerate(pieces):
            if cell == "fresh":
                st = "fresh"
            elif cell == "hurt":
                st = ("hurt", "broken", "fresh", "hurt", "broken", "fresh", "hurt")[i]
            elif cell == "burning":
                st = ("charred" if burns else ("hurt", "fresh")[i % 2])
            else:
                st = "ruin"
            copy(parts["%s_%s" % (seg_file, st)], x, z, deg, "%s%d_%d" % (cell, c, i))
            if cell == "burning" and burns and i % 2 == 0:
                k += 1
                fire(x, z, k)
        if cell != "ruined":
            for x, z in ((ox, 0.0), (ox + 7.0, 0.0), (ox + 7.0, 3.0)):
                copy(parts[post_file], x, z, 0.0, "%s%d_p%d" % (cell, c, int(x * 10 + z)))
    sc.render.resolution_x, sc.render.resolution_y = 2400, 820
    cam = sc.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    dist = 19.0
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    target = Vector(game_to_blender((0.0, 0.5, 1.6)))
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    pic = WPICS + "walls_%s.png" % kind
    sc.render.filepath = pic
    bpy.ops.render.render(write_still=True)
    from bpy_extras.object_utils import world_to_camera_view
    labels = []
    for c, cell in enumerate(CELLS):
        v = world_to_camera_view(sc, cam, Vector(game_to_blender(((c - 1.5) * CELL_W, 0.5, 1.5))))
        labels.append("%s %s@%d" % (kind, cell + (" (gate open)" if cell == "fresh" else ""), int(v.x * sc.render.resolution_x)))
    subprocess.run(["python3", W + "wood-set/label_picture.py", pic, pic, "22"] + labels)
    print("wrote", pic)


def shoot_row(order=("palisade", "plank", "stone", "reinforced"), dist=22.0, name="walls_four.png", height=900):
    """The walls side by side, each a short line with its gate: fresh in front, hurt behind (gates' hurt look)."""
    for o in list(bpy.data.objects):
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            bpy.data.objects.remove(o)
    span = 8.5
    for c, kind in enumerate(order):
        seg_file, post_file, gate_file, _ = KINDS[kind]
        built = {}
        for f in (seg_file, post_file, gate_file):
            shapes, piv = build_file(f)
            built[f] = (assemble(shapes, bpy.data.materials["oak"], piv, {}), piv)
        parts = {o.name: o for obs, _ in built.values() for o in obs}
        pose(built[gate_file][1], {}, {})
        for o in parts.values():
            o.hide_render = True
        ox = (c - (len(order) - 1) / 2) * span - 3.5
        for row, (rz, st, hs) in enumerate(((0.0, "fresh", ""), (3.2, "hurt", "_hurt"))):
            for n in (gate_file + "_frame" + hs, gate_file + "_door_a" + hs, gate_file + "_door_b" + hs, gate_file + "_bar"):
                copy(parts[n], ox + 3.5, rz, 90.0, "row%d%d" % (c, row))
            for i, x in enumerate((0.5, 1.5, 5.5, 6.5)):
                piece = st if st == "fresh" else ("hurt", "broken", "hurt", "fresh")[i]
                copy(parts["%s_%s" % (seg_file, piece)], ox + x, rz, 90.0, "row%d%d_%d" % (c, row, i))
            for x in (0.0, 7.0):
                copy(parts[post_file], ox + x, rz, 0.0, "row%d%d_p%d" % (c, row, int(x)))
        for o in parts.values():
            o.name = "done_%d_%s" % (c, o.name)
            if o.data is not None:
                o.data.name = "done_%d_%s" % (c, o.data.name)
    sc.render.resolution_x, sc.render.resolution_y = 2400, height
    cam = sc.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    target = Vector(game_to_blender((0.0, 0.5, 1.6)))
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    pic = WPICS + name
    sc.render.filepath = pic
    bpy.ops.render.render(write_still=True)
    from bpy_extras.object_utils import world_to_camera_view
    labels = []
    for c, kind in enumerate(order):
        v = world_to_camera_view(sc, cam, Vector(game_to_blender(((c - (len(order) - 1) / 2) * span, 0.5, 0.0))))
        labels.append("%s@%d" % (kind, int(v.x * sc.render.resolution_x)))
    subprocess.run(["python3", W + "wood-set/label_picture.py", pic, pic, "24"] + labels)
    print("wrote", pic)


for kind in [k for k in os.environ.get("WALL_KINDS", "palisade,plank,stone,reinforced").split(",") if k]:
    shoot_kind(kind)
if os.environ.get("WALL_ROW", "1") == "1":
    shoot_row()
if os.environ.get("WALL_PAIR"):
    shoot_row(("stone", "reinforced"), dist=11.0, name="walls_stone_ironbound.png", height=1100)   # close up, side by side
