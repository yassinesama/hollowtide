# Pictures of the redone arrow tower (18 Nov) at the game camera: its three levels, each with a different ammo loaded
# (wood arrow, stone arrow, iron arrow) so the per ammo parts show, and the three joined side by side.
# Run in Blender: it loads everything it needs itself. Exports go to the game only with export=True.
import os
import subprocess
import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/wood-set/"
NO_BUILD = True
for f in ("build_wood_set.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py"):
    exec(open(W + f).read(), globals())
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/stage.py").read(), globals())

TPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-arrow-tower/"
SHOWN = {1: "arrow", 2: "stoneArrow", 3: "ironArrow"}


def shoot_arrow_tower(export_dir=None):
    os.makedirs(TPICS, exist_ok=True)
    paths = []
    for level in (1, 2, 3):
        for o in list(bpy.data.objects):
            if o.type in ("MESH", "EMPTY") and o.name != "ground":
                bpy.data.objects.remove(o)
        obs, piv, ch = build_level(A, level, export_dir)
        hide = [(A + "_ammo_" + n, [("hide",)]) for n in FAMILY[A] if n != SHOWN[level]]
        pose(piv, ch, {A + "_bow": [("ry", 35.0)], **dict(hide)})
        aim_camera((0.0, 0.0, 1.5), 6.5, 50.0, 15.0)
        p = TPICS + "arrow_tower_l%d.png" % level
        shoot(p)
        paths.append(p)
    out = TPICS + "arrow_tower_levels.png"
    subprocess.run(["python3", "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/strip.py", out] + paths)
    return out
