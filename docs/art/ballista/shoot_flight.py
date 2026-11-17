# The piercing shot as a storyboard, four frames at the game camera's pitch: leaving the bow, through bat 1, through bat 3,
# stuck in the ground. Stand-in bats (the game's bat is a baked skeleton). Run in Blender after build_ballista.py and
# stage.py. Nothing here is exported; the numbers in FLIGHT are the proposal for world and feel.
import math
import os
import random
import bpy
from mathutils import Vector, Matrix, Euler

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-ballista/"
os.makedirs(PICS, exist_ok=True)

FLIGHT = {
    "speed": 30.0,          # metres a second leaving the bow
    "drop": 3.0,            # metres a second squared pulling it down: a slight arc over 20 m
    "slow_per_body": 0.85,  # speed kept after each body
    "push": 0.45,           # metres a pierced body is shoved along the bolt's line, over 0.12 s
    "chips": 7,             # wood splinters per pierce, 0.25 s
    "most_pierced": 5,
    "stuck": 1.0,           # seconds stuck in the ground or the last body, then it sinks 0.3 m over 0.4 s
}

AIM_YAW, AIM_PITCH = -90.0, -24.0     # swivel and cradle: fire toward Blender +x (screen right), 24 degrees up
BATS_AT = [3.2, 4.6, 6.0, 7.4, 8.8]   # metres along the path from the nock
rng = random.Random(7)


def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = 0.9
    return m


BAT = mat("bat_standin", (0.28, 0.2, 0.38))
CHIP = mat("chip", (0.93, 0.78, 0.5))
DUST = mat("dust", (0.85, 0.8, 0.7))
DIRT = mat("dirt", (0.4, 0.3, 0.2))
TEMP = bpy.data.collections.get("flight") or bpy.data.collections.new("flight")
if TEMP.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(TEMP)


def clear():
    for o in list(TEMP.objects):
        bpy.data.objects.remove(o)


def obj(name, mesh_fn, material, at, rot=(0, 0, 0), scale=(1, 1, 1)):
    import bmesh
    bm = bmesh.new()
    mesh_fn(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    o = bpy.data.objects.new(name, me)
    TEMP.objects.link(o)
    o.location, o.rotation_euler, o.scale = at, Euler(rot), scale
    return o


def bat(at, yaw=0.0, fall=0.0):
    import bmesh
    def body(bm):
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.16, matrix=Matrix.Diagonal((1.0, 0.8, 1.2, 1)))
        for s in (-1, 1):   # wings: two flat triangles
            v = [bm.verts.new(p) for p in ((s * 0.1, 0, 0.08), (s * 0.62, 0.05, 0.22), (s * 0.5, 0, -0.12))]
            bm.faces.new(v if s > 0 else list(reversed(v)))
            v = [bm.verts.new(p) for p in ((s * 0.1, 0, 0.08), (s * 0.5, 0, -0.12), (s * 0.12, 0, -0.1))]
            bm.faces.new(v if s > 0 else list(reversed(v)))
            bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.04, radius2=0.0, depth=0.12,
                                  matrix=Matrix.Translation((s * 0.07, 0, 0.24)))
    return obj("bat", body, BAT, at, rot=(fall, 0, yaw))


def path(s, speed_left=1.0):
    """Point and direction on the bolt's arc, s metres from the nock."""
    nock = bpy.data.objects[NAME + "_nock"].matrix_world.translation.copy()
    cr = bpy.data.objects[NAME + "_cradle"].matrix_world.to_3x3().normalized()
    d0 = cr @ Vector((0.0, -1.0, 0.0))
    t = s / FLIGHT["speed"]
    p = nock + d0 * s + Vector((0, 0, -0.5 * FLIGHT["drop"] * t * t))
    d = (d0 * FLIGHT["speed"] + Vector((0, 0, -FLIGHT["drop"] * t))).normalized()
    return p, d


