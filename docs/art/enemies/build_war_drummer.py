"""The war drummer (art, 26 Nov, card new-monsters-models; his pick on FTT-158: "skeleton ... the drummer with 2 drums";
monsters near it go faster and hit harder). An upright bone soldier in a dented iron cap with a red plume, two drums slung
on straps in front of its belly, a bone drumstick in each fist, and a tall pole on its back with a red war rag high above the pack, so the player
can find it in the middle of the pack (the ballista's job). It beats left, right with its steps as it marches.

Parts (game axes: x right, y up, z forward; origin on the ground under the hips), every moving part at its own joint:
  war_drummer_hips (root)  _torso  _head  _jaw  _drums (both drums and their straps, a child of the torso)  _banner (on the back)
  _arm_l/_r (shoulder)  _forearm_l/_r (elbow)  _stick_l/_r (the drumstick at the wrist; it turns there)
  _thigh_l/_r  _shin_l/_r
Every beat is solved, not guessed: the arm and wrist are searched so the stick's knob lands on the middle of its drum's
skin; the miss is printed and kept in the pose table's notes.
Poses: walk_0..7 (one march stride, a beat on each footfall: left drum on the left foot, right on the right),
war_raises, war_beats, war_roars (both sticks high, both down on the drums, head back: its attack or its rally).

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_war_drummer.py
Pictures go to docs/playtest/2026-11-26-new-monsters/. ENEMY_EXPORT=1 writes Art/Feel/enemies/war_drummer.glb instead.
"""
import math
import os
import random
import subprocess

exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/enemies/new_monster.py").read(), globals())

P = "war_drummer"
PICS = REPO + "/docs/playtest/2026-11-26-new-monsters/"
os.makedirs(PICS, exist_ok=True)
HIP = 0.78
TORSO_AT = (0.0, HIP + 0.04, 0.0)
SHOULDER_Y, SHOULDER_X = 0.46, 0.19     # above the torso joint
UPPER, FORE, STICK = 0.28, 0.25, 0.34
DRUM_R, DRUM_H, DRUM_TILT = 0.13, 0.17, 28.0    # radius, depth, the skin tipped toward the drummer by so many degrees
DRUM_C = {"l": (-0.17, 0.12, 0.25), "r": (0.17, 0.12, 0.25)}   # each drum's middle, in the torso's frame from its joint
BANNER_TOP = 1.65     # the pole's tip above its joint on the back (1.15 until 26 Nov evening; his ask on FTT-212: raised so the
                      # banner stands clearly above a crowd of runners)
DRAWN = 1.2           # the scale the game draws it at: half the shield giant's height (his ask on FTT-212; measured 26 Nov: giant 4.0 m
                      # to the horns, the drummer 1.84 m to the plume at 1.1, 2.0 m at 1.2; a runner is 1.08 m)


def drum_axis():
    a = math.radians(DRUM_TILT)
    return (0.0, math.cos(a), -math.sin(a))     # the skin's normal: up, leaning back toward the body


def skin(side):
    """The middle of a drum's skin, in the torso's (and the drums part's) frame."""
    c, n = DRUM_C[side], drum_axis()
    return tuple(c[i] + n[i] * (DRUM_H / 2 + 0.018) for i in range(3))


