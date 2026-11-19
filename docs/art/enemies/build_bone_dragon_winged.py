"""The bone dragon reworked as the showpiece boss (feel, 19 Nov, Yassine through design: "add wings to the bone dragon, make it
look more like a scary dragon, make it bigger and use that one", and the ember drake is dropped).

It is the boss kit's bone dragon (unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py build_dragon, the Apatosaurus rig,
so every clip keeps its name: Armature|Apatosaurus_Walk, _Run, _Idle, _Attack (the breath), _Death, _Jump) with:
- big skeletal wings: an arm bone, a forearm, four long finger bones, a torn grey membrane between them, a hooked thumb claw.
  Each wing hangs on two new bones of the rig, Wing.L / Wing.R (shoulder to elbow, children of Shoulders) and
  WingHand.L / WingHand.R (elbow to the finger tips, children of the Wing bones). The membrane's inner edge is skinned to the
  Hips so it stretches from the flank to the arm.
- a slow wing flap keyed into every clip (so world's clips play it with no new code): a slow beat on Walk and Idle, a faster
  one on Run and Jump, wings raised wide on Attack (the breath), drooping on Death.
- LENGTH metres nose to tail (DRAGON_LEN, 8 by default: about double the old 4 m dragon); world draws a boss at the size it
  was built, so a new content size is only DRAGON_LEN and a re-export.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_bone_dragon_winged.py
Pictures go to docs/playtest/2026-11-19-bone-dragon/. The glb goes to DRAGON_OUT (a scratch folder by default).
"""
import math
import os
import random
import subprocess
import sys

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
KIT = REPO + "/unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py"
VENDOR = "/Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza"
PICS = REPO + "/docs/playtest/2026-11-19-bone-dragon/"
OUT = os.environ.get("DRAGON_OUT", "/tmp/bone_dragon_out")
LENGTH = float(os.environ.get("DRAGON_LEN", "8"))
os.makedirs(PICS, exist_ok=True)
os.makedirs(OUT, exist_ok=True)

sys.argv = [sys.argv[0], "--", VENDOR, OUT, PICS]
ns = {"__file__": KIT, "__name__": "boss_kit"}
src = open(KIT).read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, KIT, "exec"), ns)
Vector, Matrix, Skin = ns["Vector"], ns["Matrix"], ns["Skin"]
UP, FWD = ns["UP"], ns["FWD"]
ns["COLOURS"]["membrane"] = (0.42, 0.40, 0.40)        # the torn wing skin: an old grey hide, darker than the bone
ns["COLOURS"]["membrane_dark"] = (0.30, 0.29, 0.31)

import bpy  # noqa: E402

WING_BONES = ("Wing", "WingHand")


def add_wing_bones(rig, joints):
    """New bones in the rig's rest pose: Wing.<s> from the shoulder root to the elbow (child of Shoulders), WingHand.<s> from
    the elbow toward the finger tips (child of Wing.<s>). joints: {side: (root, elbow, hand_tip)} in world space."""
    arm = rig.arm
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    Mi = arm.matrix_world.inverted()
    for side, (root, elbow, tip) in joints.items():
        w = eb.new("Wing." + side)
        w.head, w.tail = Mi @ root, Mi @ elbow
        w.parent = eb["Shoulders"]
        h = eb.new("WingHand." + side)
        h.head, h.tail = Mi @ elbow, Mi @ tip
        h.parent = w
        h.use_connect = True
    bpy.ops.object.mode_set(mode="OBJECT")
    mw = arm.matrix_world
    for b in arm.data.bones:
        rig.head[b.name] = mw @ b.head_local


