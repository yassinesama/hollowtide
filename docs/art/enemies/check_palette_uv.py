"""Check which colours of content's creature_palette.png a glb's uvs land on, read both ways (as Blender reads them and
flipped top to bottom), so feel and world can see whether an exported enemy shows its real colours.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/check_palette_uv.py -- a.glb b.glb
Prints, per model, how many faces land on each palette cell and that cell's colour, for both readings.
"""
import sys
from collections import Counter

import bpy

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
PALETTE = REPO + "/unity/Assets/Hollowtide/Art/Models/creatures/creature_palette.png"
CELLS = 8

img = bpy.data.images.load(PALETTE)
W, H = img.size
PX = list(img.pixels)


def colour(cx, cy):
    x, y = int((cx + 0.5) * W / CELLS), int((cy + 0.5) * H / CELLS)
    i = (y * W + x) * 4
    return tuple(round(c * 255) for c in PX[i:i + 3])


for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    straight, flipped = Counter(), Counter()
    for ob in bpy.data.objects:
        if ob.type != "MESH" or not ob.data.uv_layers:
            continue
        uv = ob.data.uv_layers.active.data
        for poly in ob.data.polygons:
            u = sum(uv[i].uv[0] for i in poly.loop_indices) / poly.loop_total
            v = sum(uv[i].uv[1] for i in poly.loop_indices) / poly.loop_total
            cx, cy = min(CELLS - 1, int(u * CELLS)), min(CELLS - 1, int(v * CELLS))
            straight[(cx, cy)] += 1
            flipped[(cx, CELLS - 1 - cy)] += 1
    print("==", path.split("/")[-1])
    for name, count in (("as read", straight), ("flipped", flipped)):
        print("  ", name, ", ".join("%s %s x%d" % (c, colour(*c), n) for c, n in count.most_common(8)))