def build():
    p = P
    rng = random.Random(5)
    hips = Shape(p + "_hips")
    hips.lump((0.0, 0.0, 0.0), 0.1, (1.5, 0.7, 0.9), "bone_shade", rng)
    for z in (0.09, -0.1):                                   # a red war kilt, front and back flaps
        hips.prism([(-0.15, 0.03), (0.15, 0.03), (0.13, -0.24), (0.04, -0.17), (-0.03, -0.26), (-0.14, -0.15)], z, z + 0.014, "pot_red")
    hips.lathe((0.0, -0.01, 0.0), (0.0, 0.05, 0.0), [(0, 0.15), (1, 0.15)], "frame", sides=8, smooth=False)   # its belt
    body = Shape(p + "_torso")
    body.cyl((0.0, 0.0, -0.06), (0.0, 0.48, -0.06), 0.03, "bone", sides=6, chamfer=0.0)
    ribs(body, (0.0, 0.3, 0.02), 0.3, 0.24, 0.2, 4)
    body.beam((-SHOULDER_X, SHOULDER_Y - 0.03, -0.04), (SHOULDER_X, SHOULDER_Y - 0.03, -0.04), 0.04, "bone")   # collar bones
    body.cyl((0.0, 0.46, -0.05), (0.0, 0.56, -0.02), 0.024, "bone", sides=6, chamfer=0.0)
    for sx in (-1.0, 1.0):                                   # iron shoulder plates
        body.lump((sx * SHOULDER_X, SHOULDER_Y + 0.02, -0.04), 0.075, (1.0, 0.55, 1.0), "iron_dark", rng)
    drums = Shape(p + "_drums")
    n = drum_axis()
    for side, c in DRUM_C.items():
        a = tuple(c[i] - n[i] * DRUM_H / 2 for i in range(3))
        b = tuple(c[i] + n[i] * DRUM_H / 2 for i in range(3))
        drums.lathe(a, b, [(0, DRUM_R * 0.92), (0.5, DRUM_R), (1, DRUM_R * 0.92)], "pot_red", sides=12, smooth=False)   # the shell
        drums.lathe(tuple(b[i] + n[i] * 0.012 for i in range(3)), tuple(b[i] + n[i] * 0.018 for i in range(3)), [(0, DRUM_R * 0.9), (1, DRUM_R * 0.9)],
                    "bone", sides=12, smooth=False)   # the skin, just above the top hoop so it shows
        for at in (a, b):                                    # iron hoops
            drums.lathe(tuple(at[i] - n[i] * 0.012 for i in range(3)), tuple(at[i] + n[i] * 0.012 for i in range(3)),
                        [(0, DRUM_R * 0.97), (1, DRUM_R * 0.97)], "iron_dark", sides=12, smooth=False)
        # the lacing: a zigzag of cord between the hoops round the shell
        u = (1.0, 0.0, 0.0)
        v = (0.0, n[2], -n[1])
        pts = []
        for k in range(13):
            t = 2 * math.pi * k / 12
            d = tuple(u[i] * math.cos(t) * DRUM_R * 1.02 + v[i] * math.sin(t) * DRUM_R * 1.02 for i in range(3))
            end = a if k % 2 else b
            pts.append(tuple(end[i] + d[i] for i in range(3)))
        for q0, q1 in zip(pts, pts[1:]):
            drums.beam(q0, q1, 0.008, "rope")
    for sx in (-1.0, 1.0):                                   # the straps from the drums up over the shoulders
        drums.beam((sx * 0.2, 0.12, 0.17), (sx * 0.12, SHOULDER_Y + 0.06, 0.03), 0.016, "rag")     # dark leather, not to be read as a stick
        drums.beam((sx * 0.12, SHOULDER_Y + 0.06, 0.03), (sx * 0.1, 0.12, -0.13), 0.016, "rag")
    drums.beam((-0.06, 0.1, 0.2), (0.06, 0.1, 0.2), 0.03, "frame")    # the bar joining the two drums
    skull(drums, (0.0, 0.1, 0.26), 0.05, eyes=False, jaw=True)          # a small skull on the bar
    banner = Shape(p + "_banner")                            # a pole on the back with a red war rag, high above the pack
    top = BANNER_TOP
    banner.cyl((0.0, -0.25, 0.0), (0.0, top - 0.1, 0.0), 0.022, "frame", sides=6, chamfer=0.0)
    banner.lathe((0.0, top - 0.1, 0.0), (0.0, top, 0.0), [(0, 0.03), (1, 0.0)], "iron", sides=4, smooth=False)
    banner.prism([(0.0, top - 0.13), (0.0, top - 0.53), (0.3, top - 0.55), (0.24, top - 0.43), (0.34, top - 0.33), (0.26, top - 0.25),
                  (0.36, top - 0.13)], -0.008, 0.008, "pot_red")
    skull(banner, (0.03, top - 0.03, 0.0), 0.045, eyes=False, jaw=False)
    head = Shape(p + "_head")
    skull(head, (0.0, 0.05, 0.05), 0.11, jaw=False)
    head.lathe((0.0, 0.08, 0.04), (0.0, 0.2, 0.03), [(0, 0.125), (0.6, 0.11), (1, 0.03)], "iron_dark", sides=8, smooth=False)  # dented cap
    head.lathe((0.0, 0.06, 0.04), (0.0, 0.09, 0.04), [(0, 0.135), (1, 0.135)], "iron", sides=8, smooth=False)                  # its rim
    head.lathe((0.0, 0.19, 0.0), (0.0, 0.33, -0.12), [(0, 0.03), (0.5, 0.045), (1, 0.0)], "pot_red", sides=5, smooth=False)    # plume
    head.box((0.0, 0.03, 0.155), (0.17, 0.025, 0.01), "pot_red", chamfer=0.0)    # a red war paint stripe across the eyes
    jaw = Shape(p + "_jaw")
    jaw.box((0.0, -0.02, 0.07), (0.13, 0.035, 0.12), "bone_shade", chamfer=0.01)
    shapes = [hips, body, drums, banner, head, jaw]
    ny = SHOULDER_Y + 0.12
    piv = {p + "_hips": (0.0, HIP, 0.0), p + "_torso": TORSO_AT, p + "_drums": TORSO_AT,
           p + "_banner": (0.12, TORSO_AT[1] + 0.3, -0.18), p + "_head": (0.0, TORSO_AT[1] + ny, 0.0),
           p + "_jaw": (0.0, TORSO_AT[1] + ny - 0.03, 0.03)}
    kids = {p + "_torso": p + "_hips", p + "_drums": p + "_torso", p + "_banner": p + "_torso", p + "_head": p + "_torso",
            p + "_jaw": p + "_head"}
    for side, sx in (("l", -1.0), ("r", 1.0)):
        arm = limb(f"{p}_arm_{side}", UPPER, 0.026, "bone")
        fore = limb(f"{p}_forearm_{side}", FORE, 0.022, "bone")
        fore.lump((0.0, -FORE - 0.01, 0.0), 0.04, (1.0, 1.1, 1.1), "bone_shade", random.Random(61))     # the fist
        stick = Shape(f"{p}_stick_{side}")      # a thigh bone for a stick, held in the fist and pointing forward
        stick.cyl((0.0, 0.0, -0.05), (0.0, 0.0, STICK - 0.04), 0.014, "bone", sides=6, chamfer=0.0)
        stick.lump((0.0, 0.0, STICK - 0.02), 0.035, (1.0, 1.0, 1.1), "bone_shade", random.Random(62))   # the knob that beats
        stick.lump((0.0, 0.0, -0.06), 0.022, (1.0, 1.0, 1.0), "bone_shade", random.Random(63))
        shapes += [arm, fore, stick]
        sh = (sx * SHOULDER_X, TORSO_AT[1] + SHOULDER_Y, -0.04)
        piv[f"{p}_arm_{side}"] = sh
        piv[f"{p}_forearm_{side}"] = (sh[0], sh[1] - UPPER, sh[2])
        piv[f"{p}_stick_{side}"] = (sh[0], sh[1] - UPPER - FORE - 0.01, sh[2])
        kids[f"{p}_arm_{side}"] = p + "_torso"
        kids[f"{p}_forearm_{side}"] = f"{p}_arm_{side}"
        kids[f"{p}_stick_{side}"] = f"{p}_forearm_{side}"
    ls, lp, lk = legs(p, HIP, 0.1, 0.38, 0.37, 0.03, "bone", "bone_shade")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