def membrane(s, pts, bones, colour, thick):
    """A flat skin through these points (a fan from the first), each point on its own bone, both faces, a little thick so it
    never flickers. bones: one per point (the membrane stretches between them when the wing moves)."""
    n = len(s.v)
    a, b, c = Vector(pts[0]), Vector(pts[1]), Vector(pts[2])
    nrm = (b - a).cross(c - a).normalized() * thick
    for off in (nrm, -nrm):
        for p, bone in zip(pts, bones):
            s.v.append(tuple(Vector(p) + off))
            s.bone.append(bone)
    k = len(pts)
    s.f.append(tuple(n + i for i in range(k)))
    s.f.append(tuple(n + k + i for i in reversed(range(k))))
    s.colour += [colour, colour]
    s.smooth += [False, False]


def build_wing(s, side, root, attach, span, r, hips_bone="Hips"):
    """One wing for side 'L' (+x) or 'R' (-x), from the shoulder root; attach is where the membrane meets the flank.
    span is the wing's reach out from the root. Returns (root, elbow, hand_tip) for the bones. Blender axes, FWD is -y."""
    sx = 1.0 if side == "L" else -1.0
    S = span
    E = root + Vector((sx * 0.42 * S, 0.05 * S, 0.17 * S))           # the elbow, out and up: spread, so it reads from above
    W = E + Vector((sx * 0.40 * S, -0.08 * S, 0.03 * S))             # the wrist, out and a little forward
    tips = [W + Vector((sx * 0.42 * S, 0.12 * S, -0.02 * S)),        # the leading finger, longest
            W + Vector((sx * 0.32 * S, 0.40 * S, -0.08 * S)),        # the fingers fan back nearly level, so the wing
            W + Vector((sx * 0.16 * S, 0.58 * S, -0.13 * S)),        # reads spread from above instead of hanging
            W + Vector((-sx * 0.04 * S, 0.58 * S, -0.18 * S))]
    wb, hb = "Wing." + side, "WingHand." + side
    s.rod(root, E, r, r * 0.8, "bone", wb, sides=10, knobs=1.35)
    s.rod(E, W, r * 0.8, r * 0.6, "bone", hb, sides=10, knobs=1.3)
    s.rod(W, W + Vector((0, -0.12 * S, 0.08 * S)), r * 0.45, 0.0, "claw", hb, sides=6)   # the hooked thumb
    for k, t in enumerate(tips):
        mid = W.lerp(t, 0.5) + Vector((0, 0, 0.03 * S))
        rr = r * (0.5 - 0.06 * k)
        s.rod(W, mid, rr, rr * 0.8, "bone", hb, sides=8)
        s.ball(mid, rr * 1.15, "bone", hb, squash=(1.0, 1.0, 1.0), subdiv=1)
        s.rod(mid, t, rr * 0.8, 0.0, "bone", hb, sides=8)
    # The torn membrane: between each pair of fingers, its trailing edge bitten in toward the wrist; a rag hanging from one.
    rng = random.Random(7 if side == "L" else 8)
    th = r * 0.08
    for k in range(3):
        a, b = tips[k], tips[k + 1]
        bite = W.lerp(a.lerp(b, 0.5), 0.68 + 0.12 * rng.random())
        col = "membrane" if k % 2 == 0 else "membrane_dark"
        membrane(s, [W, a.lerp(W, 0.06), bite], [hb, hb, hb], col, th)
        membrane(s, [W, bite, b.lerp(W, 0.06)], [hb, hb, hb], col, th)
    # The inner panel, from the last finger back to the flank and up the arm: stretched between the hand, the arm and the hips.
    last = tips[3].lerp(W, 0.06)
    tear = last.lerp(attach, 0.45) + Vector((0, -0.08 * S, 0.12 * S))
    membrane(s, [W, last, tear], [hb, hb, hb], "membrane", th)
    membrane(s, [W, tear, attach], [hb, hb, hips_bone], "membrane", th)
    membrane(s, [E, W, attach], [wb, hb, hips_bone], "membrane_dark", th)
    membrane(s, [root, E, attach], [wb, wb, hips_bone], "membrane", th)
    return root, E, tips[1]


