"""The skeleton catapult (feel, 18 Nov, design's job for Yassine): a slow wood and bone catapult on four wheels, pushed from
behind by a crew of two small skeletons (the runner's body). The throwing arm turns on a real axle held between two uprights
and bound with twisted rope; pulled back it lies low over the cart's tail, thrown it swings up and stops hard against a padded
cross bar. Pictures only: the shield husk beside it for size at the game's camera, the push over several frames (wheels turn),
then stop, arm pulled back, the swing and the throw with the rock in flight.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_skeleton_catapult.py
Pictures go to docs/playtest/2026-11-18-skeleton-catapult/.

Parts (axes as the creature kit: x right, y up, z forward), each named skeleton_catapult_<part>:
- cart: the frame, uprights, stop bar, push bar and bone dressing (the model's root part)
- wheel_fl, wheel_fr, wheel_bl, wheel_br: each turns about x at its hub
- arm: joint on the axle at (0, 1.25, 0.2); rx turns it, about -15 loaded, -26 pulled back, +95 against the stop bar
- rock: a child of the arm, sitting in the skull cup at its end; hidden when thrown, world draws the flying rock
- crew_a_* and crew_b_*: the runner's parts (hips, torso, head, jaw, arm, forearm, thigh, shin) for each skeleton
"""
import math
import os
import random

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
g = {"__file__": HERE + "build_ram_carrier.py", "__name__": "ram_stage"}
exec(compile(open(HERE + "build_ram_carrier.py").read(), HERE + "build_ram_carrier.py", "exec"), g)
ns, kit = g["ns"], g["kit"]
Shape, gait, reach, skull = kit["Shape"], kit["gait"], kit["reach"], kit["skull"]
g["NAMES"] = ("shield husk (for size)", "skeleton catapult")
P = "skeleton_catapult"

PIVOT = Vector((0.0, 1.25, 0.2))   # the arm's axle
ARM_LONG = 1.3
WHEEL_R = 0.38
WHEELS = {"fl": (-0.74, 0.75), "fr": (0.74, 0.75), "bl": (-0.74, -0.75), "br": (0.74, -0.75)}
BAR = (0.75, -1.5)                 # the push bar: height, z
CREW = {"a": -0.38, "b": 0.38}     # the crew's x
CREW_Z = -2.1


