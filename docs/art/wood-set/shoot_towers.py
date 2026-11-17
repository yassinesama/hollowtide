# Pictures of the rebuilt towers at the game camera's pitch (50 degrees down): each alone at rest and firing, the four
# side by side (arrow, volley, ballista, catapult), and the volley beside the catapult. Run in Blender after
# build_wood_set.py, build_towers.py (built) and docs/art/ballista/stage.py, all in the same globals.
import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-towers/"
os.makedirs(PICS, exist_ok=True)
BALLISTA = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Feel/ballista/ballista_mast.glb"
SHOTS = bpy.data.collections.get("shots") or bpy.data.collections.new("shots")
if SHOTS.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(SHOTS)
MODELS = {A: (A_PIVOTS, A_CHILDREN), V: (volley_pivots(), V2_CHILDREN), C: (C_PIVOTS, C_CHILDREN)}
AIM = {A: {A + "_bow": [("ry", 35.0)]},
       V: {V + "_swivel": [("ry", 160.0)]},
       C: {C + "_turn": [("ry", 200.0)]}}


def roots(prefix):
    return [o for o in bpy.data.objects if o.name.startswith(prefix) and o.parent is None]


def show_only(prefixes):
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            o.hide_render = not any(o.name.startswith(p) for p in prefixes)


def clear_shots():
    for o in list(SHOTS.objects):
        bpy.data.objects.remove(o)


def rock(at, r=0.15):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
    me = bpy.data.meshes.new("shot_rock")
    bm.to_mesh(me)
    bm.free()
    m = bpy.data.materials.get("shot_rock") or bpy.data.materials.new("shot_rock")
    m.diffuse_color = (0.55, 0.56, 0.58, 1)
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.55, 0.56, 0.58, 1)
    me.materials.append(m)
    o = bpy.data.objects.new("shot_rock", me)
    SHOTS.objects.link(o)
    o.location = at


def arrow_at(tip, d):
    src = bpy.data.objects.get("volley_arrow")
    if src is None:
        return
    o = bpy.data.objects.new("shot_arrow", src.data)
    SHOTS.objects.link(o)
    o.matrix_world = Matrix.Translation(tip) @ Vector((0.0, -1.0, 0.0)).rotation_difference(d).to_matrix().to_4x4()


def place(name, x):
    """Puts a model's roots at Blender x (all built at the origin), keeping their own height and depth."""
    piv, ch = MODELS[name]
    for o in roots(name):
        base = Vector(game_to_blender(piv[o.name])) if o.name in piv else Vector((0, 0, 0))
        o.location = base + Vector((x, 0.0, 0.0))
    bpy.context.view_layer.update()


def pose_at(name, moves, x=0.0):
    """Poses a model and stands it at Blender x: the parts with a pivot go back to it, the rest (the frame) to 0."""
    piv, ch = MODELS[name]
    pose(piv, ch, moves)
    for o in roots(name):
        if o.name not in piv:
            o.location = (0.0, 0.0, 0.0)
        o.location.x += x
    bpy.context.view_layer.update()


def firing(name):
    if name == A:
        return {**AIM[A], **bow_draw(0.22)}
    if name == V:
        return {**AIM[V], V + "_strings_drawn": [("hide",)], V + "_arrows": [("hide",)], V + "_release": [("rx", 14.0)]}
    return {**AIM[C], C + "_arm": [("rx", 78.0)], C + "_stone": [("hide",)]}


def resting(name):
    if name == V:
        return {**AIM[V], V + "_strings_loose": [("hide",)]}
    return dict(AIM[name])


def alone():
    for name, (far, high) in {A: (6.0, 1.4), V: (6.5, 1.5), C: (9.0, 1.4)}.items():
        show_only([name, "shot_"])
        clear_shots()
        pose_at(name, resting(name))
        aim_camera((0.0, 0.0, high), far, 50.0, 15.0)
        shoot(PICS + name + "_1_rest.png")
        pose_at(name, firing(name))
        if name == C:           # the rock leaving the cup at the top of the throw
            cup = bpy.data.objects[C + "_arm"].matrix_world @ Vector(game_to_blender((0.0, 0.25, -C_ARM_LONG - 0.03)))
            rock(cup + Vector((0.0, 0.0, 0.6)) + (cup - bpy.data.objects[C + "_arm"].matrix_world.translation).normalized() * 0.5)
        if name == V:           # the twelve arrows just leaving the rack
            rack = bpy.data.objects[V + "_rack"]
            d = (rack.matrix_world.to_3x3() @ Vector(game_to_blender((0.0, -math.sin(math.radians(V_TILT)), math.cos(math.radians(V_TILT)))))).normalized()
            for y in V_ROWS:
                for x in V_COLS:
                    p = tipped((x, y, V_NOCK_Z + V_ARROW + 0.9))
                    arrow_at(rack.matrix_world @ Vector(game_to_blender(p)), d)
        shoot(PICS + name + "_2_firing.png")
        clear_shots()
        pose_at(name, resting(name))


def import_ballista():
    if bpy.data.objects.get("ref_ballista_mast_frame"):
        return
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=BALLISTA)
    for o in set(bpy.data.objects) - before:
        o.name = "ref_" + o.name
    sw, cr = bpy.data.objects["ref_ballista_mast_swivel"], bpy.data.objects["ref_ballista_mast_cradle"]
    sw.rotation_mode = cr.rotation_mode = "QUATERNION"
    sw.rotation_quaternion = game_matrix([("ry", 35.0)]).to_quaternion()
    cr.rotation_quaternion = game_matrix([("rx", -35.0)]).to_quaternion()


def lineup():
    import_ballista()
    xs = {A: 5.2, V: 2.3, "ref_ballista_mast": -0.8, C: -4.6}     # Blender +x is screen left from the south
    for name in (A, V, C):
        pose_at(name, resting(name), xs[name])
    for o in roots("ref_ballista_mast"):
        o.location.x = xs["ref_ballista_mast"]
    show_only([A, V, C, "ref_ballista_mast"])
    aim_camera((0.3, 0.0, 1.3), 17.0, 50.0, 0.0, lens=40)
    shoot(PICS + "four_arrow_volley_ballista_catapult.png")
    pose_at(V, resting(V), 1.9)
    pose_at(C, resting(C), -2.1)
    show_only([V, C])
    aim_camera((0.0, 0.0, 1.3), 11.0, 50.0, 0.0, lens=40)
    shoot(PICS + "volley_beside_catapult.png")
    for name in (A, V, C):
        pose_at(name, resting(name))