def build(length):
    rig, s = ns["build_dragon"](length)
    H = rig.head
    lo, hi = rig.box("Torso")
    u = (hi.x - lo.x) / 2
    top_sh = rig.box("Shoulders")[1].z if rig.has("Shoulders") else H["Shoulders"].z + u
    joints = {}
    for side, sx in (("L", 1.0), ("R", -1.0)):
        root = Vector((sx * u * 0.95, H["Shoulders"].y + u * 0.4, top_sh - u * 0.1))
        attach = Vector((sx * u * 1.1, H["Hips"].y - u * 0.2, rig.box("Hips")[1].z - u * 0.4 if rig.has("Hips") else H["Hips"].z))
        # 19 Nov, his ask "I would have the wings bigger": each wing about as long as the body when spread (a real dragon's
        # proportions), finger bones thick enough to read from the play camera.
        joints[side] = build_wing(s, side, root, attach, span=length * 0.8, r=u * 0.34)
    add_wing_bones(rig, joints)
    # A longer, meaner skull: the snout and the lower jaw run on ahead of the kit's, more teeth, long horns swept back,
    # a row of horn spikes down the back of the head, the throat glow wider, the fire between the long jaws.
    J = H["Head"]
    L = u * 4.0
    C = J + FWD * L * 0.22 + UP * L * 0.14
    # The kit's nostrils now sit mid snout and read as a second pair of eyes: they become plain bone (new ones at the tip).
    for i, f in enumerate(s.f):
        if s.colour[i] == "socket":
            c = sum((Vector(s.v[k]) for k in f), Vector()) / len(f)
            if 0.6 * L < (c - C).dot(FWD) < 1.15 * L:
                s.colour[i] = "bone"
    tip = C + FWD * L * 1.08 + UP * (-L * 0.07)
    s.box(tip, Vector((L * 0.4, L * 0.48, L * 0.22)), "bone", "Head", bevel=0.16)
    s.box(tip + FWD * L * 0.22 + UP * L * 0.02, Vector((L * 0.32, L * 0.14, L * 0.2)), "bone", "Head", bevel=0.2)
    for sx in (-1.0, 1.0):
        s.ball(tip + Vector((sx * L * 0.09, -L * 0.24, L * 0.1)), L * 0.045, "socket", "Head")
        for i in range(4):
            q = Vector((sx * L * 0.17, tip.y - L * 0.22 + L * 0.13 * i, tip.z - L * 0.1))
            s.rod(q, q + Vector((0, 0, -L * (0.24 if i == 0 else 0.16))), L * 0.06, 0.0, "tooth", "Head", sides=5)
        pts = [C + Vector((sx * L * (0.22 + 0.22 * t), L * (-0.05 + 1.5 * t), L * (0.3 + 0.35 * t - 0.12 * t * t))) for t in [i / 9 for i in range(10)]]
        s.tube(pts, 0, "bone", "Head", sides=8, taper=[L * 0.15 * (1 - i / 9) + 0.004 for i in range(10)])   # the long swept horns
    hinge = C + FWD * L * 0.12 + UP * (-L * 0.24)
    d = (FWD * math.cos(math.radians(30)) - UP * math.sin(math.radians(30)))
    jaw_end = hinge + d * L * 1.05
    s.box(jaw_end, Vector((L * 0.34, L * 0.5, L * 0.14)), "bone", "Head", rot=Matrix.Rotation(math.radians(30), 3, "X"), bevel=0.16)
    for i in range(3):
        q0 = hinge + d * L * (0.9 + 0.13 * i)
        for sx in (-1.0, 1.0):
            q = Vector((sx * L * 0.13, q0.y, q0.z + L * 0.06))
            s.rod(q, q + UP * L * 0.16, L * 0.055, 0.0, "tooth", "Head", sides=5)
    s.ball(C + FWD * L * 0.78 + UP * (-L * 0.32), L * 0.15, "glow", "Head", squash=(1.0, 1.8, 0.8))   # the fire between the jaws
    for k in range(4):
        base = C + Vector((0, L * (0.25 + 0.12 * k), L * (0.26 - 0.03 * k)))
        ns["spike"](s, base, L * (0.32 - 0.05 * k), L * 0.06, "Head", back=Vector((0, 1, 0)))
    s.ball(C + FWD * L * 0.2 + UP * (-L * 0.42), L * 0.16, "glow", "Head", squash=(1.2, 1.4, 0.8))   # the throat
    return rig, s


