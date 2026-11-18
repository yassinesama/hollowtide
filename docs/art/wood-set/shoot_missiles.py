# The eight missiles side by side at the same scale, tips forward, at a high camera, for Yassine to compare (18 Nov).
# Names are written on afterwards by label_strip.py (Pillow), left to right in MISSILES order.
# Run in Blender: it loads build_wood_set.py, build_missiles.py and docs/art/ballista/stage.py itself.
import os
import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/wood-set/"
NO_BUILD = True
exec(open(W + "build_wood_set.py").read(), globals())
exec(open(W + "build_missiles.py").read(), globals())
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ballista/stage.py").read(), globals())

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-missiles/"
SPACING = 0.5


def shoot_missiles():
    for o in list(bpy.data.objects):
        if o.type == "FONT" or o.name.startswith("label_"):
            bpy.data.objects.remove(o)
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            o.hide_render = True
    mat = bpy.data.materials["oak"]
    names = list(MISSILES)
    for i, n in enumerate(names):
        ob = assemble([flying(n)], mat, {n: (0.0, 0.0, 0.0)}, {})[0]
        ob.location = game_to_blender(((i - (len(names) - 1) / 2) * SPACING, 0.12, 1.0))
        ob.hide_render = False
    aim_camera((0.0, 0.2, 0.1), 5.6, pitch_deg=62.0, yaw_deg=0.0, lens=50)
    os.makedirs(PICS, exist_ok=True)
    shoot(PICS + "missiles_raw.png")
    return names


if __name__ == "__main__" and not globals().get("NO_SHOOT"):
    print(shoot_missiles())