def build_cart():
    s = Shape(P + "_cart")
    for x in (-0.55, 0.55):   # the two side beams and the axle blocks under them
        s.box((x, 0.5, -0.05), (0.16, 0.16, 2.3), "frame", chamfer=0.02)
        for z in (0.75, -0.75):
            s.box((x, 0.4, z), (0.2, 0.12, 0.24), "peg", chamfer=0.01)
    for z in (1.0, 0.2, -1.0):   # cross beams
        s.box((0.0, 0.5, z), (1.26, 0.12, 0.14), "frame", chamfer=0.02)
    s.box((0.0, 0.56, -0.4), (0.95, 0.04, 0.9), "plank", chamfer=0.0)   # a plank floor at the tail, under the loaded cup
    for x in (-0.32, 0.32):   # the uprights holding the axle, braced fore and aft
        s.beam((x, 0.5, PIVOT.z), (x, PIVOT.y + 0.12, PIVOT.z), 0.13, "frame")
        s.beam((x, 0.55, PIVOT.z + 0.6), (x, PIVOT.y - 0.1, PIVOT.z + 0.05), 0.08, "peg")
        s.beam((x, 0.55, PIVOT.z - 0.55), (x, PIVOT.y - 0.1, PIVOT.z - 0.05), 0.08, "peg")
    s.cyl((-0.42, PIVOT.y, PIVOT.z), (0.42, PIVOT.y, PIVOT.z), 0.045, "iron_dark", sides=8, chamfer=0.0)   # the axle
    for x in (-0.2, 0.2):   # twisted rope bundles on the axle, the catapult's spring
        s.lathe((x - 0.09, PIVOT.y, PIVOT.z), (x + 0.09, PIVOT.y, PIVOT.z), [(0, 0.09), (0.5, 0.12), (1, 0.09)], "rope", sides=8, smooth=False)
    stop_y, stop_z = 2.0, 0.42
    for x in (-0.45, 0.45):   # the front posts and the stop bar the arm hits
        s.beam((x, 0.55, 1.0), (x, stop_y + 0.08, stop_z), 0.1, "frame")
    s.cyl((-0.52, stop_y, stop_z), (0.52, stop_y, stop_z), 0.07, "frame", sides=8, chamfer=0.0)
    s.lathe((-0.18, stop_y, stop_z), (0.18, stop_y, stop_z), [(0, 0.11), (1, 0.11)], "rag", sides=8, smooth=False)   # its pad
    for x in (-0.4, 0.4):   # the push bar on two handles at the tail
        s.beam((x, 0.5, -1.15), (x, BAR[0], BAR[1]), 0.06, "peg")
    s.cyl((-0.5, BAR[0], BAR[1]), (0.5, BAR[0], BAR[1]), 0.045, "frame", sides=6, chamfer=0.0)
    # bone dressing: a skull nailed on the front, rib arches along the sides, horns on the front posts
    skull(s, (0.0, 0.72, 1.12), 0.14, jaw=True)
    for x in (-0.64, 0.64):
        for k in range(4):
            z = -0.8 + k * 0.45
            sx = 1.0 if x > 0 else -1.0
            a, b, c = (x, 0.58, z - 0.16), (x + sx * 0.1, 0.82, z), (x, 0.58, z + 0.16)
            s.beam(a, b, 0.03, "bone")
            s.beam(b, c, 0.03, "bone")
    for x in (-0.45, 0.45):
        sx = 1.0 if x > 0 else -1.0
        s.lathe((x, stop_y + 0.05, stop_z), (x + sx * 0.18, stop_y + 0.32, stop_z - 0.08), [(0, 0.05), (1, 0)], "bone", sides=5, smooth=False)
    return s


def build_wheel(k):
    w = Shape(f"{P}_wheel_{k}")
    side = 1.0 if WHEELS[k][0] > 0 else -1.0
    w.cyl((-0.07, 0.0, 0.0), (0.07, 0.0, 0.0), WHEEL_R, "frame", sides=10, chamfer=0.01)
    w.cyl((-0.075, 0.0, 0.0), (0.075, 0.0, 0.0), WHEEL_R * 0.72, "peg", sides=10, chamfer=0.0)
    for j in range(5):   # five bone spokes, so the turn shows
        a = 2 * math.pi * j / 5
        w.beam((side * 0.08, 0.0, 0.0), (side * 0.08, WHEEL_R * 0.9 * math.sin(a), WHEEL_R * 0.9 * math.cos(a)), 0.035, "bone")
    w.cyl((-0.1, 0.0, 0.0), (0.1, 0.0, 0.0), 0.08, "iron_dark", sides=8, chamfer=0.0)   # the hub
    return w


def build_arm():
    a = Shape(P + "_arm")   # from the axle back to the cup at -z; a stub past the axle at +z
    a.box((0.0, 0.0, -ARM_LONG / 2 + 0.12), (0.13, 0.15, ARM_LONG + 0.24), "frame", chamfer=0.02)
    for z in (-0.35, -0.8):   # iron bands
        a.box((0.0, 0.0, z), (0.16, 0.18, 0.05), "iron_dark", chamfer=0.0)
    a.lathe((0.0, -0.03, -ARM_LONG), (0.0, 0.2, -ARM_LONG), [(0, 0.1), (0.5, 0.24), (1, 0.27)], "bone_shade", sides=9)   # the cup
    a.lathe((0.0, 0.2, -ARM_LONG), (0.0, 0.23, -ARM_LONG), [(0, 0.27), (1, 0.25)], "bone", sides=9, smooth=False)   # its rim
    for k in range(5):   # teeth round the rim: the cup is half a big skull
        t = 2 * math.pi * k / 5
        at = (0.25 * math.cos(t), 0.22, -ARM_LONG + 0.25 * math.sin(t))
        a.lathe(at, (at[0], 0.3, at[2]), [(0, 0.03), (1, 0)], "bone", sides=4, smooth=False)
    rock = Shape(P + "_rock")
    rock.lump((0.0, 0.0, 0.0), 0.2, (1.0, 0.9, 1.05), "rock", random.Random(3))
    rock.lump((0.08, 0.06, 0.05), 0.1, (1.0, 1.0, 1.0), "rock_dark", random.Random(4))
    return a, rock


