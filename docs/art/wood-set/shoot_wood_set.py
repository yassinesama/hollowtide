# Pictures of the wood set at the game camera's pitch (50 degrees down). Run in Blender after build_wood_set.py (built,
# not exported is fine) and docs/art/ballista/stage.py, all exec'd into the same globals.
import math
import os
import bpy
from mathutils import Vector, Matrix

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-wood-set/"
os.makedirs(PICS, exist_ok=True)
REF = {"arrow_tower": "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/arrow-tower/arrow_tower.glb",
       "ballista_mast": "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Feel/ballista/ballista_mast.glb"}
TEMP = bpy.data.collections.get("shots") or bpy.data.collections.new("shots")
if TEMP.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(TEMP)
V_AIM = 160.0            # the volley tower turned to face the camera a little
G, SPEED = 9.8, 9.0     # the volley's flight in the storyboard


def roots(prefix):
    return [o for o in bpy.data.objects if o.name.startswith(prefix) and o.parent is None]


def show_only(prefixes):
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            o.hide_render = not any(o.name.startswith(p) for p in prefixes)


def place(prefix, x, y=0.0):
    for o in roots(prefix):
        o.location.x, o.location.y = x, y   # every root of a model sits at its own pivot: shift by the model's origin
    bpy.context.view_layer.update()


def shift(prefix, dx, dy=0.0):
    for o in roots(prefix):
        o.location.x += dx
        o.location.y += dy
    bpy.context.view_layer.update()


def import_refs():
    for name, path in REF.items():
        if any(o.name.startswith("ref_" + name) for o in bpy.data.objects):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        for o in set(bpy.data.objects) - before:
            o.name = "ref_" + o.name


def clear_temp():
    for o in list(TEMP.objects):
        bpy.data.objects.remove(o)


def arrow_copy(tip, d):
    src = bpy.data.objects["volley_arrow"]
    o = bpy.data.objects.new("shot_arrow", src.data)
    TEMP.objects.link(o)
    o.matrix_world = Matrix.Translation(tip) @ Vector((0.0, -1.0, 0.0)).rotation_difference(d).to_matrix().to_4x4()


def volley_poses():
    show_only([V])
    loaded = {V + "_swivel": [("ry", V_AIM)], V + "_strings_loose": [("hide",)]}
    loosed = {V + "_swivel": [("ry", V_AIM)], V + "_strings_drawn": [("hide",)], V + "_arrows": [("hide",)]}
    aim_camera((0.0, 0.0, 1.3), 6.5, 50.0, 15.0)
    pose(V_PIVOTS, V_CHILDREN, loaded)
    shoot(PICS + "volley_1_loaded.png")
    pose(V_PIVOTS, V_CHILDREN, loosed)
    shoot(PICS + "volley_2_loosed.png")
    pose(V_PIVOTS, V_CHILDREN, loaded)


def trio():
    import_refs()
    show_only([V, "ref_arrow_tower", "ref_ballista_mast"])
    shift("ref_arrow_tower", 2.6 - roots("ref_arrow_tower")[0].location.x)
    shift("ref_ballista_mast", -2.6 - roots("ref_ballista_mast")[0].location.x)
    sw = bpy.data.objects.get("ref_ballista_mast_swivel")
    cr = bpy.data.objects.get("ref_ballista_mast_cradle")
    if sw and cr:
        sw.rotation_mode = cr.rotation_mode = "QUATERNION"
        sw.rotation_quaternion = game_matrix([("ry", 35.0)]).to_quaternion()
        cr.rotation_quaternion = game_matrix([("rx", -35.0)]).to_quaternion()
    pose(V_PIVOTS, V_CHILDREN, {V + "_swivel": [("ry", V_AIM)], V + "_strings_loose": [("hide",)]})
    aim_camera((0.0, 0.0, 1.4), 13.0, 50.0, 0.0)
    shoot(PICS + "volley_3_beside_arrow_tower_and_ballista.png")
    show_only([V])