def flap_axis(rig, bone):
    """The bone's own axis that turns it about the dragon's long axis (Blender -y, its forward)."""
    arm = rig.arm
    a = (arm.matrix_world.to_3x3().inverted() @ FWD).normalized()
    return (arm.data.bones[bone].matrix_local.to_3x3().inverted() @ a).normalized()


FLAPS = {   # clip: (beats over the clip, raise at the shoulder, swing, fold of the hand)
    # walking: raised and half open, a slow beat; the breath: fully spread and held; death: dropped to the ground
    "Walk": (1, 14.0, 10.0, 6.0), "Idle": (1, 10.0, 6.0, 4.0), "Run": (2, 14.0, 20.0, 10.0), "Jump": (1, 18.0, 30.0, 12.0),
    "Attack": (0, 6.0, 0.0, -14.0), "Death": (0, -30.0, 0.0, 25.0),
}


def key_flaps(rig):
    from mathutils import Quaternion
    arm = rig.arm
    arm.animation_data_create()
    for act in list(bpy.data.actions):
        clip = act.name.split("_")[-1]
        if clip not in FLAPS:
            continue
        beats, lift, swing, fold = FLAPS[clip]
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        steps = 16
        for i in range(steps + 1):
            t = i / steps
            f = f0 + (f1 - f0) * t
            if beats:
                ph = 2 * math.pi * beats * t
                up, hand = lift + swing * math.sin(ph), fold * math.sin(ph - 0.9)
            else:   # held: into the pose over the first fifth, then still
                k = min(1.0, t / 0.2)
                up, hand = lift * k, fold * k
            for side, sx in (("L", 1.0), ("R", -1.0)):
                for bone, deg in (("Wing." + side, up), ("WingHand." + side, -hand)):
                    pb = arm.pose.bones[bone]
                    pb.rotation_mode = "QUATERNION"
                    pb.rotation_quaternion = Quaternion(flap_axis(rig, bone), math.radians(sx * deg))
                    pb.keyframe_insert("rotation_quaternion", frame=f)
        print("wings keyed into", act.name, "frames", f0, f1)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)


# ---------------------------------------------------------------- build and export
rig, skin = build(LENGTH)
bone_mat, glow_mat = ns["palette_material"](), ns["glow_material"]()
ns["drop_body_actions"]()
key_flaps(rig)
ob = ns["export"]("bone_dragon", rig, skin, bone_mat, glow_mat)
print("bone_dragon:", len(skin.f), "faces;", sorted(a.name for a in bpy.data.actions))
GLB = os.path.join(OUT, "bone_dragon.glb")

# ---------------------------------------------------------------- pictures
WALLS = REPO + "/unity/Assets/Hollowtide/Art/Feel/walls/"
GIANT = REPO + "/unity/Assets/Hollowtide/Art/Feel/enemies/shield_husk.glb"
RUNNER = REPO + "/unity/Assets/Hollowtide/Resources/Characters/Skeleton_Minion.fbx"
LABEL = REPO + "/docs/art/wood-set/label_picture.py"
STRIP = REPO + "/docs/art/ballista/strip.py"
V = Vector