def build_crew(k):
    shapes, piv, kids = ns["build_runner"]()
    q = f"{P}_crew_{k}_"
    off = Vector((CREW[k], 0.0, CREW_Z))
    for s in shapes:
        s.name = s.name.replace("runner_", q, 1)
    piv = {n.replace("runner_", q, 1): tuple(Vector(v) + off) for n, v in piv.items()}
    kids = {c.replace("runner_", q, 1): p.replace("runner_", q, 1) for c, p in kids.items()}
    return shapes, piv, kids


def build_catapult():
    shapes = [build_cart()]
    piv, kids = {P + "_cart": (0.0, 0.0, 0.0)}, {}
    for k, (x, z) in WHEELS.items():
        shapes.append(build_wheel(k))
        piv[f"{P}_wheel_{k}"] = (x, WHEEL_R, z)
        kids[f"{P}_wheel_{k}"] = P + "_cart"
    arm, rock = build_arm()
    shapes += [arm, rock]
    piv[P + "_arm"] = tuple(PIVOT)
    kids[P + "_arm"] = P + "_cart"
    piv[P + "_rock"] = (0.0, PIVOT.y + 0.2, PIVOT.z - ARM_LONG)
    kids[P + "_rock"] = P + "_arm"
    for k in CREW:
        s2, p2, k2 = build_crew(k)
        shapes += s2
        piv.update(p2)
        kids.update(k2)
    return shapes, piv, kids


PIV = {}


def crew_hands(pose, lean=0.0):
    """Both hands of both skeletons on the push bar, by the kit's reach search in each torso's frame (torso unposed)."""
    for k in CREW:
        q = f"{P}_crew_{k}_"
        T = Vector(PIV[q + "torso"])
        for side, sx in (("l", -1.0), ("r", 1.0)):
            sh = Vector(PIV[f"{q}arm_{side}"]) - T
            target = Vector((CREW[k] + sx * 0.14, BAR[0], BAR[1] - 0.04)) - T - Vector((0.0, 0.0, lean))
            best = reach(sh, 0.27, 0.25, target)
            if best is None:
                raise SystemExit("crew %s %s hand cannot reach the bar" % (k, side))
            d, a, b, e = best
            if d > 0.05:
                print("WARNING crew", k, side, "hand misses the bar by", round(d, 3))
            pose[f"{q}arm_{side}"] = [("ry", float(a)), ("rx", float(b))]
            pose[f"{q}forearm_{side}"] = [("rx", float(e))]
    return pose


WALK_T = 1.2
SPEED = 0.6   # metres a second: slow


def push(t, arm=-15.0):
    pose = {P + "_arm": [("rx", arm)]}
    spin = math.degrees(SPEED * t / WHEEL_R)
    for k in WHEELS:
        pose[f"{P}_wheel_{k}"] = [("rx", spin)]
    for k, ph0 in (("a", 0.0), ("b", WALK_T / 2)):   # the two skeletons out of step, a shuffling crew
        q = f"{P}_crew_{k}_"
        gp = gait(q[:-1], t + ph0, WALK_T, 30.0, 50.0, 0.0, ())
        for side in ("l", "r"):
            pose[f"{q}thigh_{side}"] = [("rx", -25.0 + gp[f"{q}thigh_{side}"][0][1])]
            pose[f"{q}shin_{side}"] = [("rx", 25.0 + gp[f"{q}shin_{side}"][0][1])]
        pose[q + "head"] = [("rx", -12.0)]
    return crew_hands(pose)


