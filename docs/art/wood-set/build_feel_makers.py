"""Content's lumber camp and saw table (the sawmill), taken over by feel on 18 Nov (content's choice): built from content's
own builders in Art/Models/oak/build_oak.py with the soft edges and a lantern (soft_glow.py). Same file and part names:
lumber_camp.glb with lumber_camp_frame and lumber_camp_axe; saw_table.glb with saw_table_frame and saw_table_blade, at
content's pivots. The lantern glass is in the "glow" material. Their stone step is build_building_steps.py's since 25 Nov
(the fuller stone; the floor only stone this file made is retired).

Run headless (writes pictures; MAKERS_EXPORT = a folder to also write the two glbs):
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/build_feel_makers.py
"""
import math
import os
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-bevel-lanterns/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py", "wood-set/build_towers.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="makers_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def saw_table():
    shapes = oak.build_saw_table("saw_table")
    c = oak.MAKER / 2 - 0.1
    lantern(shapes[0], (c, 0.62, -c), post=False, size=1.4)        # on the front right corner post
    return shapes


def lumber_camp():
    shapes = oak.build_lumber_camp("lumber_camp")
    lantern(shapes[0], (-0.78, 0.8, -0.72), size=1.4)             # on its own post at the front left
    return shapes


BUILDS = {"saw_table": saw_table, "lumber_camp": lumber_camp}


def build(name):
    shapes = BUILDS[name]()
    piv = {k: v for k, v in oak.PIVOTS.items() if k.startswith(name + "_")}
    return assemble(shapes, bpy.data.materials["oak"], piv, {})


def export(folder):
    os.makedirs(folder, exist_ok=True)
    for name in BUILDS:
        obs = build(name)
        oak.export(os.path.join(folder, name + ".glb"), obs)
        print(name, "tris", tris(obs), [o.name for o in obs])
        for o in obs:
            bpy.data.objects.remove(o)


def pictures():
    os.makedirs(PICS, exist_ok=True)
    exec(open(W + "ballista/stage.py").read(), globals())
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.view_settings.view_transform = "Standard"
    for i, name in enumerate(("saw_table", "lumber_camp")):
        obs = build(name)
        for o in obs:
            if o.parent is None:
                o.location.x -= (i - 0.5) * 3.6
            if o.data is not None:
                o.data.name = "%d_%s" % (i, o.data.name)
            o.name = "%d_%s" % (i, o.name)
    sc.render.resolution_x, sc.render.resolution_y = 1920, 900
    cam = sc.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    dist = 11.0
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
    d = Vector((0.0, math.cos(p), math.sin(p)))
    target = Vector(game_to_blender((0.0, 0.3, 0.0)))
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    path = PICS + "sawmill_lumber_camp.png"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


if os.environ.get("MAKERS_EXPORT"):
    export(os.environ["MAKERS_EXPORT"])
else:
    pictures()
