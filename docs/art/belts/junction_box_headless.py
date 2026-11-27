# The junction pieces as a raised box (card FTT-409), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/junction_box_headless.py
# Loads belt_steps.py (the belts, the blocks, the steps' colours and bands; no pictures of its own), then junction_box.py.
# JB_OUT=<folder> writes the game files there: belt_junction and belt_overflow in wood, plank, stone and iron (as
# belt_steps.py names them), belt_gate and belt_filter (wood, as build_belt_blocks.py does). Copy them in with
# unity/tools/with-lock.sh --no-grant cp (belts go to Art/Feel/belts, the gate and the filter to Art/Feel/wood-set).
# Pictures in JB_PICS (default docs/playtest/2026-11-27-junction-box/):
#   <kind>_sides.png   four sides (south, east, north, west; south and north square to the belts) with belts meeting it,
#                      items riding in, under the box and out
#   <kind>_game.png    from the play camera, beside his picture
#   junction_steps.png the junction and the overflow in the four steps
import math
import os
import subprocess

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"
JB_PICS = os.environ.get("JB_PICS") or REPO + "/docs/playtest/2026-11-27-junction-box/"
REFERENCE = W + "reference/his-mine-junction-reference-2026-11-27.png"
ITEMS = REPO + "/unity/Assets/Hollowtide/Art/Models/oak/"
os.environ["STEPS_SHOTS"] = "none"
os.environ.pop("STEPS_EXPORT", None)
exec(open(W + "belts/belt_steps.py").read(), globals())
exec(open(W + "belts/junction_box.py").read(), globals())

# ---------------------------------------------------------------- the game files

if os.environ.get("JB_OUT"):
    out = os.environ["JB_OUT"]
    os.makedirs(out, exist_ok=True)
    tex = next(n for n in bpy.data.materials["oak_tread"].node_tree.nodes if n.type == "TEX_IMAGE")
    wood = tex.image
    for step in ("wood",) + FILE_STEPS:
        if step != "wood":
            tex.image = next(n for n in TREADS[step].node_tree.nodes if n.type == "TEX_IMAGE").image
        suffix = "" if step == "wood" else "_" + step
        for base, build in (("belt_junction", build_junction), ("belt_overflow", build_overflow)):
            name = base + suffix
            obs = make(name, recolour(build(name), step), MAT)
            oak.export(os.path.join(out, name + ".glb"), obs)
            print("EXPORT", name, "tris", tris(obs), "parts", len(obs))
            for o in obs:
                bpy.data.objects.remove(o)
    tex.image = wood
    for kind in (G, F):
        obs, _, _ = build_block(kind, out)
        print("EXPORT", kind, "tris", tris(obs), "parts", len(obs))
        for o in obs:
            bpy.data.objects.remove(o)

# ---------------------------------------------------------------- the pictures

os.makedirs(JB_PICS, exist_ok=True)
for m in bpy.data.materials:
    m.use_backface_culling = True
sc = bpy.context.scene
cam = sc.camera
PITCH_46 = 68.0 - 34.0 * (110.0 - 46.0) / 102.0


