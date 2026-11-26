# Pictures of the necromancer's meteor (docs/art/meteor/meteor.blend) and of where it lands (impact.blend) for his
# review, drawn with glow (Eevee plus a bloom in the compositor):
#   sides   the finished ball at full glow from four sides (front, his left, back, his right), close up
#   stages  the meteor growing above the necromancer, four moments seen from the game's high camera:
#           0.0 the stones tear loose from the ground, 0.35 they rise and swirl in, 0.7 they lock on and the core
#           fades in, 1.0 the full burning ball. The glow at each moment is written under the picture (world drives it).
#   crater  the crater from four sides (north, east, south, west), hot, on the scorch, from 35 degrees up
#   debris  the five burning chunks in a row, from four sides
#   landing the whole landing from the game's high camera: just after the blast, cooling, cold, and the scorch from above
# Run: blender -b -P docs/art/meteor/shoot_meteor.py -- sides|stages|crater|debris|landing <out.png>
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Euler, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
CHAR = os.path.join(ROOT, "unity/Assets/Hollowtide/Resources/Characters")
args = sys.argv[sys.argv.index("--") + 1:]
mode, out = args[0], os.path.abspath(args[1])

IMPACT = mode in ("crater", "debris", "landing")   # where it lands: docs/art/meteor/impact.blend (build_impact.py)
bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "impact.blend" if IMPACT else "meteor.blend"))
scene = bpy.context.scene
mat = bpy.data.materials["meteor_impact" if IMPACT else "meteor"]
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
if not IMPACT:
    core = bpy.data.objects["core"]
    stones = sorted((o for o in bpy.data.objects if o.name.startswith("stone_")), key=lambda o: o.name)
    home = {s.name: (s.location.copy(), s.rotation_quaternion.copy()) for s in stones}

# Look: Eevee, a dusk sky, one low sun for the rock's shape, bloom so the cracks glow.
for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass
scene.render.resolution_x = scene.render.resolution_y = 720
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in bpy.types.ColorManagedViewSettings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
scene.view_settings.look = "None"
world = bpy.data.worlds.new("dusk")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.045, 0.05, 0.075, 1)
bg.inputs["Strength"].default_value = 1.0
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 1.6
sun.data.color = (0.75, 0.8, 1.0)
sun.rotation_euler = Euler((math.radians(50), 0, math.radians(35)))
scene.collection.objects.link(sun)
fire = bpy.data.objects.new("fire", bpy.data.lights.new("fire", "POINT"))
fire.data.color = (1.0, 0.45, 0.12)
fire.data.shadow_soft_size = 0.4
fire.data.use_shadow = False
scene.collection.objects.link(fire)


def bloom():
    """A glare on the bright parts, the way a game's bloom does it. Blender 5 builds the compositor as a node group."""
    try:
        ng = bpy.data.node_groups.new("comp", "CompositorNodeTree")
        scene.compositing_node_group = ng
        ng.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        rl = ng.nodes.new("CompositorNodeRLayers")
        gl = ng.nodes.new("CompositorNodeGlare")
        go = ng.nodes.new("NodeGroupOutput")
        for key, val in (("Type", "Bloom"), ("Quality", "High"), ("Threshold", 2.5), ("Strength", 0.3), ("Size", 0.08)):
            if key in gl.inputs:
                try:
                    gl.inputs[key].default_value = val
                except (TypeError, ValueError):
                    pass
        ng.links.new(rl.outputs["Image"], gl.inputs["Image"])
        ng.links.new(gl.outputs["Image"], go.inputs[0])
    except Exception as e:  # an older Blender: render without the glare
        print("no bloom:", e)


if not os.environ.get("NOBLOOM"):
    bloom()


def glow(g):
    """g from 0 to 1, what world drives: the cracks' brightness and the fire light."""
    bsdf.inputs["Emission Strength"].default_value = 0.2 + 5.0 * g * g
    fire.data.energy = 250 * g


