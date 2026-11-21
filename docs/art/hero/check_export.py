# Checks that the exported hero moves like the Barbarian: for a few clips and frames, the world position of each key
# bone in the exported Hero.fbx must match the Barbarian's own file within 1 mm.
# Run: blender -b -P docs/art/hero/check_export.py -- <Hero.fbx>
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SOURCE = os.path.join(REPO, "unity/Assets/Hollowtide/Resources/Characters/Barbarian.fbx")
CLIPS = [("Idle", 10), ("Running_A", 7), ("2H_Melee_Attack_Chop", 22), ("2H_Ranged_Shoot", 12), ("Death_A", 20)]
BONES = ["hips", "head", "hand.l", "handslot.r", "foot.l", "toes.r"]


def sample(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    out = {}
    for clip, frame in CLIPS:
        act = next(a for a in bpy.data.actions if a.name.split("|")[-1] == clip)
        rig.animation_data.action = act
        bpy.context.scene.frame_set(frame)
        for b in BONES:
            out[(clip, b)] = (rig.matrix_world @ rig.pose.bones[b].head).copy()
    return out


a = sample(SOURCE)
b = sample(sys.argv[sys.argv.index("--") + 1])
worst = max((a[k] - b[k]).length for k in a)
for k in a:
    d = (a[k] - b[k]).length
    if d > 0.001:
        print("OFF", k, round(d, 4))
print(f"check_export: worst gap {worst * 1000:.2f} mm over {len(a)} bone samples:", "PASS" if worst <= 0.001 else "FAIL")
