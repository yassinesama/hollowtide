"""The exploder (feel, 18 Nov, Yassine's word through design): the little hooded creature the game drew as the bat's stand-in
(KayKit Skeleton_Rogue at 0.6 of the crowd size, tinted violet, playing Running_C) kept as its own monster, with TNT strapped
round it: a belt of thick red sticks round its waist, two rope straps, a fuse rising behind the hood and a bright spark on
top, so it reads as a walking bomb at play distance. The real bat stays a plain bat.

The TNT is one prop, exploder_tnt, made in the rig's own space and fixed to its chest bone, so it follows every clip.
Its spark faces are the prop's glow (split into exploder_tnt_glow) so world can flicker them alone.

Pictures only: the exploder beside the plain bat at game size from the game's camera, its run over several frames, then the
run at a plank wall, the leap and the blast. Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_exploder.py
Pictures go to docs/playtest/2026-11-18-tnt-bat/ (the folder design named for this job).
"""
import math
import os
import random
import subprocess

import bpy
from mathutils import Matrix, Quaternion, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
g = {"__file__": HERE + "build_ram_carrier.py", "__name__": "ram_stage"}
exec(compile(open(HERE + "build_ram_carrier.py").read(), HERE + "build_ram_carrier.py", "exec"), g)
ns, kit = g["ns"], g["kit"]
Shape = kit["Shape"]
sc, cam, MAT = g["sc"], g["cam"], g["MAT"]
PICS = REPO + "/docs/playtest/2026-11-18-tnt-bat/"
os.makedirs(PICS, exist_ok=True)
CHARS = ns["CHARS"]
SIZE = ns["CROWD"] * 0.6              # as WorldGame bakes the stand-in
TINT = (0.45, 0.35, 0.6)
SIDE = 115.0                           # side views: running to the right, a little toward the camera


def build_tnt():
    """In the rig's own measures (unscaled: the body is 0.8 wide, the hood tops out at 2.31), game axes, front +z."""
    s = Shape("exploder_tnt")
    n = 10
    for k in range(n):   # the belt of sticks round the waist, standing up
        a = 2 * math.pi * (k + 0.5) / n
        x, z = 0.5 * math.sin(a), 0.44 * math.cos(a)
        y0 = 0.5 + 0.03 * (k % 2)
        s.cyl((x, y0, z), (x, y0 + 0.56, z), 0.085, "pot_red", sides=7, chamfer=0.0, cap_colour="cut")
    for y in (0.62, 0.92):   # two rope straps round the belt
        s.lathe((0.0, y - 0.035, 0.0), (0.0, y + 0.035, 0.0), [(0, 0.6), (1, 0.6)], "rope", sides=12, smooth=False)
    s.box((0.0, 0.78, 0.53), (0.26, 0.2, 0.03), "plank", chamfer=0.0)   # a pale paper label on the front sticks
    pts = [Vector((0.0, 1.0, -0.5)), Vector((0.05, 1.4, -0.62)), Vector((0.12, 1.9, -0.66)), Vector((0.1, 2.35, -0.55)),
           Vector((0.02, 2.62, -0.38))]
    for a, b in zip(pts, pts[1:]):   # the fuse, up the back past the hood
        s.beam(tuple(a), tuple(b), 0.04, "coal")
    tip = pts[-1]
    s.lump(tuple(tip), 0.15, (1.0, 1.0, 1.0), "glow_amber", random.Random(5))   # the spark: big, bright, with rays
    for k in range(11):
        a, e = 2 * math.pi * k / 11, (k % 3 - 1) * 0.6
        d = Vector((math.cos(a) * math.cos(e), math.sin(e), math.sin(a) * math.cos(e)))
        s.lathe(tuple(tip), tuple(tip + d * (0.34 + 0.12 * (k % 2))), [(0, 0.06), (1, 0)], "glow_amber", sides=4, smooth=False)
    return s


def blast_at(at, size=1.0):
    """The bang: a hot core, a fire ball round it, pale smoke puffs on top, splinters and bones flung out."""
    s = Shape("blast")
    rng = random.Random(7)
    s.lump((0.0, 0.0, 0.0), 0.36, (1.0, 1.0, 1.0), "glow_amber", random.Random(99))
    for k in range(12):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-0.3, 1), rng.uniform(-1, 1))).normalized()
        s.lump(tuple(d * rng.uniform(0.3, 0.5)), rng.uniform(0.2, 0.3), (1.0, 0.9, 1.0), "flame" if k % 3 else "glow_amber", random.Random(k))
    for k in range(6):
        a = 2 * math.pi * k / 6
        s.lump((0.7 * math.cos(a), 0.45 + 0.15 * (k % 2), 0.7 * math.sin(a)), 0.16, (1.0, 0.8, 1.0), "stone", random.Random(20 + k))
    for k in range(10):
        d = Vector((math.cos(k * 2.4), 0.3 + 0.5 * math.sin(k * 1.3), math.sin(k * 2.4))).normalized()
        s.beam(tuple(d * 0.9), tuple(d * 1.12), 0.025, "bone" if k % 3 == 0 else "plank")
    ob = s.object(MAT)
    ob.location = at
    ob.scale = (size, size, size)
    return ob


