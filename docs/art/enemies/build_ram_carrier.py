"""The ram carrier (feel, 18 Nov, design's job): a husk family brute, the shield husk's bulk and joints, carrying a battering
ram, a thick log with an iron head, held in both hands under the right arm. It walks with it and drives it into a wall.
Pictures only for now, nothing goes into the game: the shield husk it replaces beside the new model at the game's camera,
the walk over several frames, the blow up to the head landing on a real plank wall piece (Art/Feel/walls/wall_plank.glb).

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_ram_carrier.py
Pictures go to docs/playtest/2026-11-18-ram-carrier/.

Parts (axes as the creature kit: x right, y up, z forward), every moving part at its own joint:
- ram_carrier_hips, ram_carrier_torso (child of hips), ram_carrier_head (child of torso)
- ram_carrier_arm_l / _r at the shoulders, ram_carrier_forearm_l / _r at the elbows (children of the arms)
- ram_carrier_ram, the log, a child of the torso, its joint at the rear grip; it slides along z for the blow
- ram_carrier_thigh_l / _r, ram_carrier_shin_l / _r as every walker
The torso is built turned 30 degrees to the left (right shoulder back, left shoulder forward), the stance of someone carrying
a heavy pole at their side, so at rest the log points straight ahead. The hands are put on the log's grips in every pose by
the kit's reach search, so the hands never float off the log.
"""
import math
import os
import random

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
WALLS = REPO + "/unity/Assets/Hollowtide/Art/Feel/walls/"

ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
src = open(HERE + "build_enemies.py").read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, HERE + "build_enemies.py", "exec"), ns)
ns["PICS"] = REPO + "/docs/playtest/2026-11-18-ram-carrier/"
os.makedirs(ns["PICS"], exist_ok=True)
kit = ns["kit"]
Shape, gait, legs, rmat, reach = kit["Shape"], kit["gait"], kit["legs"], kit["rmat"], kit["reach"]

P = "ram_carrier"
HIP = 1.0
UPPER, FORE = 0.4, 0.4        # long brute arms
LOG_AT = (0.0, 1.3, 0.0)      # the log's joint, the middle of the log, at the model root
LOG_BACK, LOG_FRONT, LOG_R = -1.5, 1.75, 0.16   # longer now that two carry it
# The two brutes: which side of the log (s = -1 left, +1 right), where their hips stand, and the turn of their shoulders
# toward the log (the log side shoulder back, the far shoulder forward, as someone carrying a pole at their side).
BODIES = {"a": dict(s=-1.0, x=-0.7, z=0.4), "b": dict(s=1.0, x=0.7, z=-0.5)}   # 18 Nov (Yassine): a clear gap each side of the log
TWIST = 30.0


def turned(v, deg):
    a = math.radians(deg)
    x, y, z = v
    return (x * math.cos(a) + z * math.sin(a), y, -x * math.sin(a) + z * math.cos(a))


def twist(k):
    return -BODIES[k]["s"] * TWIST


def torso_at(k):
    b = BODIES[k]
    return Vector((b["x"], HIP + 0.08, b["z"]))


def shoulder(k, sign):
    """A shoulder in its torso's frame."""
    return Vector(turned((sign * 0.38, 0.54, 0.0), twist(k)))


def grips(k):
    """(hand, point in the log's frame): both hands close on wooden handles that stick out of the log toward the brute."""
    b = BODIES[k]
    near, far = ("r", "l") if b["s"] < 0 else ("l", "r")
    return [(near, Vector((b["s"] * HANDLE, 0.07, b["z"] + 0.2))), (far, Vector((b["s"] * HANDLE, 0.07, b["z"] + 0.45)))]


HANDLE = 0.36   # how far out of the log's middle the hands hold the handles