shapes, piv, kids = build()
KP = {}
exec(open(HERE + "key_points.py").read(), KP)


def knob(pose, side):
    return KP["point"](piv, kids, pose, f"{P}_stick_{side}", (0.0, 0.0, STICK - 0.02))


def target(pose, side, up=0.0, back=0.0):
    """The skin's middle of this side's drum in this pose, raised by up along the skin's normal and pulled back toward the body."""
    s = list(skin(side))
    n = drum_axis()
    s = [s[i] + n[i] * up for i in range(3)]
    s[2] -= back
    return KP["point"](piv, kids, pose, f"{P}_drums", s)


def solve(pose, side, goal, start=None):
    """Shoulder (ry then rx), elbow (rx, folding forward only) and wrist (rx) that put the stick's knob on the goal, the stick
    sloping gently down onto the skin (its knob about 13 cm below the fist). A coarse grid, then a local search halving the step."""
    sign = -1.0 if side == "l" else 1.0

    def moves(a, b, e, w):
        return {f"{P}_arm_{side}": [("ry", sign * a), ("rx", b)], f"{P}_forearm_{side}": [("rx", e)], f"{P}_stick_{side}": [("rx", w)]}

    def cost(q):
        a, b, e, w = q
        if not (-40 <= a <= 60 and -140 <= b <= 40 and -140 <= e <= 0 and -70 <= w <= 70):
            return 9.0
        tp = {**pose, **moves(a, b, e, w)}
        k = knob(tp, side)
        fist = KP["point"](piv, kids, tp, f"{P}_stick_{side}", (0.0, 0.0, 0.0))
        d = math.dist(k, goal)
        drop = fist[1] - k[1]                       # a drummer's stick slopes gently down to the skin, about 25 degrees
        return d + 0.3 * abs(drop - 0.13) + 0.0004 * abs(w)
    if start is None:
        best = min(((a, b, e, w) for a in range(-30, 61, 15) for b in range(-120, 31, 15) for e in range(-120, 1, 15) for w in range(-60, 61, 30)),
                   key=cost)
    else:
        best = start
    step = 8.0
    while step > 0.25:
        moved = True
        while moved:
            moved = False
            for i in range(4):
                for d in (-step, step):
                    q = list(best)
                    q[i] += d
                    if cost(q) < cost(best) - 1e-6:
                        best, moved = tuple(q), True
        step /= 2
    a, b, e, w = best
    tp = {**pose, **moves(a, b, e, w)}
    return moves(a, b, e, w), math.dist(knob(tp, side), goal), best


