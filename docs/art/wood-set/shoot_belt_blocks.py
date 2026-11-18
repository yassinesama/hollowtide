# Pictures of the three belt blocks at the game camera, each between two plain belt tiles so the belt reads as running through
# (18 Nov): the gate shut and open, the filter sending left and right, the watcher dark and lit. Joined in one picture.
# Run in Blender: it loads everything it needs itself.
import os
import subprocess
import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/wood-set/"
NO_BUILD = True
for f in ("build_wood_set.py", "build_towers.py", "build_belt_blocks.py"):
    exec(open(W + f).read(), globals())
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/stage.py").read(), globals())

BPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-belt-blocks/"
STATES = [
    ("belt_gate", "1_gate_shut", {"belt_gate_bar_open": [("hide",)], "belt_gate_lamp_open": [("hide",)]}),
    ("belt_gate", "2_gate_open", {"belt_gate_bar": [("rz", 75.0)], "belt_gate_bar_shut": [("hide",)], "belt_gate_lamp_shut": [("hide",)]}),
    ("belt_filter", "3_filter_left", {"belt_filter_chute_right": [("hide",)], "belt_filter_arrow": [("ry", -90.0)]}),
    ("belt_filter", "4_filter_right", {"belt_filter_chute_left": [("hide",)], "belt_filter_arrow": [("ry", 90.0)]}),
    ("watcher", "5_watcher_dark", {"watcher_lamp_on": [("hide",)]}),
    ("watcher", "6_watcher_lit", {"watcher_lamp_off": [("hide",)]}),
]


def neighbour_belts(kind):
    """Plain belt tiles before and after the block (the watcher's belt runs across the tile in front of it)."""
    obs = []
    spots = [(0.0, -1.0), (0.0, 1.0)] if kind != "watcher" else [(-1.0, 1.0), (0.0, 1.0), (1.0, 1.0)]
    for i, (x, z) in enumerate(spots):
        frame, tread = (build_straight if "deck_tread" in globals() else oak.build_straight)("shot_belt_%d" % i)
        for o in assemble([frame, tread], bpy.data.materials["oak"], {}, {}):
            o.location = game_to_blender((x, 0.0, z))
            if kind == "watcher":
                o.rotation_euler = (0.0, 0.0, 1.5708)
            obs.append(o)
    return obs


def shoot_blocks():
    os.makedirs(BPICS, exist_ok=True)
    paths = []
    for kind, label, moves in STATES:
        for o in list(bpy.data.objects):
            if o.type in ("MESH", "EMPTY") and o.name != "ground":
                bpy.data.objects.remove(o)
        obs, piv, ch = build_block(kind)
        pose(piv, ch, moves)
        neighbour_belts(kind)
        aim_camera((0.0, 0.0, 0.5), 3.6, 50.0, 165.0 if kind == "watcher" else 15.0)   # the watcher from its front
        p = BPICS + label + ".png"
        shoot(p)
        paths.append(p)
    out = BPICS + "belt_blocks.png"
    subprocess.run(["python3", "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/strip.py", out] + paths)
    return out
