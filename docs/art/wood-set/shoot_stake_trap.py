# Pictures of the stake trap at the game camera's pitch (50 degrees down): fresh four wide, then one module each half used,
# burning (fire stand-ins, the real fire is feel's effect), burnt, and pushed back half a metre with its drag marks.
# Run in Blender after build_wood_set.py, build_stake_trap.py (NO_BUILD) and docs/art/ballista/stage.py, same globals.
import math
import os
import bpy
import bmesh
from mathutils import Vector

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-stake-trap/"
SHOTS = bpy.data.collections.get("shots") or bpy.data.collections.new("shots")
if SHOTS.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(SHOTS)


def flat_material(name, rgb, glow=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    if glow:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = glow
    return m


def prop(name, mesh_fn, at, scale, mat):
    bm = bmesh.new()
    mesh_fn(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    SHOTS.objects.link(o)
    o.location, o.scale = at, scale
    return o


def clear_shots():
    for o in list(SHOTS.objects):
        bpy.data.objects.remove(o)


def show_trap():
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            o.hide_render = not (o.name.startswith(T) or o.name.startswith("shot_"))


def neighbours(dx_list):
    """Linked copies of the visible trap meshes, shifted along game x, to show modules joining."""
    for o in bpy.data.objects:
        if o.name.startswith(T) and o.type == "MESH" and not o.hide_render:
            for dx in dx_list:
                c = bpy.data.objects.new("shot_" + o.name, o.data)
                SHOTS.objects.link(c)
                c.matrix_world = o.matrix_world.copy()
                c.location.x += -dx                      # game x is Blender -x


def shoot_states():
    os.makedirs(PICS, exist_ok=True)
    show_trap()
    root = bpy.data.objects[T + "_root"]
    shots = []

    clear_shots()
    pose(S_PIVOTS, S_CHILDREN, STATES["fresh"])
    neighbours((-1.5, -0.5, 0.5))
    root.location.x = -1.5                               # the four sit at game x -1.5, -0.5, 0.5, 1.5 with the original at 1.5
    bpy.context.view_layer.update()
    aim_camera((0.0, 0.0, 0.3), 4.6, 50.0, 20.0)
    shoot(PICS + "1_fresh_four_wide.png")
    shots.append(PICS + "1_fresh_four_wide.png")
    root.location.x = 0.0
    clear_shots()

    for name, state, extra in (("2_half_used", "half_used", None), ("3_burning", "fresh", "fire"),
                               ("4_burnt", "burnt", None), ("5_pushed", "fresh", "push")):
        clear_shots()
        pose(S_PIVOTS, S_CHILDREN, STATES[state])
        root.location = (0.0, 0.0, 0.0)
        if extra == "fire":
            fire = flat_material("shot_fire", (0.92, 0.35, 0.05), glow=1.5)
            for k, x in enumerate((-0.35, -0.1, 0.15, 0.38)):
                h = 0.35 + 0.12 * (k % 2)
                prop("shot_fire", lambda bm: bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.12, radius2=0.0, depth=1.0),
                     Vector(game_to_blender((x, 0.3 + h / 2, 0.05))), (1.0, 1.0, h), fire)
        if extra == "push":
            root.location = Vector(game_to_blender((0.0, 0.0, -0.5)))     # slid half a metre back, away from the enemy
            dirt = flat_material("shot_dirt", (0.3, 0.2, 0.11))
            prop("shot_furrow", lambda bm: bmesh.ops.create_cube(bm, size=1.0),          # the scraped ground it left
                 Vector(game_to_blender((0.0, 0.004, 0.075))), (0.98, 0.55, 0.008), dirt)
        bpy.context.view_layer.update()
        aim_camera((0.0, 0.0, 0.3), 2.8, 50.0, 30.0)
        shoot(PICS + name + ".png")
        shots.append(PICS + name + ".png")
    clear_shots()
    root.location = (0.0, 0.0, 0.0)
    pose(S_PIVOTS, S_CHILDREN, STATES["fresh"])
    return shots