def camera(dist, h, pitch, yaw=0.0):
    """Pitch degrees down, from the south turned yaw degrees, a 40 degree tall view, aimed at the tile's middle."""
    p, a = math.radians(pitch), math.radians(yaw)
    d = Vector((math.sin(a) * math.cos(p), math.cos(a) * math.cos(p), math.sin(p)))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    cam.location = Vector((0.0, 0.0, h)) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def place(path, gx, gz, yaw=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    for o in set(bpy.data.objects) - before:
        if o.parent is None:
            o.location += Vector(game_to_blender((gx, TOP, gz)))
            o.rotation_euler.z += math.radians(yaw)


def ends(obs, ending):
    return next(o for o in obs if o.name.endswith(ending))


SCENES = {
    # kind: (builder, keep or hide, what rides: (item, x, z, yaw))
    "junction": (lambda: build_junction("belt_junction"), dict(keep=["_arm_n_in", "_arm_e_in", "_arm_s_out", "_arm_w_out", "_arrow_n_in",
                 "_arrow_e_in", "_arrow_s_out", "_arrow_w_out"]),
                 [("item_wood", 0.0, 1.45, 0.0), ("item_stone", 1.45, 0.0, 90.0), ("item_wood", 0.0, 0.02, 0.0), ("item_stone", -1.5, 0.0, 90.0),
                  ("item_wood", 0.0, -1.5, 0.0)]),
    "overflow": (lambda: build_overflow("belt_overflow"), dict(keep=["_arm_n_in", "_arm_e_in", "_arm_s_out", "_arm_w_out", "_arrow_n_in",
                 "_arrow_e_in", "_arrow_s_out", "_arrow_w_out"]),
                 [("item_plank", 0.0, 1.45, 0.0), ("item_plank", 1.45, 0.0, 90.0), ("item_plank", 0.0, 0.02, 0.0), ("item_plank", 0.0, -1.5, 0.0)]),
    "gate": (lambda: BLOCKS[G](), dict(hide=("_bar_shut", "_lamp_shut")),
             [("item_stone", 0.0, 1.45, 0.0), ("item_stone", -1.45, 0.0, 90.0), ("item_stone", 0.0, 0.02, 0.0), ("item_stone", 0.0, -1.5, 0.0)]),
    "filter": (lambda: BLOCKS[F](), dict(hide=("_chute_right",)),
               [("item_wood", 0.0, 1.45, 0.0), ("item_stone", 0.0, 0.02, 0.0), ("item_stone", 0.0, -1.5, 0.0), ("item_wood", 1.45, 0.0, 90.0)]),
}
BELTS = {"junction": "nesw", "overflow": "nesw", "gate": "nesw", "filter": "nes"}     # the filter sends west down its chute


def stage(kind, step="wood", at=(0.0, 0.0), items=True):
    build, opts, riding = SCENES[kind]
    obs = put(build, step, at[0], at[1], 0.0, **opts)
    if kind == "gate":                    # the boom up (open), the item passing
        ends(obs, G + "_bar").rotation_euler.y = math.radians(75.0)
    if kind == "filter":                  # sending the picked thing west, down the left chute
        ends(obs, F + "_arrow").rotation_euler.z = math.radians(90.0)
    for side in BELTS[kind]:
        dx, dz = JUNCTION_SIDES[side]
        put(lambda: build_straight("belt_straight"), step, at[0] + dx, at[1] + dz, 90.0 if dx else 0.0)
    if items:
        for item, x, z, yaw in riding:
            place(ITEMS + item + ".glb", at[0] + x, at[1] + z, yaw)


for kind in SCENES:
    clear()
    ground(SUMMER)
    stage(kind)
    sc.render.resolution_x, sc.render.resolution_y = 900, 800
    shots = []
    for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
        camera(6.0, 0.3, PITCH_46, yaw)
        q = JB_PICS + "%s_%s.png" % (kind, side)
        shoot(q)
        subprocess.run(["python3", W + "wood-set/label_picture.py", q, q, "760", "%s, from the %s@450" % (kind, side)], check=True)
        shots.append(q)
    subprocess.run(["python3", W + "ballista/strip.py", JB_PICS + "%s_sides.png" % kind] + shots, check=True)
    for q in shots:
        os.remove(q)
    sc.render.resolution_x, sc.render.resolution_y = 800, 669
    camera(4.6, 0.3, PITCH_46, -25.0)
    q = JB_PICS + "%s_game_cam.png" % kind
    shoot(q)
    subprocess.run(["python3", W + "ballista/strip.py", JB_PICS + "%s_game.png" % kind, q, REFERENCE], check=True)
    os.remove(q)

clear()
ground(SUMMER)
for row, kind in ((0.9, "junction"), (-1.9, "overflow")):
    for i, step in enumerate(STEPS):
        stage(kind, step, at=(-4.5 + i * 3.0, row), items=False)
sc.render.resolution_x, sc.render.resolution_y = 1900, 1000
cam_target = Vector((0.0, 0.0, 0.0))
camera(15.0, 0.0, PITCH_46)
shoot(JB_PICS + "junction_steps.png")
print("PICTURES", JB_PICS)
