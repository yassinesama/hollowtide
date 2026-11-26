# The necromancer's meteor (his decision, 22 Nov 2026, docs/DESIGN.md): stones pulled up from the ground gather into a
# burning ball above the necromancer, which then throws it. This builds the model world draws:
#   core            the joined ball at full size (about 1 m across), origin at its centre
#   stone_1..8      the stones that fly in, each with its origin at its own centre, placed exactly where it sits on the
#                   finished ball (half sunk into the core, so there is no gap when they are joined)
# One material "meteor" for all nine parts: a colour map (dark rock, dull red in the cracks) and a glow map (the cracks
# white-yellow in the middle, orange at their edge). World drives the glow from 0 to full as the ball grows.
# The maps are baked from a crack pattern into one shared 1024 picture (lava_kit.py, shared with the impact).
# Saves docs/art/meteor/meteor.blend and the two maps, exports unity/Assets/Hollowtide/Art/Feel/missiles/meteor.glb
# (glTF: metres, Y up, +Z forward).
# Run: blender -b -P docs/art/meteor/build_meteor.py [-- --no-export]
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from lava_kit import fib, lava_material, lumpy  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "unity/Assets/Hollowtide/Art/Feel/missiles/meteor.glb")
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

CORE_R = 0.48        # the core's mean radius (m)
STONES = 8
random.seed(7)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


core = lumpy("core", 4, CORE_R, 0.10, 1, chips=5)
stones = []
for i in range(STONES):
    d = fib(i, STONES)
    d = (d + Vector((random.uniform(-.15, .15), random.uniform(-.15, .15), random.uniform(-.15, .15)))).normalized()
    size = random.uniform(0.16, 0.22)
    s = lumpy(f"stone_{i + 1}", 2, size, 0.22, 10 + i, squash=(1.15, 1.0, 0.72), chips=2)
    # Lay the flat side on the ball: the stone's own z (its thin axis) points out from the centre.
    s.rotation_mode = "QUATERNION"
    s.rotation_quaternion = d.to_track_quat("Z", "Y")
    s.location = d * (CORE_R + size * 0.32)   # about half sunk into the core
    stones.append(s)
parts = [core] + stones

GROUPS = ((("core",), 0.10, 0.75), (tuple(s.name for s in stones), 0.04, 0.55))
# One picture for all nine parts. The core takes the bottom left three quarters; the stones the right column (four squares
# of 0.25) and the top row (four squares of 0.1875). The core is the molten heart: wide cracks that burn hot. The stones
# are cooler crust: thin cracks.
CELLS = [(0.0, 0.0, 0.75)] + [(0.75, 0.25 * k, 0.25) for k in range(4)] + [(0.1875 * k, 0.75, 0.1875) for k in range(4)]
lava_material("meteor", parts, CELLS, GROUPS, HERE)

tris = {p.name: sum(len(f.vertices) - 2 for f in p.data.polygons) for p in parts}
print("triangles", tris, "total", sum(tris.values()))
lo = Vector((min(v.co.x for v in core.data.vertices), min(v.co.y for v in core.data.vertices), min(v.co.z for v in core.data.vertices)))
print("core size", [round(-2 * c, 2) for c in lo])

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "meteor.blend"))
if "--no-export" not in args:
    for ob in bpy.context.view_layer.objects:
        ob.select_set(ob in parts)
    bpy.ops.export_scene.gltf(filepath=OUT, use_selection=True, export_yup=True, export_apply=True,
                              export_materials="EXPORT", export_image_format="AUTO")
    print("exported", OUT)