def horns(head):
    for sign in (-1.0, 1.0):   # curled ram horns, so the brutes read apart from the shield husk at play distance
        c = Vector((sign * 0.17, 0.15, -0.04))
        pts = []
        for k in range(10):
            a = 1.75 * math.pi * k / 9
            r = 0.12 * (1.0 - 0.6 * k / 9)
            pts.append(c + Vector((sign * 0.025 * a, r * math.cos(a), -r * math.sin(a))))
        for k, (a, b) in enumerate(zip(pts, pts[1:])):
            w0, w1 = 0.05 * (1 - 0.65 * k / 9), 0.05 * (1 - 0.65 * (k + 1) / 9)
            head.lathe(tuple(a), tuple(b), [(0, w0), (1, w1)], "bone_shade" if k % 2 else "bone", sides=6, smooth=False)


def build_body(k):
    q, b = f"{P}_{k}", BODIES[k]
    s = b["s"]
    hips = Shape(q + "_hips")
    hips.box((0.0, 0.0, 0.0), (0.56, 0.22, 0.36), "plate", chamfer=0.03)
    hips.prism([(-0.3, 0.0), (0.3, 0.0), (0.33, -0.38), (0.05, -0.3), (-0.33, -0.36)], 0.14, 0.19, "rag")   # torn tabard
    hips.prism([(-0.28, 0.0), (0.28, 0.0), (0.3, -0.3), (-0.3, -0.33)], -0.21, -0.16, "rag_light")
    torso = Shape(q + "_torso")
    torso.lathe((0.0, 0.05, 0.0), (0.0, 0.68, 0.0), [(0, 0.23), (0.4, 0.35), (0.8, 0.36), (1, 0.25)], "plate", sides=10)
    torso.lathe((0.0, 0.3, 0.0), (0.0, 0.36, 0.0), [(0, 0.355), (1, 0.355)], "plate_light", sides=10, smooth=False)
    torso.lathe((0.0, 0.62, 0.0), (0.0, 0.72, 0.0), [(0, 0.28), (1, 0.22)], "iron_dark", sides=8, smooth=False)   # heavy collar
    torso.lump((s * 0.36, 0.6, 0.0), 0.19, (1.15, 0.85, 1.05), "plate_light", random.Random(21))   # big pauldron on the outer side
    torso.lump((-s * 0.36, 0.6, 0.0), 0.13, (1.0, 0.8, 1.0), "plate", random.Random(22))
    torso.prism([(-0.3, 0.66), (0.3, 0.66), (0.34, 0.1), (0.1, 0.2), (-0.12, 0.05), (-0.33, 0.18)], -0.38, -0.34, "rag")   # a rag down the back
    torso.v = [turned(v, twist(k)) for v in torso.v]
    head = Shape(q + "_head")
    head.lathe((0.0, 0.0, 0.0), (0.0, 0.34, 0.0), [(0, 0.14), (0.5, 0.16), (0.85, 0.15), (1, 0.05)], "plate", sides=10)
    head.box((0.0, 0.17, 0.15), (0.2, 0.035, 0.03), "glow", chamfer=0.0)   # eyes behind the visor slit
    horns(head)
    shapes = [hips, torso, head]
    T = torso_at(k)
    piv = {q + "_hips": (b["x"], HIP, b["z"]), q + "_torso": tuple(T), q + "_head": (b["x"], HIP + 0.78, b["z"] + 0.02)}
    kids = {q + "_torso": q + "_hips", q + "_head": q + "_torso"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = Shape(f"{q}_arm_{side}")
        arm.cyl((0.0, 0.0, 0.0), (0.0, -UPPER, 0.0), 0.075, "plate", sides=8, chamfer=0.0)
        arm.lump((0.0, -UPPER, 0.0), 0.085, (1.0, 1.0, 1.0), "plate_light", random.Random(23))
        fore = Shape(f"{q}_forearm_{side}")
        fore.cyl((0.0, 0.0, 0.0), (0.0, -FORE + 0.04, 0.0), 0.068, "bone_shade", sides=8, chamfer=0.0)
        fore.lathe((0.0, -0.05, 0.0), (0.0, -0.2, 0.0), [(0, 0.085), (1, 0.08)], "iron_dark", sides=8, smooth=False)   # bracer
        fore.lump((0.0, -FORE, 0.0), 0.095, (1.0, 1.1, 1.0), "bone", random.Random(24))   # the fist
        shapes += [arm, fore]
        sh = T + shoulder(k, sign)
        piv[f"{q}_arm_{side}"] = tuple(sh)
        piv[f"{q}_forearm_{side}"] = (sh.x, sh.y - UPPER, sh.z)
        kids[f"{q}_arm_{side}"] = q + "_torso"
        kids[f"{q}_forearm_{side}"] = f"{q}_arm_{side}"
    ls, lp, lk = legs(q, HIP - 0.04, 0.17, 0.48, 0.48, 0.11, "plate", "iron_dark")   # thick legs for the load
    for side in ("l", "r"):
        kids[f"{q}_thigh_{side}"] = q + "_hips"
        lp[f"{q}_thigh_{side}"] = (lp[f"{q}_thigh_{side}"][0] + b["x"], lp[f"{q}_thigh_{side}"][1], b["z"])
        lp[f"{q}_shin_{side}"] = (lp[f"{q}_shin_{side}"][0] + b["x"], lp[f"{q}_shin_{side}"][1], b["z"])
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


def build_log():
    ram = Shape(P + "_ram")
    ram.cyl((0.0, 0.0, LOG_BACK), (0.0, 0.0, LOG_FRONT), LOG_R, "bark", sides=9, chamfer=0.0, cap_colour="cut")
    for k, z in enumerate((-1.2, -0.75, 0.25, 1.2, 1.5)):   # knots in the bark
        a = 2.1 * k
        ram.lump((LOG_R * math.cos(a), LOG_R * math.sin(a), z), 0.045, (1.0, 1.0, 1.3), "peg", random.Random(30 + k))
    for z in (-1.35, -0.25, 0.65, 1.35):   # iron bands
        ram.lathe((0.0, 0.0, z), (0.0, 0.0, z + 0.07), [(0, LOG_R + 0.018), (1, LOG_R + 0.018)], "iron_dark", sides=9, smooth=False)
    for k in BODIES:   # four wooden handles through the log, a rope collar where each goes in, a knob at the end
        sx = BODIES[k]["s"]
        for _, g in grips(k):
            ram.cyl((sx * 0.05, 0.0, g.z), (sx * (HANDLE + 0.08), 0.0, g.z), 0.04, "peg", sides=6, chamfer=0.0)
            ram.lump((sx * (HANDLE + 0.09), 0.0, g.z), 0.055, (1.0, 1.0, 1.0), "peg", random.Random(int(g.z * 100) + 5))
            ram.lathe((0.0, 0.0, g.z - 0.07), (0.0, 0.0, g.z + 0.07), [(0, LOG_R + 0.012), (0.5, LOG_R + 0.02), (1, LOG_R + 0.012)], "rope", sides=9, smooth=False)
    ram.lathe((0.0, 0.0, LOG_FRONT - 0.15), (0.0, 0.0, LOG_FRONT + 0.32),
              [(0, LOG_R + 0.025), (0.45, 0.24), (0.85, 0.235), (1, 0.17)], "iron_dark", sides=9, smooth=False)   # the iron head
    ram.lathe((0.0, 0.0, LOG_FRONT + 0.32), (0.0, 0.0, LOG_FRONT + 0.36), [(0, 0.17), (1, 0.12)], "iron", sides=9, smooth=False)   # its striking face
    for k in range(6):   # stubby spikes round the head
        a = 2 * math.pi * k / 6 + 0.3
        at = Vector((0.22 * math.cos(a), 0.22 * math.sin(a), LOG_FRONT + 0.15))
        out = Vector((math.cos(a), math.sin(a), 0.25)).normalized()
        ram.lathe(tuple(at), tuple(at + out * 0.12), [(0, 0.045), (1, 0)], "iron", sides=4, smooth=False)
    return ram


def build_ram_carrier():
    shapes, piv, kids = [build_log()], {P + "_ram": LOG_AT}, {}
    for k in BODIES:
        s2, p2, k2 = build_body(k)
        shapes += s2
        piv.update(p2)
        kids.update(k2)
    return shapes, piv, kids


def rot(moves):
    """A pose list as (rotation, move) in the game's axes, the way build_oak.game_matrix reads it."""
    R, t = Matrix.Identity(3), Vector((0.0, 0.0, 0.0))
    for m in moves:
        if m[0] in ("rx", "ry"):
            R = R @ rmat(m[0], m[1])
        elif m[0] == "rz":
            a = math.radians(m[1])
            R = R @ Matrix(((math.cos(a), -math.sin(a), 0), (math.sin(a), math.cos(a), 0), (0, 0, 1)))
        elif m[0] == "move":
            t += Vector(m[1])
    return R, t


def hold(pose):
    """Puts every hand on its grip: the log's place from its pose, each torso's place from its hips and torso pose, then the
    kit's reach search for the shoulder and elbow turns, in the torso's own frame."""
    pose = dict(pose)
    Rr, tr = rot(pose.get(P + "_ram", []))
    for k in BODIES:
        q, b = f"{P}_{k}", BODIES[k]
        H, T = Vector((b["x"], HIP, b["z"])), torso_at(k)
        Rh, th = rot(pose.get(q + "_hips", []))
        Rt, tt = rot(pose.get(q + "_torso", []))
        O = H + th + Rh @ ((T - H) + tt)
        R = Rh @ Rt
        for side, g in grips(k):
            G = Vector(LOG_AT) + tr + Rr @ g
            target = R.transposed() @ (G - O)
            best = reach(shoulder(k, -1.0 if side == "l" else 1.0), UPPER, FORE, target)
            if best is None:
                raise SystemExit("%s %s hand cannot reach its grip at %s" % (k, side, tuple(round(c, 2) for c in target)))
            d, a, bb, e = best
            if d > 0.06:
                print("WARNING", LABEL_NOW, k, side, "hand misses its grip by", round(d, 3))
            pose[f"{q}_arm_{side}"] = [("ry", float(a)), ("rx", float(bb))]
            pose[f"{q}_forearm_{side}"] = [("rx", float(e))]
    return pose


def both(hips=((0.0, 0.0, 0.0), 0.0), torso=0.0, head=0.0, thigh_l=0.0, shin_l=0.0, thigh_r=0.0, shin_r=0.0, lag=None):
    """The same body pose on both brutes, so they stay in step; lag gives b its own torso and head when it trails a."""
    pose = {}
    for k in BODIES:
        q = f"{P}_{k}"
        tr, hd = (lag if (lag and k == "b") else (torso, head))
        pose[q + "_hips"] = [("move", hips[0]), ("rz", hips[1])]
        pose[q + "_torso"] = [("rx", tr)]
        pose[q + "_head"] = [("rx", hd)]
        pose[q + "_thigh_l"], pose[q + "_shin_l"] = [("rx", thigh_l)], [("rx", shin_l)]
        pose[q + "_thigh_r"], pose[q + "_shin_r"] = [("rx", thigh_r)], [("rx", shin_r)]
    return pose


WALK_T = 1.5
LABEL_NOW = "walk"


def walk(t):
    ph = 2 * math.pi * t / WALK_T
    pose = {}
    for k in BODIES:   # in step: both lead with the same foot
        q = f"{P}_{k}"
        g = gait(q, t, WALK_T, 17.0, 32.0, 0.0, ())
        pose.update(g)
        pose[q + "_hips"] = [("move", (0.0, -0.02 * abs(math.sin(ph)), 0.0)), ("rz", 3.0 * math.sin(ph))]
        pose[q + "_torso"] = [("rx", 5.0)]
        pose[q + "_head"] = [("rx", -4.0)]
    pose[P + "_ram"] = [("move", (0.0, -0.03 * abs(math.sin(ph)), 0.0)), ("rz", 2.0 * math.sin(ph))]
    return hold(pose)


def blow():
    """Rest, a short step back, the ram swung back, the run in together, the head on the wall, the recoil."""
    frames = []
    def add(label, body, ram_move, ram_rx):
        global LABEL_NOW
        LABEL_NOW = label
        pose = dict(body)
        pose[P + "_ram"] = [("move", ram_move), ("rx", ram_rx)]
        frames.append((label, hold(pose)))
    add("rest", both(), (0.0, 0.0, 0.0), 0.0)
    add("step back", both(((0.0, -0.04, -0.6), 0.0), -6.0, 4.0, -10.0, 8.0, 30.0, 24.0), (0.0, 0.0, -0.6), 0.0)   # 18 Nov (Yassine): a bigger step back
    add("ram back", both(((0.0, -0.08, -0.85), 0.0), -14.0, 10.0, -18.0, 16.0, 30.0, 28.0, lag=(-10.0, 6.0)), (0.0, 0.08, -1.17), -5.0)
    add("run in", both(((0.0, -0.04, 0.35), 0.0), 22.0, -10.0, -42.0, 22.0, 32.0, 50.0), (0.0, -0.02, 0.42), 0.0)
    add("head lands", both(((0.0, -0.1, 0.65), 0.0), 32.0, -22.0, -52.0, 42.0, 40.0, 6.0, lag=(28.0, -16.0)), (0.0, -0.05, 0.82), 4.0)
    add("recoil", both(((0.0, -0.06, 0.48), 0.0), 12.0, 12.0, -36.0, 30.0, 26.0, 10.0), (0.0, 0.0, 0.6), -4.0)
    return frames


# ---- the stage, borrowed from build_enemies with three changes: the shield husk stands where the stand-in stood, the
# blow lands on a real plank wall piece instead of a post, and the labels say so.

def shield_husk_beside(model, clip, size, tint, x, lift, yaw, share=0.4):
    shapes, piv, kids = kit["build_shield_husk"]()
    obs = ns["make_model"](shapes, piv, kids, MAT)
    for o in obs:
        o.name = "Skeleton_" + o.name   # build_enemies measures the stand-in's height by this prefix
    h, copies = ns["place"](obs, {}, x, lift, yaw, 1.0, True, "Skeleton_shield_husk")
    return bpy.context.scene.frame_current, obs + [h] + list(copies.values())


def wall_at(mat, tip, fwd, top=None):
    """A fresh plank wall piece across the way, its near face where the ram's head is, standing on the ground."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=WALLS + "wall_plank.glb")
    new = [o for o in bpy.data.objects if o not in before]
    keep = [o for o in new if o.type == "MESH" and o.name.startswith("wall_plank_hurt")]
    for o in new:
        if o not in keep and o.type == "MESH":
            o.hide_render = True
    piece = keep[0]
    piece.parent = None
    bpy.context.view_layer.update()
    side = Vector((fwd.y, -fwd.x, 0.0))
    turn = math.atan2(fwd.y, fwd.x)
    piece.rotation_euler = (0.0, 0.0, turn)   # its 1 m length across the way the brute faces
    piece.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()
    pts = [piece.matrix_world @ v.co for v in piece.data.vertices]
    near = min(p.dot(fwd) for p in pts)
    mid_side = (min(p.dot(side) for p in pts) + max(p.dot(side) for p in pts)) / 2
    low = min(p.z for p in pts)
    # the farthest point is a spike tip; the striking face sits 0.1 behind it, so the wall comes that much closer
    shift = fwd * (tip.dot(fwd) - near - 0.14) + side * (tip.dot(side) - mid_side)
    piece.location = (shift.x, shift.y, -low)
    bpy.context.view_layer.update()
    top_z = max((piece.matrix_world @ v.co).z for v in piece.data.vertices)
    print("wall from 0 to", round(top_z, 2), "m, head at", round(tip.z, 2), "m")
    return piece


def relabel(src, out, y, items):
    items = [(NAMES[0] if n.startswith("now") else (NAMES[1] if n == "new" else n), x) for n, x in items]
    LABEL(src, out, y, items)


LABEL = ns["label"]
NAMES = ("shield husk (it replaces)", "ram carrier")
ns["stand_in_fbx"] = ns["stand_in"]   # kept for scripts that borrow this stage and want the old stand-in
ns["stand_in"] = shield_husk_beside
ns["target_post"] = wall_at
ns["label"] = relabel
sc, cam = ns["stage"]()
MAT = kit["bo"].material("creature", kit["palette"]())

def blow_row(obs, frames, opts, path):
    """The last blow frames side by side; the wall stands where the head lands and stays there for the recoil."""
    made, items, wall_off = [], [], None
    x0, step = 200.0, opts["step"]
    for i, (lab, pose) in enumerate(frames):
        h, copies = ns["place"](obs, pose, x0 + i * step, 0.0, opts["side_yaw"], 1.0, True, P)
        made += [h] + list(copies.values())
        items.append((lab, x0 + i * step))
        if lab == "head lands":
            tip, fwd = ns["far_point"](copies, "_ram", h)
            made.append(wall_at(MAT, tip, fwd))
            wall_off = tip - h.location
            print("head lands at", tuple(round(c, 2) for c in wall_off), "from the pair's root (blender axes)")
        elif wall_off is not None:
            made.append(wall_at(MAT, h.location + wall_off, fwd))
    mid = x0 + step * (len(frames) - 1) / 2 + 1.0   # room for the wall on the right
    ns["aim"](cam, ns["game_to_blender"]((mid, opts["attack_high"], 0.0)), opts["attack_far"], opts["attack_pitch"], 0.0)
    bpy.context.view_layer.update()
    ns["shoot"](sc, path)
    relabel(path, path, 16, [(lab, ns["pixel_x"](sc, cam, Vector(ns["game_to_blender"]((x, 0, 0))))) for lab, x in items])
    ns["hide"](made)
    return path


def start_line(holder):
    """A pale line on the ground across the pair's start spot, so a step back or a run in shows against it."""
    s = Shape("start_line")
    s.box((0.0, 0.0, 0.0), (2.8, 0.02, 0.14), "rope", chamfer=0.0)
    ob = s.object(MAT)
    bpy.context.view_layer.update()
    ob.location = (holder.location.x, holder.location.y, 0.012)   # on the ground, whatever height the frame was planted at
    ob.rotation_euler = holder.rotation_euler
    return ob


if __name__ == "__main__":   # build_giant_skeleton.py borrows the stage above without running this
    import subprocess
    PLACE = ns["place"]

    def place_with_line(obs, pose, x, *a, **k):
        h, copies = PLACE(obs, pose, x, *a, **k)
        if x >= 100.0:   # the blow rows only
            start_line(h)
        return h, copies
    ns["place"] = place_with_line
    obs = ns["make_model"](*build_ram_carrier(), MAT)
    if os.environ.get("ENEMY_EXPORT"):   # ENEMY_EXPORT=1: write Art/Feel/enemies/ram_carrier.glb and stop
        exec(open(HERE + "export_enemy.py").read(), globals())
        export_enemy(obs, "ram_carrier")
        raise SystemExit(0)
    frames = [("%.2f s" % t, walk(t)) for t in (0.0, 0.375, 0.75, 1.125)]
    hits = blow()
    opts = dict(size=1.0, lift=0.0, plant=True, hit="_ram", gap=2.2, high=0.95, far=9.5, step=5.0, side_yaw=65.0, side_far=24.0,
                side_pitch=12.0, attack_high=1.1, side_high=1.0, attack_far=21.0, attack_pitch=14.0)
    ns["target_post"] = lambda *a, **k: bpy.data.objects.new("no_wall", None)   # the first three blow frames hit nothing yet
    enemy = ("ram_carrier", obs, ("shield_husk", None, 1.0, None), walk(0.375), frames, "walk", [(l, p, 0.0) for l, p in hits[:3]], opts)
    ns["picture"](sc, cam, MAT, enemy)
    pics = ns["PICS"]
    row4 = blow_row(obs, hits[3:], opts, pics + "ram_carrier_row4.png")
    out = pics + "ram_carrier.png"
    subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", out] + [pics + "ram_carrier_row%d.png" % n for n in (1, 2, 3)] + [row4], check=True)
    print("PICTURE", out)
