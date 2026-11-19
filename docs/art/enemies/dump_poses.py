"""Write the pose tables world plays for the ram carrier and the skeleton catapult (feel, 18 Nov), from the same functions
that draw the pictures, so the game and the pictures never drift apart.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/dump_poses.py
Writes docs/art/enemies/poses/<model>.json:
  "joints": every part's joint in the model (game axes, metres, model root at the ground under the middle),
  "poses": named poses, each {part: [[move, value], ...]} applied in order about the part's own joint in its parent's
  frame (rx, ry, rz in degrees; move is [x, y, z] metres), parts left out stay at rest,
  "notes": timings and the points world needs (the strike point, where the rock leaves).
"""
import json
import os

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
OUT = HERE + "poses/"
os.makedirs(OUT, exist_ok=True)


def plain(pose):
    def one(m):
        if len(m) == 1:   # ("hide",): the part is not drawn in this pose
            return [m[0], 1]
        return [m[0], [round(c, 3) for c in m[1]] if isinstance(m[1], (tuple, list)) else round(float(m[1]), 2)]
    return {part: [one(m) for m in moves] for part, moves in pose.items()}


def load(name):
    ns = {"__file__": HERE + name, "__name__": "poses"}
    exec(compile(open(HERE + name).read(), HERE + name, "exec"), ns)
    return ns


kp = {}
exec(open(HERE + "key_points.py").read(), kp)
r = load("build_ram_carrier.py")
_, piv, kids = r["build_ram_carrier"]()
poses = {"walk_%.3f" % t: plain(r["walk"](t)) for t in [i * r["WALK_T"] / 8 for i in range(8)]}
for label, p in r["blow"]():
    poses["blow_" + label.replace(" ", "_")] = plain(p)
strike = kp["point"](piv, kids, poses["blow_head_lands"], r["P"] + "_ram", (0.0, 0.0, r["LOG_FRONT"] + 0.36))
json.dump({"joints": {k: [round(c, 3) for c in v] for k, v in piv.items()}, "poses": poses,
           "notes": {"root": "joints, poses and points share one frame: x right, y up, z forward, origin on the ground under the middle; every part's node in the exported model sits at its joint from that origin",
                     "walk_period_s": r["WALK_T"], "walk": "8 poses over one period; both brutes step together",
                     "blow_order": ["rest", "step_back", "ram_back", "run_in", "head_lands", "recoil"],
                     "blow_timing_s": {"step_back": 0.35, "ram_back": 0.35, "run_in": 0.3, "head_lands": 0.08, "recoil": 0.3, "back_to_rest": 0.4},
                     "strike_point": "the ram's iron face: ram part local (0, 0, %.2f); at blow_head_lands it is at (%.2f, %.2f, %.2f): %.2f m up and %.2f m ahead of the root (ram_carrier.points.json has it for every pose)" % (r["LOG_FRONT"] + 0.36, *strike, strike[1], strike[2]),
                     "hands": "every arm and forearm angle is solved so the fists sit on the log's handles; blend between poses, never mix arm angles from one pose with the ram of another"}},
          open(OUT + "ram_carrier.json", "w"), indent=1)
print("wrote", OUT + "ram_carrier.json", len(poses), "poses")

c = load("build_skeleton_catapult.py")
_, piv, _ = c["build_catapult"]()
c["PIV"].update(piv)
poses = {"push_%.2f" % t: plain(c["push"](t)) for t in [i * c["WALK_T"] / 8 for i in range(8)]}
for label, p in (("stop", c["stand"](-15.0)), ("pulled_back", c["stand"](-26.0, brace=True)), ("swing", c["stand"](40.0, 30.0)),
                 ("thrown", {**c["stand"](95.0, 35.0), c["P"] + "_rock": [("hide",)]})):
    poses["throw_" + label] = plain(p)
json.dump({"joints": {k: [round(x, 3) for x in v] for k, v in piv.items()}, "poses": poses,
           "notes": {"push_period_s": c["WALK_T"], "speed_m_s": c["SPEED"], "wheel_radius_m": c["WHEEL_R"],
                     "push": "8 poses over one period; wheels turn rx = degrees(distance / radius), so turn them from the real distance moved",
                     "throw_order": ["stop", "pulled_back", "swing", "thrown"],
                     "throw_timing_s": {"pulled_back": 0.8, "swing": 0.1, "thrown": 0.08, "arm_back_down": 1.2},
                     "arm": "joint at the axle; rx -15 loaded, -26 pulled back, +95 against the stop bar",
                     "rock_leaves": "the rock (a child of the arm) is hidden at thrown; world launches its own rock from the cup: arm local (0, 0.2, %.2f)" % -c["ARM_LONG"]}},
          open(OUT + "skeleton_catapult.json", "w"), indent=1)
print("wrote", OUT + "skeleton_catapult.json", len(poses), "poses")
cat_poses, cat_piv, cat_kids = poses, {k: tuple(v) for k, v in piv.items()}, c["build_catapult"]()[2]

# Key points in every pose (key_points.py): world checks its pose player against these numbers.
_, piv, kids = r["build_ram_carrier"]()
ram = json.load(open(OUT + "ram_carrier.json"))
pts = {"ram_iron_face": (r["P"] + "_ram", (0.0, 0.0, r["LOG_FRONT"] + 0.36))}
for part in sorted(piv):
    if "_forearm_" in part:
        pts["hand_" + part.replace(r["P"] + "_", "").replace("forearm_", "")] = (part, (0.0, -r["FORE"], 0.0))
kp["write"](OUT + "ram_carrier.points.json", piv, kids, ram["poses"], pts)
pts = {"cup": (c["P"] + "_arm", (0.0, 0.2, -c["ARM_LONG"])), "arm_tip": (c["P"] + "_arm", (0.0, 0.0, -c["ARM_LONG"] - 0.27))}
for part in sorted(cat_piv):
    if "forearm_" in part:
        pts["hand_" + part.replace(c["P"] + "_", "").replace("forearm_", "")] = (part, (0.0, -0.25, 0.0))
kp["write"](OUT + "skeleton_catapult.points.json", cat_piv, cat_kids, cat_poses, pts)