def stage():
    sc = bpy.context.scene
    g = bpy.data.meshes.new("ground")
    g.from_pydata([(-300, -300, 0), (300, -300, 0), (300, 300, 0), (-300, 300, 0)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new("grass")
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    g.materials.append(m)
    sc.collection.objects.link(bpy.data.objects.new("ground", g))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(45), math.radians(20), math.radians(-30))
    sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.view_settings.view_transform = "Standard"
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    return sc, cam, sun


def light(night):
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bsdf = next(n for n in glow_mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    if night:
        bg.inputs[0].default_value, bg.inputs[1].default_value = (0.25, 0.32, 0.6, 1.0), 0.18
        sun.data.energy, sun.data.color = 0.35, (0.6, 0.7, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 4.0
    else:
        bg.inputs[0].default_value, bg.inputs[1].default_value = (1.0, 1.0, 1.0, 1.0), 0.62
        sun.data.energy, sun.data.color = 2.2, (1.0, 1.0, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 1.2
    for m in fire_mats:
        b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Emission Strength"].default_value = 3.0 if night else 1.5


def aim(target, far, pitch, turn=0.0):
    p, t = math.radians(pitch), math.radians(turn)
    d = V((math.sin(t) * math.cos(p), math.cos(t) * math.cos(p), math.sin(p)))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    cam.location = V(target) + d * far
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def shoot(path, labels, y=20):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    from bpy_extras.object_utils import world_to_camera_view
    for k, (n, at) in enumerate(labels):
        x = int(world_to_camera_view(sc, cam, V(at)).x * sc.render.resolution_x)
        subprocess.run(["python3", LABEL, path, path, str(y + k * 60 * (len(labels) > 2))] + ["%s@%d" % (n, x)], check=True)
    return path


def pose(action, share):
    arm = rig.arm
    arm.animation_data_create()
    if action is None:
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
    else:
        act = next(a for a in bpy.data.actions if a.name.endswith(action))
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        sc.frame_set(int(f0 + (f1 - f0) * share))
    bpy.context.view_layer.update()


def mesh_points(obs):
    pts = []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in obs:
        if o.type != "MESH":
            continue
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        pts += [o.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
    return pts


def head_way():
    """Where the head points, flat on the ground, as posed: from the neck's joint to the head's."""
    arm = rig.arm
    a, b = arm.matrix_world @ arm.pose.bones["Neck"].head, arm.matrix_world @ arm.pose.bones["Head"].head
    d = V((b.x - a.x, b.y - a.y, 0.0))
    return d.normalized() if d.length > 1e-4 else FWD.copy()


def mouth():
    """The front of the head's glow (the fire in the jaws), as posed: the glow point farthest along the head's way."""
    g = bpy.data.objects["bone_dragon_glow"]
    w = head_way()
    return max(mesh_points([g]), key=lambda p: p.dot(w))


def top_of(o):
    while o.parent is not None:
        o = o.parent
    return o


def turn(obs, deg):
    for o in {top_of(x) for x in obs}:
        c = o.matrix_world.translation.copy()
        o.matrix_world = Matrix.Translation(c) @ Matrix.Rotation(math.radians(deg), 4, "Z") @ Matrix.Translation(-c) @ o.matrix_world


def static(skin_, name, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(skin_.v, [], skin_.f)
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def fire_material(name, colour):
    m = bpy.data.materials.new(name)
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*colour, 1.0)
    b.inputs["Emission Color"].default_value = (*colour, 1.0)
    b.inputs["Emission Strength"].default_value = 1.5
    return m


def fire_cone(m, d, reach, half_deg, stop_on_wall, seed=3):
    """The breath: flames from the mouth along d. On stone it stops dead at reach and splashes along the wall's face."""
    rng = random.Random(seed)
    hot, warm = Skin(), Skin()
    side = V((-d.y, d.x, 0.0)).normalized()
    sz = LENGTH / 4.0
    for k in range(90):
        t = rng.uniform(0.08, 1.0) ** 0.8
        spread = math.tan(math.radians(half_deg)) * t * reach
        p = m + d * t * reach + side * rng.uniform(-spread, spread) + UP * rng.uniform(-spread * 0.3, spread * 0.4)
        p.z = max(p.z, 0.15)
        size = (0.12 + 0.3 * t) * sz
        (hot if k % 3 else warm).blade(p, p + UP * size * 1.6 + d * size * 0.5, size * 0.55, size * 0.25, "x", "x", side=side)
    for k in range(10):
        hot.ball(m + d * (k / 10) * reach * 0.5, (0.08 + 0.12 * k / 10) * sz, "x", "x")
    if stop_on_wall:
        at = m + d * reach
        for k in range(18):
            x = (k - 8.5) / 8.5
            p = V((at.x, at.y, 0.0)) + side * x * 2.0 - d * 0.15 + UP * (0.2 + 1.0 * (1 - abs(x)) * rng.uniform(0.6, 1.0))
            (hot if k % 2 else warm).blade(p, p + UP * 0.5 - d * 0.3, 0.25, 0.1, "x", "x", side=side)
    return [static(hot, "breath_hot", fire_mats[0]), static(warm, "breath_warm", fire_mats[1])]


def wall_row(kind, piece, centre, along, count=5):
    made = []
    for k in range(count):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=WALLS + kind + ".glb")
        new = [o for o in bpy.data.objects if o not in before]
        keep = next(o for o in new if o.type == "MESH" and o.name.startswith(kind + "_" + piece))
        for o in new:
            if o is not keep:
                bpy.data.objects.remove(o)
        keep.parent = None
        keep.rotation_euler = (0.0, 0.0, math.atan2(along.y, along.x) - math.pi / 2)
        keep.location = centre + along * (k - (count - 1) / 2)
        bpy.context.view_layer.update()
        keep.location.z -= min((keep.matrix_world @ v.co).z for v in keep.data.vertices)
        made.append(keep)
    return made


def wall_fire(walls, seed=5):
    rng = random.Random(seed)
    f = Skin()
    for w in walls:
        for k in range(5):
            p = w.location + V((rng.uniform(-0.45, 0.45), rng.uniform(-0.1, 0.1), rng.uniform(0.4, 1.4)))
            h = rng.uniform(0.35, 0.7)
            f.blade(p, p + UP * h, h * 0.35, h * 0.15, "x", "x")
    return static(f, "wall_fire", fire_mats[0])


def bring(path, at, scale=1.0, fbx=False):
    before = set(bpy.data.objects)
    if fbx:
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    # A holder empty carries it: an imported clip may key the root's own place, which a frame change would put back.
    h = bpy.data.objects.new("holder", None)
    sc.collection.objects.link(h)
    h.location, h.scale = V(at), (scale, scale, scale)
    for o in new:
        if o.parent is None:
            o.parent = h
    new.append(h)
    bpy.context.view_layer.update()
    pts = mesh_points(new)
    if pts:
        h.location.z -= min(p.z for p in pts)
    return new


def size_of(obs):
    pts = mesh_points(obs)
    return tuple(round(max(p[i] for p in pts) - min(p[i] for p in pts), 2) for i in range(3))


sc, cam, sun = stage()
fire_mats = [fire_material("fire_hot", (1.0, 0.62, 0.12)), fire_material("fire_warm", (0.95, 0.3, 0.05))]
dragon_obs = [o for o in bpy.data.objects if o.name.startswith("bone_dragon")]
pose("Walk", 0.5)   # mid beat: the wings spread level
print("DRAGON size at walk (wide, long, tall):", size_of(dragon_obs))
shots = []

# 1. The real play camera (CameraRig's starting 46 m, 40 degree lens, pitch 47), side on, a shield giant and a runner beside it.
GAP = LENGTH * 0.55
giant = bring(GIANT, (-GAP - 1.5, 0.0, 0.0))
runner = bring(RUNNER, (-GAP - 5.5, 0.0, 0.0), scale=0.55, fbx=True)
print("GIANT size", size_of(giant), "RUNNER size", size_of(runner))
turn(dragon_obs + [rig.arm], 50)   # walking toward the camera's left at a slant, as it comes at the base: both wings show
turn(giant, 90)
turn(runner, 90)
others = giant + runner
for night in (False, True):
    light(night)
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    aim((-2.0, 0.0, 0.0), 46.0, 47.0)
    tag = "night" if night else "day"
    shots.append(shoot(PICS + "dragon_play_%s.png" % tag, [("bone dragon %.0f m" % LENGTH, (2.0, 0, 0)), ("shield giant", (-GAP - 1.5, 0, 0)),
                                                             ("runner", (-GAP - 5.5, 0, 0))]))
light(False)
sc.render.resolution_x, sc.render.resolution_y = 2400, 1000
aim((-2.0, 0.0, 2.0), 20.0, 30.0)
shots.append(shoot(PICS + "dragon_beside.png", [("bone dragon %.0f m" % LENGTH, (2.0, 0, 0)), ("shield giant", (-GAP - 1.5, 0, 0)), ("runner", (-GAP - 5.5, 0, 0))]))
for o in others:
    o.hide_render = True
turn(dragon_obs + [rig.arm], -50)

# 2. Walk frames, from its front left, the wings beating.
sc.render.resolution_x, sc.render.resolution_y = 900, 760
walk = []
for k, share in enumerate((0.0, 0.25, 0.5, 0.75)):
    pose("Walk", share)
    aim((0.0, -0.1 * LENGTH, 0.3 * LENGTH), 1.45 * LENGTH, 26.0, 145.0)
    walk.append(shoot(PICS + "dragon_walk_%d.png" % k, [("walk %d/4" % (k + 1), (0, 0, 0))]))
subprocess.run(["python3", STRIP, PICS + "row_walk.png"] + walk, check=True)

# 3. The breath at full effect: a plank wall reached and set burning (day), a stone wall stopping it dead (night).
reach = 8.0   # content's breathTiles
breath = []
for night, lab, kind, piece, stop in ((False, "breath: the plank wall catches fire (day)", "wall_plank", "charred", False),
                                      (True, "breath: stopped dead by a stone wall (night)", "wall_stone", "fresh", True)):
    light(night)
    pose("Attack", 0.5)
    m = mouth()
    w = head_way()
    d = (w + V((0.0, 0.0, -m.z / reach))).normalized()
    at = V((m.x, m.y, 0.0)) + V((d.x, d.y, 0.0)).normalized() * reach
    walls = wall_row(kind, piece, at + w * 0.25, V((-w.y, w.x, 0.0)))
    fire = fire_cone(m, d, reach, 30.0, stop)
    extra = [] if stop else [wall_fire(walls)]
    sc.render.resolution_x, sc.render.resolution_y = 1500, 800
    mid = V((m.x, m.y, 0.0)) + w * reach * 0.3
    side = V((-w.y, w.x, 0.0))
    look = (side * 0.85 - w * 0.5).normalized()   # from the side, a little ahead of it, so the dragon and the wall both show
    aim((mid.x, mid.y, 1.8), 26.0, 26.0, math.degrees(math.atan2(look.x, look.y)))
    breath.append(shoot(PICS + "dragon_breath_%s.png" % kind, [(lab, (mid.x, mid.y, 0.0))]))
    for o in walls + fire + extra:
        o.hide_render = True
    print("MOUTH at attack (blender axes, m):", tuple(round(c, 2) for c in m))
subprocess.run(["python3", STRIP, PICS + "row_breath.png"] + breath, check=True)
light(False)
subprocess.run(["python3", STRIP, PICS + "row_play.png"] + shots[:2], check=True)
subprocess.run(["python3", STRIP, "-v", PICS + "bone_dragon.png", PICS + "row_play.png", shots[2], PICS + "row_walk.png", PICS + "row_breath.png"], check=True)
print("PICTURE", PICS + "bone_dragon.png")
