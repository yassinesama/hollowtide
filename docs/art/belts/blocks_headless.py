# The belt blocks (gate, filter, watcher) on the plank deck, in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/blocks_headless.py
# Env: BLOCKS_EXPORT = a folder to write belt_gate.glb, belt_filter.glb, watcher.glb into (default none: pictures only).
import os
import subprocess
import tempfile

import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py", "belts/build_belts.py", "wood-set/build_belt_blocks.py"):
    exec(open(W + f).read(), globals())
materials(tempfile.mkdtemp(prefix="blocks_"))
exec(open(W + "ballista/stage.py").read(), globals())
try:
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"
bpy.context.scene.view_settings.view_transform = "Standard"
out = os.environ.get("BLOCKS_EXPORT")
if out:
    for kind in ("belt_gate", "belt_filter", "watcher"):
        obs, _, _ = build_block(kind, out)
        for o in obs:
            bpy.data.objects.remove(o)
src = open(W + "wood-set/shoot_belt_blocks.py").read()
src = src[src.index("BPICS ="):]
exec(src, globals())
shoot_blocks()