WALK_T = 1.1          # one march stride: two steps, two beats
SPEED = 1.5           # metres a second (the pack's pace is the rules' business; this is only how the legs were drawn)
LIFT = 0.3            # how high a knob rises above its skin between beats
MISS = {}


def body(t):
    ph = 2 * math.pi * t / WALK_T
    pose = gait(P, t, WALK_T, 24.0, 40.0, 0.0, ())
    pose[P + "_hips"] = [("rz", 3.0 * math.sin(ph)), ("move", (0.0, 0.02 * abs(math.cos(ph)), 0.0))]
    pose[P + "_torso"] = [("rx", 4.0), ("ry", 6.0 * math.sin(ph))]
    pose[P + "_drums"] = [("rx", 3.0 * math.cos(2 * ph))]
    pose[P + "_banner"] = [("rz", 4.0 * math.sin(ph + 0.6)), ("rx", -3.0 + 2.0 * math.cos(2 * ph))]
    pose[P + "_head"] = [("rx", -4.0 + 4.0 * math.cos(2 * ph)), ("ry", -5.0 * math.sin(ph))]
    pose[P + "_jaw"] = [("rx", 4.0 + 10.0 * max(0.0, math.cos(2 * ph)))]
    return pose


SEEDS = {}


def walk(t, name=None):
    """The legs march; each stick beats its own drum on its own footfall (left at t 0, right half a stride later) and rises
    between, its knob solved onto the skin."""
    pose = body(t)
    for side, beat in (("l", 0.0), ("r", 0.5)):
        u = ((t / WALK_T - beat) % 1.0)          # 0 at this side's beat
        up = LIFT * (1 - math.cos(2 * math.pi * u)) / 2
        goal = target(pose, side, up=up, back=0.12 * up / LIFT)
        moves, miss, q = solve(pose, side, goal, SEEDS.get(side))
        if miss > 0.01:                          # stuck in a poor fold from the last pose: search the whole range again
            moves, miss, q = min((solve(pose, side, goal, SEEDS.get(side)), solve(pose, side, goal, None)), key=lambda r: r[1])
        SEEDS[side] = q
        pose.update(moves)
        if name and u < 1e-6:
            MISS["%s_%s" % (name, side)] = round(miss, 3)
    return pose