def exploder(clip, share, x, yaw, lift=0.0, frame=1000):
    """The stand-in rig with the TNT on its chest bone, holding the clip at share of its length when the scene is at frame."""
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=CHARS + "Skeleton_Rogue.fbx")
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    mat = ns["skel_mat"](TINT)
    for o in new:
        if o.type == "MESH":
            for i in range(len(o.data.materials)):
                o.data.materials[i] = mat
    basis = arm.matrix_basis.copy()
    tnt = build_tnt().object(MAT)
    bone = arm.data.bones["chest"]
    tnt.parent = arm
    tnt.parent_type = "BONE"
    tnt.parent_bone = "chest"
    tnt.matrix_parent_inverse = (bone.matrix_local @ Matrix.Translation((0.0, bone.length, 0.0))).inverted() @ basis.inverted()
    tnt.matrix_basis = Matrix.Identity(4)
    act = next(a for a in bpy.data.actions if a.name.endswith("|" + clip) and a not in acts)
    f0, f1 = act.frame_range
    want = f0 + (f1 - f0) * share
    arm.animation_data_create()
    arm.animation_data.action = None
    strip = arm.animation_data.nla_tracks.new().strips.new(clip, int(f0), act)
    strip.frame_start = frame - (want - f0)
    strip.frame_end = strip.frame_start + (f1 - f0)
    h = ns["holder_at"]("exploder", 0.0, 0.0, 0.0)
    arm.parent = h
    arm.matrix_parent_inverse.identity()
    h.scale = (SIZE, SIZE, SIZE)
    h.location = ns["game_to_blender"]((x, lift, 0.0))
    h.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    return new + [tnt, h], h


def shoot_row(path, items, target, far, pitch, res=(1800, 640)):
    sc.render.resolution_x, sc.render.resolution_y = res
    ns["aim"](cam, ns["game_to_blender"](target), far, pitch, 0.0, game=(pitch >= 40.0))
    bpy.context.view_layer.update()
    ns["shoot"](sc, path)
    g["LABEL"](path, path, 16 if res[1] < 700 else 20, [(n, ns["pixel_x"](sc, cam, Vector(ns["game_to_blender"]((x, 0, 0))))) for n, x in items])
    return path


LAUGH = [("laughs", 0.25, -25.0, 9.0), ("head back", 0.45, -32.0, -9.0), ("shaking", 0.65, -22.0, 9.0)]   # Cheer share, head back, shake
LAUGH_CHEST = -10.0


def laugh_overlay(objs, head_back, shake, chest_back=LAUGH_CHEST):
    """18 Nov (Yassine): it laughs before it blows. Holds the clip where it is, then throws the head back (about the body's
    right axis), turns it side to side for the shake (about the body's up axis), and leans the chest back."""
    arm = next(o for o in objs if o.type == "ARMATURE")
    sc.frame_set(1000)
    keep = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy()) for pb in arm.pose.bones}
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.location, pb.rotation_quaternion, pb.scale = keep[pb.name]
    to_obj = arm.matrix_basis.to_3x3().inverted()
    right, up = (to_obj @ Vector((1.0, 0.0, 0.0))).normalized(), (to_obj @ Vector((0.0, 0.0, 1.0))).normalized()
    for name, back, turn in (("head", head_back, shake), ("chest", chest_back, 0.0)):
        pb = arm.pose.bones[name]
        rest = pb.bone.matrix_local.to_3x3().inverted()
        q = Quaternion(rest @ right, math.radians(back)) @ Quaternion(rest @ up, math.radians(turn))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = pb.rotation_quaternion @ q


def hide_all(objs):
    for o in objs:
        o.hide_render = True
        for c in o.children_recursive:
            c.hide_render = True


if os.environ.get("ENEMY_EXPORT"):   # ENEMY_EXPORT=1: write Art/Feel/enemies/exploder_tnt.glb (the prop alone) and stop
    # The prop is in the rig's root space at rest (Skeleton_Rogue unscaled: Y up, facing +z, the hood tops out at 2.31),
    # so world puts it under the spawned body's root at no offset, then hands it to the chest bone keeping its place.
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(ns["make_model"]([build_tnt()], {"exploder_tnt": (0.0, 0.0, 0.0)}, {}, MAT), "exploder_tnt")
    raise SystemExit(0)