def lever_poses():
    show_only([L])
    up = {L + "_flag_down": [("hide",)]}
    ang, sy = lever_rope_down()
    down = {L + "_arm": [("rx", L_DOWN)], L + "_flag_up": [("hide",)], L + "_rope": [("rx", ang), ("sy", sy)]}
    centre = Vector(game_to_blender((0.0, 1.0, 0.0))) + roots(L + "_frame")[0].location
    aim_camera(tuple(centre), 4.2, 50.0, 40.0)
    pose(L_PIVOTS, L_CHILDREN, up)
    shoot(PICS + "lever_1_up.png")
    pose(L_PIVOTS, L_CHILDREN, down)
    shoot(PICS + "lever_2_down.png")
    pose(L_PIVOTS, L_CHILDREN, up)


def switch_poses(n="belt_switch_right", side=1):
    show_only([n])
    _, _, piv, ch = switch_parts(side)
    centre = roots(n + "_frame")[0].location.copy()
    aim_camera((centre.x, centre.y, 0.3), 3.2, 50.0, 0.0)
    pose(piv, ch, {})
    shoot(PICS + n + "_1_ahead.png")
    pose(piv, ch, {n + "_blade": [("ry", -side * SWITCH_SIDE_DEG)]})
    shoot(PICS + n + "_2_side.png")
    pose(piv, ch, {})


def volley_storyboard():
    """Loaded, loosing, rising, landing in a ring. The arrows come from each rack arrow's place and line."""
    show_only([V, "shot_arrow"])
    pose(V_PIVOTS, V_CHILDREN, {V + "_swivel": [("ry", -90.0)], V + "_strings_loose": [("hide",)]})   # firing to screen right
    rack = bpy.data.objects[V + "_rack"]
    starts = []
    for y in V_ROWS:
        for x in V_COLS:
            p = Vector((x, y + 0.012, V_BOW_FRONT - V_BOW_ARC * (1 - math.cos(V_BOW_SPREAD)) - V_DRAW + V_ARROW))
            a = math.radians(V_TILT)
            c, s = math.cos(a), math.sin(a)
            p = Vector((p.x, p.y * c - p.z * s, p.y * s + p.z * c))      # build_oak's tip()
            starts.append(rack.matrix_world @ Vector(game_to_blender(p)))
    d0 = (rack.matrix_world.to_3x3() @ Vector(game_to_blender((0.0, -math.sin(math.radians(V_TILT)), math.cos(math.radians(V_TILT)))))).normalized()
    t_land = (d0.z * SPEED + math.sqrt((d0.z * SPEED) ** 2 + 2 * G * 1.9)) / G
    centre = starts[5] + d0 * SPEED * t_land
    centre.z = 0.0
    ring = [centre + Vector((1.5 * math.cos(2 * math.pi * k / 12), 1.5 * math.sin(2 * math.pi * k / 12), 0.0)) for k in range(12)]

    def at(k, f):
        """Arrow k at share f of its flight: its own start bending toward its own spot in the ring."""
        t = f * t_land
        p0 = starts[k]
        horiz = (ring[k] - Vector((p0.x, p0.y, 0.0))) / t_land
        v = Vector((horiz.x, horiz.y, d0.z * SPEED))
        p = p0 + v * t + Vector((0, 0, -0.5 * G * t * t))
        vel = Vector((v.x, v.y, v.z - G * t)).normalized()
        return p, vel

    mid = starts[5].lerp(centre, 0.5)
    bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1000, 700
    aim_camera((mid.x, mid.y, 1.4), 12.0, 50.0, 0.0, lens=22)
    clear_temp()
    shoot(PICS + "volley_strip_1_loaded.png")
    pose(V_PIVOTS, V_CHILDREN, {V + "_swivel": [("ry", -90.0)], V + "_strings_drawn": [("hide",)], V + "_arrows": [("hide",)]})
    for k in range(12):
        arrow_copy(*at(k, 0.06))
    shoot(PICS + "volley_strip_2_loosing.png")
    clear_temp()
    for k in range(12):
        arrow_copy(*at(k, 0.42))
    shoot(PICS + "volley_strip_3_rising.png")
    clear_temp()
    for k in range(12):
        p, vel = at(k, 1.0)
        arrow_copy(Vector((p.x, p.y, 0.0)) + vel * 0.18, vel)        # stuck: 0.18 m into the ground
    shoot(PICS + "volley_strip_4_landed.png")
    clear_temp()
    pose(V_PIVOTS, V_CHILDREN, {})
