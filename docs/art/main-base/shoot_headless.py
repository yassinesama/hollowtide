# Builds and shoots the main base with Blender in the background (no live session needed):
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/main-base/shoot_headless.py
# Env: BASE_JOB = levels,night,doors (default all three); BASE_EXPORT = a folder to write hearthfire_base_1/2/3.glb into (default none).
import os
import tempfile

import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_towers.py", "wood-set/build_levels.py", "wood-set/build_missiles.py",
          "wood-set/build_arrow_tower.py", "belts/build_belts.py", "main-base/build_main_base.py"):
    exec(open(W + f).read(), globals())
scratch = tempfile.mkdtemp(prefix="hearth_")
palette, slats = oak.write_pictures(scratch)
oak.material("oak", palette)
oak.material("oak_tread", slats)
exec(open(W + "ballista/stage.py").read(), globals())
try:
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"
bpy.context.scene.view_settings.view_transform = "Standard"
exec(open(W + "main-base/shoot_main_base.py").read(), globals())

out = os.environ.get("BASE_EXPORT")
if out:
    for level in (1, 2, 3):
        clear()
        build_main_base(level, out)
jobs = os.environ.get("BASE_JOB", "levels,night,doors").split(",")
if "levels" in jobs:
    shoot_levels()
if "night" in jobs:
    shoot_levels(dark=True)
if "doors" in jobs:
    shoot_doors()