def war():
    """Its attack or rally: both sticks high, both down on the drums at once, then the head thrown back roaring."""
    stand = {P + "_thigh_l": [("rx", -12.0)], P + "_shin_l": [("rx", 8.0)], P + "_thigh_r": [("rx", 10.0)], P + "_shin_r": [("rx", 6.0)]}
    out = []
    for lab, up, extra in (("raises", 0.55, {P + "_torso": [("rx", -12.0)], P + "_head": [("rx", -10.0)], P + "_jaw": [("rx", 15.0)]}),
                           ("beats", 0.0, {P + "_torso": [("rx", 14.0)], P + "_head": [("rx", 8.0)], P + "_jaw": [("rx", 30.0)]}),
                           ("roars", 0.25, {P + "_torso": [("rx", -6.0)], P + "_head": [("rx", -30.0)], P + "_jaw": [("rx", 40.0)]})):
        pose = {**stand, **extra}
        for side in ("l", "r"):
            moves, miss, _ = solve(pose, side, target(pose, side, up=up, back=0.25 * up), None)
            pose.update(moves)
            if up == 0.0:
                MISS["war_%s_%s" % (lab, side)] = round(miss, 3)
        out.append((lab, pose))
    return out


# ---------------------------------------------------------------- build, table, export
sc, cam, MAT = stage()
obs = ns["make_model"](shapes, piv, kids, MAT)
print("parts:", sorted(o.name for o in obs))
poses = {}
for i in range(8):
    poses["walk_%d" % i] = walk(i * WALK_T / 8, "walk_%d" % i)
for lab, pose in war():
    poses["war_" + lab] = pose
print("beat misses (m):", MISS)
notes = {"walk": "walk_0..7 over one stride of %.2f s at %.1f m a second; the left stick hits the left drum at walk_0 (left foot down), the right "
                 "stick the right drum at walk_4" % (WALK_T, SPEED),
         "walk_period_s": WALK_T, "speed_m_s": SPEED, "beats": {"l": "walk_0", "r": "walk_4"},
         "war_order": ["raises", "beats", "roars"], "war_timing_s": {"raises": 0.35, "beats": 0.12, "roars": 0.5, "back_to_walk": 0.35},
         "war": "the attack or the rally: both sticks up, both down on the drums (the moment of the sound and of the rally's ring), the head back",
         "knob_miss_m": MISS,
         "size": "built about 1.75 m to the plume, 2.55 m to the banner's top; drawn at scale %.1f it is half the shield giant's height "
                 "(about 2.0 m to the plume, the giant 4.0 m to the horns) and its banner tops the runners (1.1 m) by about 2 m" % DRAWN}
points = {"knob_l": (P + "_stick_l", (0.0, 0.0, STICK - 0.02)), "knob_r": (P + "_stick_r", (0.0, 0.0, STICK - 0.02)),
          "skin_l": (P + "_drums", skin("l")), "skin_r": (P + "_drums", skin("r")), "banner_top": (P + "_banner", (0.03, BANNER_TOP - 0.03, 0.0)),
          "head": (P + "_head", (0.0, 0.05, 0.05))}
table(P, piv, kids, poses, notes, points)
export_if_asked(obs, P)

# ---------------------------------------------------------------- pictures
shots = [beside_pack(sc, cam, obs, poses["walk_2"], P, PICS, "war drummer", DRAWN),
         four_sides(sc, cam, obs, poses["walk_2"], P, PICS, high=1.0, far=4.6)]
shots.append(frames(sc, cam, obs, MAT, [("walk %d%s" % (i, {0: ", left beat", 4: ", right beat"}.get(i, "")), poses["walk_%d" % i]) for i in range(0, 8, 2)],
                    P, PICS, "walk", high=1.0, far=8.0, step=1.4, yaw=90.0, pitch=8.0, width=1600, tall=560))
shots.append(frames(sc, cam, obs, MAT, [("walk %d%s" % (i, {0: ", left beat", 4: ", right beat"}.get(i, "")), poses["walk_%d" % i]) for i in range(0, 8, 2)],
                    P, PICS, "beat", high=1.05, far=7.4, step=1.3, yaw=150.0, pitch=25.0, width=1600, tall=560))
shots.append(frames(sc, cam, obs, MAT, [("war " + lab, poses["war_" + lab]) for lab in ("raises", "beats", "roars")],
                    P, PICS, "war", high=1.05, far=6.6, step=1.3, yaw=150.0, pitch=20.0, width=1400, tall=560))
sheet = PICS + P + "_sheet.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", sheet] + shots, check=True)
print("PICTURE", sheet)
