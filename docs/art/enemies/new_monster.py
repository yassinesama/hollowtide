"""The shared tail of a part-built monster's build script (art, 26 Nov, card new-monsters-models): the wraith, the hoard rat
and the war drummer each build their parts and poses, then hand them here. One place for what every such script did by
hand before (the bone clogger's tail): the stage, the pose table and its key points, the export, and the pictures.

Use, at the top of a build script in docs/art/enemies/:
    exec(open("/Users/.../docs/art/enemies/new_monster.py").read(), globals())
It loads the enemy kit (build_enemies.py without its run) into ns, and gives:
    kit, Shape, skull, ribs, gait, limb, legs  the creature kit's pieces
    stage()                                  the picture stage and the creature material: sc, cam, MAT
    table(P, piv, kids, poses, notes, points)  writes poses/<P>.json and poses/<P>.points.json
    export_if_asked(obs, P)                  ENEMY_EXPORT=1 writes Art/Feel/enemies/<P>.glb, then stops the script
    four_sides(sc, cam, obs, pose, P, pics, high, far, lift=0.0, plant=True)
                                             the model from front, right, back and left at the game camera, one strip
    frames(sc, cam, obs, cycle, P, pics, name, high, far, yaw=90.0, pitch=10.0, step=1.2, lift=0.0, plant=True, lifts=None)
                                             poses side by side, a start line under each, one strip
Axes as the kit: x right, y up, z forward (the way it walks), origin on the ground under the middle.
"""
import json
import math
import os
import subprocess

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
_src = open(HERE + "build_enemies.py").read()
exec(compile(_src[:_src.rindex("\nmain()")], HERE + "build_enemies.py", "exec"), ns)
kit = ns["kit"]
Shape, skull, ribs, gait, limb, legs = kit["Shape"], kit["skull"], kit["ribs"], kit["gait"], kit["limb"], kit["legs"]
game_to_blender = kit["game_to_blender"]


def stage():
    sc, cam = ns["stage"]()
    mat = kit["bo"].material("creature", kit["palette"]())
    return sc, cam, mat


def _plain(pose):
    out = {}
    for part, moves in pose.items():
        row = []
        for m in moves:
            if len(m) == 1:
                row.append([m[0], 1])
            elif isinstance(m[1], (tuple, list)):
                row.append([m[0], [round(float(c), 3) for c in m[1]]])
            else:
                row.append([m[0], round(float(m[1]), 2)])
        out[part] = row
    return out


def table(P, piv, kids, poses, notes, points):
    """The pose table world plays (joints, named poses, notes) and where the key points land in every pose. A "present" block
    world has added to the table (how the one presenter shows it) is kept as it was, on its own first line: this script owns
    the joints, poses and notes, world owns that block."""
    plain = {k: _plain(v) for k, v in poses.items()}
    os.makedirs(HERE + "poses", exist_ok=True)
    path = HERE + "poses/%s.json" % P
    present = json.load(open(path)).get("present") if os.path.exists(path) else None
    notes = {"root": "joints, poses and points share one frame: x right, y up, z forward, origin on the ground under the middle",
             **notes}
    text = json.dumps({"joints": {k: [round(c, 3) for c in v] for k, v in piv.items()}, "parents": kids, "poses": plain, "notes": notes},
                      indent=1)
    if present is not None:
        text = '{\n  "present": ' + json.dumps(present) + ",\n" + text[2:]
    open(path, "w").write(text)
    kp = {}
    exec(open(HERE + "key_points.py").read(), kp)
    kp["write"](HERE + "poses/%s.points.json" % P, piv, kids, plain, points)
    return plain


def export_if_asked(obs, P):
    if os.environ.get("ENEMY_EXPORT"):
        exec(open(HERE + "export_enemy.py").read(), globals())
        globals()["export_enemy"](obs, P)
        raise SystemExit(0)


def _label(path, y, items):
    ns["label"](path, path, y, items)