def camera(ortho):
    cd = bpy.data.cameras.new("cam")
    if ortho:
        cd.type = "ORTHO"
        cd.ortho_scale = ortho
    else:
        cd.lens = 50
    cam = bpy.data.objects.new("cam", cd)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def aim(cam, target, d, dist):
    cam.location = target + d.normalized() * dist
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def sheet(paths, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    w, h = imgs[0].size
    full = np.zeros((h, w * len(imgs), 4), dtype=np.float32)
    for n, im in enumerate(imgs):
        px = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        full[:, n * w:(n + 1) * w] = px.reshape(h, w, 4)
    s = bpy.data.images.new("sheet", w * len(imgs), h, alpha=True)
    s.pixels.foreach_set(full.ravel())
    s.filepath_raw = out
    s.file_format = "PNG"
    s.save()
    for p in paths:
        os.remove(p)
    print("shot", out)


def temp(name):
    return os.path.join(os.path.dirname(out), f".meteor_{name}.png")


if mode == "sides":
    glow(1.0)
    fire.location = (0, 0, 0)
    fire.data.energy = 0          # the light would sit inside the ball; the sides show the model itself
    cam = camera(1.7)
    shots = []
    for name, d in (("front", (0, -1, 0.25)), ("left", (1, 0, 0.25)), ("back", (0, 1, 0.25)), ("right", (-1, 0, 0.25))):
        aim(cam, Vector((0, 0, 0)), Vector(d), 6)
        shots.append(render(temp(name)))
    sheet(shots, out)

elif mode == "stages":
    # The necromancer for scale, from the game's own model and texture, in a casting pose when the file has one.
    bpy.ops.import_scene.fbx(filepath=os.path.join(CHAR, "Skeleton_Mage.fbx"))
    mage = [o for o in bpy.context.selected_objects]
    arm = next((o for o in mage if o.type == "ARMATURE"), None)
    tex = bpy.data.images.load(os.path.join(CHAR, "skeleton_necromancer_texture.png"))
    for o in mage:
        for slot in getattr(o, "material_slots", []):
            if slot.material and slot.material.node_tree:
                b = next((n for n in slot.material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if b:
                    t = slot.material.node_tree.nodes.new("ShaderNodeTexImage")
                    t.image = tex
                    slot.material.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    acts = [a.name for a in bpy.data.actions]
    pick = next((a for a in acts if "spellcast" in a.lower() and "raise" in a.lower()), None) or \
        next((a for a in acts if "spellcast" in a.lower()), None) or next((a for a in acts if "idle" in a.lower()), None)
    print("mage clips", len(acts), "using", pick)
    if arm and pick:
        arm.animation_data_create()
        arm.animation_data.action = bpy.data.actions[pick]
        f0, f1 = bpy.data.actions[pick].frame_range
        scene.frame_set(int(f0 + (f1 - f0) * 0.5))
    # Make him 1.9 m tall, feet on the ground at the origin.
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in mage if o.type == "MESH" for c in o.bound_box]
    top = max(p.z for p in pts) - min(p.z for p in pts)
    root = next(o for o in mage if o.parent is None)
    root.scale = root.scale * (1.9 / top)
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in mage if o.type == "MESH" for c in o.bound_box]
    root.location.z -= min(p.z for p in pts)

    ground = bpy.data.objects.new("ground", bpy.data.meshes.new("ground"))
    g = 9.0
    ground.data.from_pydata([(-g, -g, 0), (g, -g, 0), (g, g, 0), (-g, g, 0)], [], [(0, 1, 2, 3)])
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.11, 0.13, 0.08, 1)
    ground.data.materials.append(gm)
    scene.collection.objects.link(ground)

    ball = Vector((0, -0.2, 3.7))             # the ball's centre, well above his hat so the high camera sees it clear
    cam = camera(None)
    shots = []
    for s, gv in ((0.0, 0.12), (0.35, 0.3), (0.7, 0.5), (1.0, 1.0)):
        rise = min(1.0, s / 0.7)              # the stones fly in during the first 70%
        ease = 1 - (1 - rise) ** 3
        for i, st in enumerate(stones):
            loc, rot = home[st.name]
            a = i * 2 * math.pi / len(stones) + 0.4
            start = Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, 0.05))
            # A swirl: the stones turn a quarter around him on the way up.
            turn = (1 - ease) * 1.4
            mid = start.lerp(ball + loc, ease)
            r = Vector((mid.x - ball.x, mid.y - ball.y, 0))
            mid = Vector((ball.x + r.x * math.cos(turn) - r.y * math.sin(turn), ball.y + r.x * math.sin(turn) + r.y * math.cos(turn), mid.z))
            st.location = mid
            st.rotation_quaternion = rot
        core.hide_render = s < 0.7
        core.location = ball
        core.scale = (0.7,) * 3 if s < 1.0 else (1, 1, 1)
        fire.location = ball
        glow(gv)
        aim(cam, Vector((0, 0, 2.2)), Vector((0, -math.cos(math.radians(52)), math.sin(math.radians(52)))), 8)
        shots.append(render(temp(f"s{int(s * 100)}")))
    sheet(shots, out)

else:
    # Daylight for the landing, so the earth and turf read as they do in the game; the fire light sits in the hole.
    sun.data.energy, sun.data.color = 3.2, (1.0, 0.95, 0.88)
    bg.inputs["Color"].default_value = (0.35, 0.42, 0.55, 1)
    fire.location = (0, 0, 0.6)
    obs = bpy.data.objects
    debris = sorted((o for o in obs if o.name.startswith("debris_")), key=lambda o: o.name)
    crater = [obs[n] for n in ("crater_rim", "crater_floor", "crater_heart", "scorch", "ground")]
    four = (("north", (0, 1, 0.7)), ("east", (-1, 0, 0.7)), ("south", (0, -1, 0.7)), ("west", (1, 0, 0.7)))
    shots = []
    if mode == "crater":
        for d in debris:
            d.hide_render = True
        glow(1.0)
        fire.data.energy = 60
        cam = camera(4.6)
        for name, d in four:
            aim(cam, Vector((0, 0, 0.15)), Vector(d), 12)
            shots.append(render(temp(name)))
    elif mode == "debris":
        for o in crater:
            o.hide_render = True
        glow(1.0)
        fire.data.energy = 0
        for n, d in enumerate(debris):
            d.location = (0.0, (n - 2) * 0.7, d.dimensions.z * 0.5)
        cam = camera(3.8)
        for name, d in four:
            aim(cam, Vector((0, 0, 0.15)), Vector(d), 12)
            shots.append(render(temp(name)))
    elif mode == "landing":
        cam = camera(None)
        high = Vector((0, -math.cos(math.radians(52)), math.sin(math.radians(52))))
        for name, g in (("hot", 1.0), ("cooling", 0.45), ("cold", 0.0)):
            glow(g)
            fire.data.energy = 120 * g
            aim(cam, Vector((0, 0, 0)), high, 11)
            shots.append(render(temp(name)))
        for o in crater[:3] + debris:
            o.hide_render = True
        cam.data.type, cam.data.ortho_scale = "ORTHO", 7.0
        aim(cam, Vector((0, 0, 0)), Vector((0, -0.001, 1)), 10)
        shots.append(render(temp("scorch")))
    sheet(shots, out)