def stand(arm, label_jaw=0.0, brace=False):
    pose = {P + "_arm": [("rx", arm)]}
    for k in CREW:
        q = f"{P}_crew_{k}_"
        if brace:   # feet set wide, leaning on the bar
            pose[q + "thigh_l"], pose[q + "shin_l"] = [("rx", -40.0)], [("rx", 45.0)]
            pose[q + "thigh_r"], pose[q + "shin_r"] = [("rx", 5.0)], [("rx", 30.0)]
        else:
            pose[q + "thigh_l"], pose[q + "shin_l"] = [("rx", -20.0)], [("rx", 30.0)]
            pose[q + "thigh_r"], pose[q + "shin_r"] = [("rx", -10.0)], [("rx", 25.0)]
        pose[q + "head"] = [("rx", 15.0 if label_jaw else -8.0)]
        pose[q + "jaw"] = [("rx", label_jaw)]
    return crew_hands(pose)


def flying_rock(mat, tip, fwd, top=None):
    """The thrown rock ahead and above the stopped arm, with a trail of small dust puffs back along its path."""
    up = Vector((0.0, 0.0, 1.0))
    s = Shape("thrown")
    s.lump((0.0, 0.0, 0.0), 0.2, (1.0, 0.9, 1.05), "rock", random.Random(3))
    s.lump((0.08, 0.06, 0.05), 0.1, (1.0, 1.0, 1.0), "rock_dark", random.Random(4))
    ob = s.object(mat)
    ob.location = tip + fwd * 1.1 + up * 0.5
    trail = Shape("trail")
    for k in range(1, 5):   # puffs back along the arc, smaller and smaller
        u = k / 5.0
        d = -fwd * (1.1 * u) + up * (0.2 * u - 0.6 * u * u)   # back toward the cup, in the scene's axes
        trail.lump((-d.x, d.z, -d.y), 0.1 * (1 - u * 0.6), (1.0, 1.0, 1.0), "stone", random.Random(10 + k))   # in the game's axes
    t = trail.object(mat)
    t.location = ob.location
    print("rock leaves at", tuple(round(c, 2) for c in tip), "(blender axes)")
    return ob


def main(file_name="skeleton_catapult", export_name="skeleton_catapult", pics="2026-11-18-skeleton-catapult"):
    """Pictures (or, with ENEMY_EXPORT=1, the export) of the catapult the build_* functions in this namespace make."""
    ns["PICS"] = REPO + "/docs/playtest/" + pics + "/"
    os.makedirs(ns["PICS"], exist_ok=True)
    ns["target_post"] = flying_rock
    sc, cam, MAT = g["sc"], g["cam"], g["MAT"]
    shapes, piv, kids = build_catapult()
    PIV.update(piv)
    obs = ns["make_model"](shapes, piv, kids, MAT)
    if os.environ.get("ENEMY_EXPORT"):   # ENEMY_EXPORT=1: write Art/Feel/enemies/<export_name>.glb and stop
        exec(open(HERE + "export_enemy.py").read(), globals())
        export_enemy(obs, export_name)
        raise SystemExit(0)
    frames = [("%.1f s" % t, push(t)) for t in (0.0, 0.3, 0.6, 0.9)]
    gone = {P + "_rock": [("hide",)]}
    throw = [("stops", stand(-15.0)), ("arm pulled back", stand(-26.0, brace=True)), ("swing", stand(40.0, 30.0)),
             ("throws", {**stand(95.0, 35.0), **gone})]
    enemy = (file_name, obs, ("shield_husk", None, 1.0, None), push(0.3), frames, "push",
             [(l, p, 0.0) for l, p in throw],
             dict(size=1.0, lift=0.0, plant=False, hit="_arm", gap=2.4, high=1.0, far=11.0, step=4.4, side_yaw=65.0, side_far=27.0,
                  side_pitch=12.0, attack_high=1.8, side_high=1.0, attack_far=27.0, attack_pitch=12.0))
    print("PICTURE", ns["picture"](sc, cam, MAT, enemy))


if __name__ == "__main__":   # build_skeleton_catapult_v2.py borrows everything above and swaps the builders
    main()
