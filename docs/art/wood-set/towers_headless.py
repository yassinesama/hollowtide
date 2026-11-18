# The four towers at their three levels with the bevel and lantern pass (18 Nov), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/towers_headless.py
# Every level gets a lantern on its own post at the front left corner of its footprint (soft_glow.py), the boxes get soft
# edges and the glowing faces the "glow" material. Writes one picture of all twelve; TOWERS_EXPORT=1 also writes the glbs
# where they live (Art/Feel/wood-set, the oak ballista in Art/Feel/ballista).
import math
import os
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
FEEL = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Feel/"
LPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-bevel-lanterns/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="towers_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def with_lantern(build):
    def wrapped(level):
        shapes, piv, ch, empties = build(level)
        frame = shapes[0]
        low = [p for p in frame.v if p[1] < 0.35] or frame.v
        x0, z0 = min(p[0] for p in low), min(p[2] for p in low)
        lantern(frame, (x0 + 0.02, 0.78, z0 + 0.02), size=1.4)
        return shapes, piv, ch, empties
    return wrapped


for kind in list(LEVELS):
    LEVELS[kind] = with_lantern(LEVELS[kind])


def where(kind, level):
    if kind == "ballista_mast" and level == 1:
        return FEEL + "ballista"
    return FEEL + "wood-set"


if os.environ.get("TOWERS_EXPORT"):
    for kind in LEVELS:
        for level in (1, 2, 3):
            obs, _, _ = build_level(kind, level, where(kind, level))
            for o in obs:
                bpy.data.objects.remove(o)

exec(open(W + "ballista/stage.py").read(), globals())
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
for i, kind in enumerate(LEVELS):
    for level in (1, 2, 3):
        obs, piv, ch = build_level(kind, level)
        pose(piv, ch, AIMS[kind])
        for o in obs:
            if o.parent is None:
                o.location.x -= (level - 2) * 4.0
                o.location.y -= (i - 1.5) * 6.0
            if o.data is not None:
                o.data.name = "%s%d_%s" % (kind, level, o.data.name)
            o.name = "%s%d_%s" % (kind, level, o.name)
sc.render.resolution_x, sc.render.resolution_y = 1500, 1500
cam = sc.camera
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(40.0)
dist = 28.0
p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
d = Vector((0.0, math.cos(p), math.sin(p)))
target = Vector(game_to_blender((0.0, 1.4, 0.0)))
cam.location = target + d * dist
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
os.makedirs(LPICS, exist_ok=True)
sc.render.filepath = LPICS + "towers_levels.png"
bpy.ops.render.render(write_still=True)
print("wrote", LPICS + "towers_levels.png")