sc.frame_set(1000)
rows = []
# Row 1: the exploder on the ground beside the plain bat in the air, the game's camera and sizes.
made, h = exploder("Running_C", 0.3, -1.1, 200.0)
bat = ns["make_model"](*ns["build_bat"](), MAT)
hb, copies = ns["place"](bat, {**ns["bat_wings"](6.0, 4.0), "bat_feet": [("rx", 30.0)]}, 1.1, ns["BAT_LIFT"], 200.0)
sc.frame_set(1000)
rows.append(shoot_row(PICS + "exploder_row1.png", [("exploder", -1.1), ("the bat (stays plain)", 1.1)], (0.0, 0.9, 0.0), 6.5, 50.0, (1800, 800)))
hide_all(made + [hb] + list(copies.values()))
# Row 2: the run, five frames from the side.
made, items = [], []
for i, share in enumerate((0.0, 0.2, 0.4, 0.6, 0.8)):
    m, _ = exploder("Running_C", share, 50.0 + i * 1.3, SIDE)
    made += m
    items.append(("run %d%%" % int(share * 100), 50.0 + i * 1.3))
sc.frame_set(1000)
rows.append(shoot_row(PICS + "exploder_row2.png", items, (52.6, 0.45, 0.0), 9.5, 12.0))
hide_all(made)
# Row 3: runs at a plank wall, leaps, the blast; the wall stands just ahead of the leap.
made, items = [], []
fwd = Vector(ns["game_to_blender"]((math.sin(math.radians(SIDE)), 0.0, math.cos(math.radians(SIDE))))).normalized()
for i, (lab, clip, share) in enumerate((("runs at the wall", "Running_C", 0.3), ("leaps", "Jump_Full_Short", 0.35))):
    m, hh = exploder(clip, share, 100.0 + i * 2.2, SIDE, lift=0.0)
    made += m
    items.append((lab, 100.0 + i * 2.2))
x_blast = 100.0 + 2 * 2.2
spot = Vector(ns["game_to_blender"]((x_blast, 0.0, 0.0)))
for at in (100.0 + 2.2, x_blast):   # the wall ahead of the leap, and the same wall in the blast
    base = Vector(ns["game_to_blender"]((at, 0.0, 0.0)))
    made.append(g["wall_at"](MAT, base + fwd * 0.75 + Vector((0.0, 0.0, 0.5)), fwd))
made.append(blast_at(spot + fwd * 0.55 + Vector((0.0, 0.0, 0.55)), 0.85))
items.append(("the blast", x_blast))
sc.frame_set(1000)
rows.append(shoot_row(PICS + "exploder_row3.png", items, (102.9, 0.7, 0.0), 10.5, 14.0))
hide_all(made)
# Row 4: at the wall it stops and laughs (KayKit Cheer, head thrown back and shaking), then the blast.
made, items = [], []
for i, (lab, share, back, shake) in enumerate(LAUGH):
    m, hh = exploder("Cheer", share, 150.0 + i * 1.6, SIDE)
    laugh_overlay(m, back, shake)
    made += m
    items.append((lab, 150.0 + i * 1.6))
x_blast = 150.0 + 3 * 1.6
for at in (150.0 + 2 * 1.6, x_blast):
    base = Vector(ns["game_to_blender"]((at, 0.0, 0.0)))
    made.append(g["wall_at"](MAT, base + fwd * 0.6 + Vector((0.0, 0.0, 0.5)), fwd))
made.append(blast_at(Vector(ns["game_to_blender"]((x_blast, 0.0, 0.0))) + fwd * 0.4 + Vector((0.0, 0.0, 0.55)), 0.85))
items.append(("the blast", x_blast))
sc.frame_set(1000)
rows.append(shoot_row(PICS + "exploder_row4.png", items, (152.6, 0.6, 0.0), 9.0, 14.0))
import json
json.dump({"body": "Characters/Skeleton_Rogue at the crowd size x 0.6, tint (0.45, 0.35, 0.6), on the ground",
           "order": ["Running_C to the wall", "laugh (Cheer + overlay)", "blast: body gone the same tick"],
           "laugh": {"clip": "Cheer", "seconds": 0.9,
                     "overlay": "on top of the clip, every frame: head pitched back by back_deg about the body's right axis and "
                                "turned side to side by shake_deg about the body's up axis at shake_hz; chest pitched back by chest_back_deg",
                     "back_deg": 28, "shake_deg": 9, "shake_hz": 6, "chest_back_deg": 10,
                     "frames_pictured": [{"cheer_share": s_, "head_back_deg": -b_, "head_turn_deg": t_} for _, s_, b_, t_ in LAUGH]},
           "tnt": "exploder_tnt under the body root in bind pose, then to the chest bone keeping its place; spark is exploder_tnt_glow",
           "blast_point_rig": [0.0, 0.78, 0.0]},
          open(HERE + "poses/exploder.json", "w"), indent=1)
out = PICS + "exploder.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", out] + rows, check=True)
print("PICTURE", out)