def put_bolt(tip, d):
    fb = bpy.data.objects["ballista_bolt"]
    rot = Vector((0.0, -1.0, 0.0)).rotation_difference(d).to_matrix().to_4x4()
    fb.matrix_world = Matrix.Translation(tip) @ rot
    fb.hide_render = False


def chips(at, d, n=7, spread=0.35):
    import bmesh
    for i in range(n):
        off = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.5, 1))).normalized() * rng.uniform(0.1, spread)
        off += d * rng.uniform(0.05, 0.35)
        obj("chip", lambda bm: bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((0.025, 0.025, 0.11, 1))), CHIP, at + off,
            rot=(rng.uniform(0, 3), rng.uniform(0, 3), rng.uniform(0, 3)))
    for i in range(3):
        r = rng.uniform(0.08, 0.15)
        obj("dust", lambda bm, r=r: bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r), DUST,
            at + Vector((rng.uniform(-0.15, 0.15), rng.uniform(-0.15, 0.15), rng.uniform(-0.1, 0.15))))


def frame(name, bolt_s, pierced_upto):
    """bolt_s: tip distance along the path (None for stuck). pierced_upto: bats already gone through (falling)."""
    clear()
    pose({NAME + "_swivel": [("ry", AIM_YAW)], NAME + "_cradle": [("rx", AIM_PITCH)], NAME + "_bolt": [("hide",)]})
    for i, s in enumerate(BATS_AT):
        p, d = path(s)
        if i < pierced_upto:                          # through already: shoved along the line and dropping
            drop = 0.6 + 0.9 * (pierced_upto - i - 1)
            bat(p + d * FLIGHT["push"] + Vector((0, 0, -drop)), yaw=0.4 * i, fall=1.2 + 0.4 * i)
        elif bolt_s is not None and i == pierced_upto and bolt_s >= s - 0.2:   # being pierced now
            bat(p + d * FLIGHT["push"] * 0.5, yaw=0.2, fall=0.5)
            chips(p, d, FLIGHT["chips"])
        else:
            bat(p + Vector((0, 0, 0.12 * math.sin(i * 2.1))), yaw=0.3 * math.sin(i))
    if bolt_s is not None:
        tip, d = path(bolt_s)
        put_bolt(tip, d)
    shoot(PICS + name + ".png")


def stuck_frame(name):
    clear()
    pose({NAME + "_swivel": [("ry", AIM_YAW)], NAME + "_cradle": [("rx", AIM_PITCH)], NAME + "_bolt": [("hide",)]})
    for i, s in enumerate(BATS_AT):                   # all five down on the ground under where they were hit
        p, d = path(s)
        bat(Vector((p.x + FLIGHT["push"], p.y + 0.3 * math.sin(i * 1.7), 0.05)), yaw=1.1 * i, fall=1.57)
    p, d = path(BATS_AT[-1] + 1.2)
    ground = Vector((p.x + 0.8, p.y, 0.0))
    d = Vector((0.75, 0.0, -0.66)).normalized()      # it came down steeply, buried 0.3 m
    put_bolt(ground + d * 0.3, d)
    import bmesh
    obj("dirt", lambda bm: bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.22), DIRT, ground, scale=(1.2, 1.0, 0.25))
    shoot(PICS + name + ".png")


def storyboard():
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            o.hide_render = not (o.name.startswith(NAME) or o.name == "ballista_bolt")
    pose({NAME + "_swivel": [("ry", AIM_YAW)], NAME + "_cradle": [("rx", AIM_PITCH)]})
    mid, _ = path(BATS_AT[1])
    aim_camera((mid.x + 0.6, mid.y, 2.8), 11.5, 50.0, 0.0, lens=40)
    frame("flight_1_leaving", 2.3, 0)
    frame("flight_2_through_bat_1", BATS_AT[0] + 0.5, 0)
    frame("flight_3_through_bat_3", BATS_AT[2] + 0.5, 2)
    stuck_frame("flight_4_stuck")
    clear()
    bpy.data.objects["ballista_bolt"].hide_render = True
