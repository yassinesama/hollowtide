# The ballista's pictures: idle (aimed at the sky, loaded), drawn, shot (the bolt leaving), and beside the arrow tower.
# Run in Blender after build_ballista.py and stage.py (both exec'd into the same globals).
import os
import bpy
from mathutils import Vector, Matrix

PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-17-ballista/"
os.makedirs(PICS, exist_ok=True)
AIM = {NAME + "_swivel": [("ry", 35.0)], NAME + "_cradle": [("rx", -38.0)]}


def place_flying(dist):
    """Puts the flying bolt dist metres out along the stock's line from the nock's rest point (tip first)."""
    fb = bpy.data.objects["ballista_bolt"]
    cr = bpy.data.objects[NAME + "_cradle"]
    nock = bpy.data.objects[NAME + "_nock"].matrix_world.translation
    rot = cr.matrix_world.to_3x3().normalized()
    fwd = rot @ Vector((0.0, -1.0, 0.0))          # game +z is Blender -y
    tip = nock + fwd * (BOLT_LONG + dist)
    fb.matrix_world = Matrix.Translation(tip) @ rot.to_4x4()
    fb.hide_render = fb.hide_viewport = False


def hide_flying():
    fb = bpy.data.objects["ballista_bolt"]
    fb.hide_render = fb.hide_viewport = True


def only(keep):
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY") and o.name not in ("ground",):
            vis = any(o.name.startswith(k) for k in keep)
            o.hide_render = not vis


def poses():
    only([NAME])
    hide_flying()
    top = Vector((0.0, 0.0, CRADLE[1] - 0.6))
    pose(AIM)
    aim_camera(top, 9.0, 50.0, 15.0)
    shoot(PICS + "ballista_1_idle.png")
    pose({**AIM, **drawn()})
    shoot(PICS + "ballista_2_drawn.png")
    pose({**AIM, NAME + "_cradle": [("rx", -38.0 + 4.0)], NAME + "_bolt": [("hide",)]})
    only([NAME, "ballista_bolt"])
    place_flying(1.4)
    shoot(PICS + "ballista_3_shot.png")
    hide_flying()


def beside_arrow_tower(arrow_x=-3.0):
    only([NAME, "arrow_tower"])
    hide_flying()
    for o in bpy.data.objects:
        if o.name.startswith("arrow_tower") and o.parent is None:
            o.location.x = arrow_x
    pose({**AIM, **drawn()})
    aim_camera((arrow_x / 2, 0.0, 1.5), 12.0, 50.0, 0.0)
    shoot(PICS + "ballista_4_beside_arrow_tower.png")
