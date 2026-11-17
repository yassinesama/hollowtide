"""The arrow tower with an oak bow instead of the grey steel one, so it reads as the great ballista's small brother
(design, 17 Nov). The real change belongs in build_oak.py (shift-content's): in build_tower, the limb sweep's colour
"iron" becomes "bark", the ballista's dark arm colour. This script makes that change on the fly, without touching
build_oak.py, and exports arrow_tower.glb and arrow_tower_stone.glb into docs/art/ballista/arrow-tower/ for review.
Run in Blender after build_ballista.py (it needs its `oak` import and the "oak" material)."""
import os
import bpy
from mathutils import Matrix, Vector

AT_OUT = os.path.join(OUT, "arrow-tower")
os.makedirs(AT_OUT, exist_ok=True)


def oak_bow_tower(stone=False):
    real_sweep = oak.Shape.sweep

    def sweep(self, path, seg, l, r, y0, y1, colour, chamfer=0.015):
        if self.name.startswith("arrow_tower_limb_") and colour == "iron":
            colour = "bark"
        return real_sweep(self, path, seg, l, r, y0, y1, colour, chamfer)

    oak.Shape.sweep = sweep
    try:
        return oak.build_tower("arrow_tower", stone)
    finally:
        oak.Shape.sweep = real_sweep


def assemble_oak(shapes, material, base="arrow_tower"):
    """As build_oak.main does it: objects, the empty nock, pivots, children."""
    for n in [s.name for s in shapes] + [e for e, owner in oak.EMPTIES.items() if owner == base]:
        for store in (bpy.data.objects, bpy.data.meshes):
            if n in store:
                store.remove(store[n])
    obs = [s.object(material) for s in shapes]
    for e, owner in oak.EMPTIES.items():
        if owner == base:
            ob = bpy.data.objects.new(e, None)
            bpy.context.scene.collection.objects.link(ob)
            obs.append(ob)
    for ob in obs:
        if ob.name in oak.PIVOTS:
            ob.location = oak.game_to_blender(oak.PIVOTS[ob.name])
    names = {ob.name for ob in obs}
    for child, parent in oak.CHILDREN.items():
        if child in names and parent in names:
            c, p = bpy.data.objects[child], bpy.data.objects[parent]
            c.parent = p
            c.matrix_parent_inverse = Matrix()
            c.location = Vector(oak.game_to_blender(oak.PIVOTS[child])) - Vector(oak.game_to_blender(oak.PIVOTS[parent]))
    bpy.context.view_layer.update()
    return obs


def build_arrow_towers(export=True):
    mat = bpy.data.materials["oak"]
    made = {}
    for stone in (True, False):          # the oak one last, so it stays in the scene for the pictures
        name = "arrow_tower_stone" if stone else "arrow_tower"
        obs = assemble_oak(oak_bow_tower(stone), mat)
        if export:
            oak.export(os.path.join(AT_OUT, name + ".glb"), obs)
        made[name] = obs
    return made