def four_sides(sc, cam, obs, pose, P, pics, high, far, lift=0.0, plant=True, pitch=47.0):
    """Front, right, back, left: the camera stays where the game's is (south, pitch about 47) and the model turns."""
    shots = []
    for side, yaw in (("front", 180.0), ("right side", 270.0), ("back", 0.0), ("left side", 90.0)):
        h, copies = ns["place"](obs, pose, 0.0, lift, yaw, 1.0, plant, P)
        sc.render.resolution_x, sc.render.resolution_y = 640, 600
        ns["aim"](cam, game_to_blender((0.0, lift + high, 0.0)), far, pitch, 0.0, game=True)
        bpy.context.view_layer.update()
        p = pics + "%s_%s.png" % (P, side.split()[0])
        ns["shoot"](sc, p)
        _label(p, 16, [(side, 320)])
        shots.append(p)
        ns["hide"]([h] + list(copies.values()))
    out = pics + P + "_sides.png"
    subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", out] + shots, check=True)
    for p in shots:
        os.remove(p)
    return out


def _line(mat, x, z, wide=0.5):
    s = Shape("line")
    s.box((0.0, 0.004, 0.0), (0.03, 0.008, wide), "iron_dark", chamfer=0.0)
    ob = s.object(mat)
    ob.location = game_to_blender((x, 0.0, z))
    return ob


def frames(sc, cam, obs, mat, cycle, P, pics, name, high, far=None, yaw=90.0, pitch=10.0, step=1.2, lift=0.0, plant=True, lifts=None,
           width=1800, tall=640):
    """Poses side by side seen from the side, each over a dark start line at the model's origin, so a step or a beat reads."""
    made, items = [], []
    x0 = 60.0
    for i, (lab, pose) in enumerate(cycle):
        x = x0 + i * step
        up = lift + (lifts[i] if lifts else 0.0)
        h, copies = ns["place"](obs, pose, x, up, yaw, 1.0, plant, P)
        made += [h] + list(copies.values()) + [_line(mat, x, 0.0)]
        items.append((lab, x))
    sc.render.resolution_x, sc.render.resolution_y = width, tall
    mid = x0 + step * (len(cycle) - 1) / 2
    far = far or ((len(cycle) - 1) * step + 1.6) * 1.25 * width / tall / 2.6   # every frame in the 50 mm lens's width
    ns["aim"](cam, game_to_blender((mid, lift + high, 0.0)), far, pitch, 0.0)
    bpy.context.view_layer.update()
    p = pics + "%s_%s.png" % (P, name)
    ns["shoot"](sc, p)
    _label(p, 16, [(lab, ns["pixel_x"](sc, cam, Vector(game_to_blender((x, 0, 0))))) for lab, x in items])
    ns["hide"](made)
    return p


def beside_runner(sc, cam, obs, pose, P, pics, label_new, high, far, gap=1.0, lift=0.0, plant=True):
    """The new monster beside the pack runner as the game draws it, at the game camera: the size check."""
    frame, made = ns["stand_in"]("Skeleton_Minion", "Running_C", ns["CROWD"], (1.0, 1.0, 1.0), x=-0.9 * gap, lift=0.0, yaw=200.0)
    sc.frame_set(frame)
    h, copies = ns["place"](obs, pose, 0.9 * gap, lift, 200.0, 1.0, plant, P)
    made += [h] + list(copies.values())
    sc.render.resolution_x, sc.render.resolution_y = 1400, 800
    ns["aim"](cam, game_to_blender((0.0, high, 0.0)), far, 47.0, 0.0, game=True)
    bpy.context.view_layer.update()
    p = pics + P + "_size.png"
    ns["shoot"](sc, p)
    _label(p, 20, [("runner (for size)", ns["pixel_x"](sc, cam, Vector(game_to_blender((-0.9 * gap, 0, 0))))),
                   (label_new, ns["pixel_x"](sc, cam, Vector(game_to_blender((0.9 * gap, 0, 0)))))])
    ns["hide"](made)
    return p
