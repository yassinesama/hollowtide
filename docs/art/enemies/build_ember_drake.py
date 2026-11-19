"""The ember drake's own model (feel, 19 Nov, design: until now it borrows the bone dragon, shrunk to 0.6 and tinted red).
Built with the boss kit (unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py): our own bone pieces, each skinned wholly
to one bone of a Quaternius rig, so every animation of the pack plays. The rig is the Stegosaurus (the same bone names as
the dragon's Apatosaurus), whose low stance makes a drake, not a long necked dragon: charred dark bones, an ember core
glowing in the ribs, a sail of spikes tipped with embers, folded bony wings, a long lizard skull with fire in its jaws.
19 Nov, his verdict on the 2.4 m drake: "the dragon should be big because we have to see it". LENGTH (nose to tail, metres,
DRAKE_LEN to change it) is content's size: world draws a boss model at the size it was built. Pictures first.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_ember_drake.py
Pictures go to docs/playtest/2026-11-19-ember-drake/. The glb goes to a scratch folder (DRAKE_OUT to change it).
Animations, as the pack names them: Armature|Stegosaurus_Attack (the breath), _Death, _Idle, _Jump, _Run, _Walk.
"""
import math
import os
import subprocess
import sys

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
KIT = REPO + "/unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py"
VENDOR = "/Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza"
PICS = REPO + "/docs/playtest/2026-11-19-ember-drake/"
OUT = os.environ.get("DRAKE_OUT", "/tmp/ember_drake_out")
LENGTH = float(os.environ.get("DRAKE_LEN", "4.5"))
K = LENGTH / 2.4   # the pictures were framed for the 2.4 m drake
os.makedirs(PICS, exist_ok=True)
os.makedirs(OUT, exist_ok=True)

sys.argv = [sys.argv[0], "--", VENDOR, OUT, PICS]
ns = {"__file__": KIT, "__name__": "boss_kit"}
src = open(KIT).read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, KIT, "exec"), ns)
Vector, Matrix = ns["Vector"], ns["Matrix"]
Rig, Skin = ns["Rig"], ns["Skin"]
vertebra, hoop, leg_chain, paw, eyes, polyline, spike = (ns[k] for k in ("vertebra", "hoop", "leg_chain", "paw", "eyes", "polyline", "spike"))
UP, FWD = ns["UP"], ns["FWD"]

# The drake's own colours, after the boss kit's (every kit colour keeps its cell). The glow is ember orange.
# 19 Nov (design: it read as mud brown): the bones a deep ember red, the discs between them and the bands hot orange
# (the cracks), the wing skin bright ember, so "ember" is what you see first.
ns["COLOURS"].update({"char": (0.95, 0.45, 0.1), "char_light": (0.52, 0.2, 0.12), "ember": (1.0, 0.62, 0.15), "ash": (0.75, 0.68, 0.6),
                      "wing": (0.9, 0.3, 0.08)})
ns["GLOW"] = (1.0, 0.42, 0.06)
RECOLOUR = {"bone": "char_light", "bone_dark": "char", "band": "ember", "claw": "ash", "tooth": "ash"}


def build_drake(length):
    rig = Rig(os.path.join(VENDOR, "Stegosaurus_eFcNbOlpvl.glb"))
    # The Stegosaurus carries its head low and its hips high: lift the neck and head a little for a drake's proud neck.
    for bone, angle in (("Shoulders", -16), ("Neck", -34), ("Head", 38), ("Tail2", 8), ("Tail3", 14)):
        rig.bend(bone, angle)
    rig.fit(length, skip=("Tail5",))
    s = Skin()
    H = rig.head
    lo, hi = rig.box("Torso")
    u = (hi.x - lo.x) / 2

    print("bones with body around them:", sorted(k for k in rig.cluster if rig.has(k)))

    def top(b, d=0.5):
        if not rig.has(b):   # no body on this bone (the Stegosaurus has none on its Hips): from its joint
            return Vector((0, H[b].y, H[b].z + u * (1.0 - d)))
        l, h = rig.box(b)
        c = rig.centre(b)
        return Vector((0, c.y, h.z - u * d))

    def mid(b, dz=0.0):
        if not rig.has(b):
            return Vector((0, H[b].y, H[b].z + dz))
        c = rig.centre(b)
        return Vector((0, c.y, c.z + dz))

    nodes = [("Neck", H["Head"]), ("Neck", mid("Neck", u * 0.3)), ("Shoulders", mid("Shoulders", u * 0.5)),
             ("Torso", top("Torso", 0.6)), ("Hips", top("Hips", 0.6)), ("Back", top("Back", 0.7)),
             ("Tail1", mid("Tail1", u * 0.4)), ("Tail2", mid("Tail2", u * 0.1)), ("Tail3", mid("Tail3")), ("Tail4", mid("Tail4"))]
    chain = polyline(nodes, u * 0.42)
    n = len(chain)
    for i, (b, p, tan, t) in enumerate(chain):
        r = u * (0.42 if t < 0.2 else 0.5 if t < 0.55 else max(0.16, 0.5 - (t - 0.55) * 0.85))
        back = tan if tan.length > 0 else Vector((0, 1, 0))
        sail = 0.0
        if 0.18 < t < 0.75:   # the sail: tall spikes along the back, tallest over the hips
            sail = u * (1.0 + 1.3 * math.sin(math.pi * (t - 0.18) / 0.57)) * (1.0 if i % 2 == 0 else 0.7)
        elif t >= 0.75:
            sail = u * 0.5 * (1.0 - t) * 4 if i % 2 == 0 else 0.0
        vertebra(s, p, r, b, spike_len=sail, seed=60 + i, back=back)
        if sail > u * 1.2 and i % 2 == 0:   # a little flame licking off each tall spike's tip
            tip = p + UP * (r * 0.7 + sail * 0.95) + back * sail * 0.55
            s.blade(tip - UP * u * 0.1, tip + UP * u * 0.55 + back * u * 0.25, u * 0.2, u * 0.08, "glow", b)
    end = chain[-1][1]
    s.rod(end, end + chain[-1][2] * u * 1.0, u * 0.18, 0.0, "bone", chain[-1][0], sides=8)

    # Ribs round an ember core, wide and low.
    y0, y1 = rig.box("Torso")[0].y + u * 0.2, H["Hips"].y - u * 0.1
    bottom = rig.box("Torso")[0].z - u * 0.1
    for i in range(4):
        y = y0 + (y1 - y0) * i / 3
        spine = min(chain, key=lambda e: abs(e[1].y - y))[1].z
        bone = "Torso" if y < H["Torso"].y else "Hips"
        hoop(s, y, u * 1.35 * (1.0 - 0.06 * abs(i - 1.5)), spine, bottom + u * 0.1 * abs(i - 1.5), u * 0.22, bone, gap=0.12)
    core = Vector((0, (y0 + y1) / 2, bottom + (top("Torso").z - bottom) * 0.45))
    s.ball(core, u * 0.7, "glow", "Torso", squash=(0.9, 1.4, 0.85))

    for side in ("L", "R"):
        x = "." + side
        sx = 1.0 if side == "L" else -1.0
        sh, hp = H["FrontUpLeg" + x], H["BackUpLeg" + x]
        s.ball(Vector((sx * u * 1.05, sh.y, sh.z + u * 0.6)), u * 0.45, "bone", "FrontLeg" + x, squash=(0.4, 1.0, 1.2))
        s.ball(Vector((sx * u * 1.05, hp.y, hp.z + u * 0.4)), u * 0.55, "bone_dark", "BackLeg" + x, squash=(0.45, 1.2, 0.9))
        leg_chain(s, rig, [("FrontUpLeg" + x, "FrontUpLeg" + x, "FrontLowLeg" + x), ("FrontLowLeg" + x, "FrontLowLeg" + x, "FrontFoot" + x)], u * 0.36,
                  band_at="FrontLowLeg" + x, band_t=0.7, knob=1.35, end_knob=False)
        leg_chain(s, rig, [("BackUpLeg" + x, "BackUpLeg" + x, "BackLowLeg" + x), ("BackLowLeg" + x, "BackLowLeg" + x, "BackFoot" + x)], u * 0.42,
                  band_at="BackLowLeg" + x, band_t=0.7, knob=1.35, end_knob=False)
        for b in ("FrontFoot", "BackFoot"):
            paw(s, rig, b + x, claws=3, size=u * 0.5)
        # A folded wing on the shoulders: an arm bone up and back, three long finger bones lying back along the flank,
        # charred skin between them (thin blades), an ember claw at the wrist.
        root = Vector((sx * u * 0.9, sh.y + u * 0.2, top("Shoulders").z - u * 0.2))
        # 19 Nov (big drake): spread wider and flatter, so the red skin makes a broad shape seen from the play camera.
        wrist = root + Vector((sx * u * 1.9, u * 0.3, u * 1.7))
        s.rod(root, wrist, u * 0.2, u * 0.15, "bone", "Shoulders", sides=8, knobs=1.3)
        s.ball(wrist + Vector((0, -u * 0.15, u * 0.15)), u * 0.12, "glow", "Shoulders")
        tips = [root + Vector((sx * u * (4.0 - 0.6 * k), u * (1.4 + 1.2 * k), u * (1.0 - 0.5 * k))) for k in range(3)]
        for k, tip in enumerate(tips):
            s.rod(wrist, tip, u * 0.12, u * 0.03, "bone", "Shoulders", sides=6)
        for a, b in ((root, tips[2]), (tips[0], tips[1]), (tips[1], tips[2])):   # the skin: a sheet from the wrist to each pair of fingers
            pts = [wrist, a, b]
            s.add_bm(_tri(pts), Matrix.Identity(4), "wing", "Shoulders")

    # The skull: long and low like a lizard's, horns swept back, the lower jaw open on fire.
    J = H["Head"]
    L = u * 3.2
    C = J + FWD * L * 0.2 + UP * L * 0.1
    s.box(C, Vector((L * 0.5, L * 0.5, L * 0.4)), "bone", "Head", bevel=0.18)
    snout = C + FWD * L * 0.55 + UP * (-L * 0.06)
    s.box(snout, Vector((L * 0.36, L * 0.75, L * 0.22)), "bone", "Head", bevel=0.18)
    for sx in (-1.0, 1.0):
        s.ball(snout + Vector((sx * L * 0.08, -L * 0.36, L * 0.08)), L * 0.04, "socket", "Head")   # nostrils
        for i in range(3):   # teeth down each side
            p = Vector((sx * L * 0.15, snout.y - L * 0.3 + L * 0.2 * i, snout.z - L * 0.1))
            s.rod(p, p + Vector((0, 0, -L * 0.14)), L * 0.05, 0.0, "tooth", "Head", sides=5)
    hinge = C + FWD * L * 0.15 + UP * (-L * 0.2)
    d = (FWD * math.cos(math.radians(30)) - UP * math.sin(math.radians(30)))
    s.box(hinge + d * L * 0.4, Vector((L * 0.32, L * 0.78, L * 0.12)), "bone", "Head", rot=Matrix.Rotation(math.radians(30), 3, "X"), bevel=0.18)
    s.ball(C + FWD * L * 0.45 + UP * (-L * 0.24), L * 0.15, "glow", "Head", squash=(1.0, 1.8, 0.8))   # fire in the jaws
    eyes(s, C + FWD * L * 0.22 + UP * L * 0.08, L * 0.17, L * 0.1, "Head")
    for sx in (-1.0, 1.0):   # two pairs of horns swept back
        pts = [C + Vector((sx * L * (0.18 + 0.1 * t), L * (-0.05 + 0.9 * t), L * (0.18 + 0.25 * t * t))) for t in [i / 7 for i in range(8)]]
        s.tube(pts, 0, "bone", "Head", sides=7, taper=[L * 0.11 * (1 - i / 7) + 0.004 for i in range(8)])
        pts = [C + Vector((sx * L * (0.25 + 0.05 * t), L * (0.05 + 0.5 * t), L * (-0.02 + 0.06 * t))) for t in [i / 5 for i in range(6)]]
        s.tube(pts, 0, "bone_dark", "Head", sides=6, taper=[L * 0.07 * (1 - i / 5) + 0.003 for i in range(6)])
    s.colour = [RECOLOUR.get(c, c) for c in s.colour]
    return rig, s


def _tri(pts):
    import bmesh
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in pts]
    bm.faces.new(vs)
    bm.faces.new(list(reversed([bm.verts.new(p) for p in pts])))   # both sides, so the skin shows from either way
    return bm


# ---- the pictures: the game's light ground and camera, labelled frames, the breath at full effect.
import bpy
from mathutils import Vector as V

WALLS = REPO + "/unity/Assets/Hollowtide/Art/Feel/walls/"
BONE_DRAGON = REPO + "/unity/Assets/Hollowtide/Art/Models/bosses/bone_dragon.glb"
LABEL = REPO + "/docs/art/wood-set/label_picture.py"


def stage():
    sc = bpy.context.scene
    g = bpy.data.meshes.new("ground")
    g.from_pydata([(-200, -200, 0), (200, -200, 0), (200, 200, 0), (-200, 200, 0)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new("grass")
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    g.materials.append(m)
    sc.collection.objects.link(bpy.data.objects.new("ground", g))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle = 2.2, math.radians(8)
    sun.rotation_euler = (math.radians(45), math.radians(20), math.radians(-30))
    sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (1.0, 1.0, 1.0, 1.0), 0.62
    sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.view_settings.view_transform = "Standard"
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    return sc, cam


def aim(cam, target, far, pitch, turn=0.0, lens_game=True):
    p, t = math.radians(pitch), math.radians(turn)
    d = V((math.sin(t) * math.cos(p), math.cos(t) * math.cos(p), math.sin(p)))   # from the south (+y) by default
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0 if lens_game else 30.0)
    cam.location = V(target) + d * far
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def shoot(sc, path, labels, y="20"):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    from bpy_extras.object_utils import world_to_camera_view
    items = ["%s@%d" % (n, int(world_to_camera_view(sc, sc.camera, V(at)).x * sc.render.resolution_x)) for n, at in labels]
    for k, item in enumerate(items):   # one label per call, each a little lower, so close neighbours never overlap
        subprocess.run(["python3", LABEL, path, path, str(int(y) + k * 70 * (len(items) > 1 and sc.render.resolution_x > 2000))] + [item], check=True)
    return path


def pose(action, share):
    arm = rig.arm
    arm.animation_data_create()
    if action is None:
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
    else:
        act = next(a for a in bpy.data.actions if a.name.endswith(action))
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        bpy.context.scene.frame_set(int(f0 + (f1 - f0) * share))
    bpy.context.view_layer.update()


def mouth():
    """The front of the fire in the jaws, as posed: the farthest forward point of the glow mesh's head pieces."""
    g = bpy.data.objects["ember_drake_glow"]
    ev = g.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = ev.to_mesh()
    pts = [g.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return min(pts, key=lambda p: p.y)


def static(skin, name):
    """A Skin with no rig as one object, glow faces in the glow material (the fire)."""
    me = bpy.data.meshes.new(name)
    me.from_pydata(skin.v, [], skin.f)
    me.materials.append(bone_mat)
    me.materials.append(glow_mat)
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        c = skin.colour[poly.index]
        poly.material_index = 1 if c == "glow" else 0
        for li in poly.loop_indices:
            uv.uv[li].vector = ns["cell_uv"]("bone" if c == "glow" else c)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def fire_cone(m, d, reach, half_deg, stop_on_wall=False, seed=3):
    """The breath: a cone of flames from the mouth along d, half_deg wide on each side. On a stone wall it stops dead at
    reach and splashes sideways along the wall's face; on wood it reaches the wall and sets it alight."""
    import random
    rng = random.Random(seed)
    s = Skin()
    side = V((-d.y, d.x, 0.0)).normalized()
    for k in range(70):
        t = rng.uniform(0.08, 1.0) ** 0.8
        spread = math.tan(math.radians(half_deg)) * t * reach
        p = m + d * t * reach + side * rng.uniform(-spread, spread) + UP * rng.uniform(-spread * 0.35, spread * 0.45)
        p.z = max(p.z, 0.15)
        size = 0.12 + 0.3 * t
        s.blade(p, p + UP * size * 1.6 + d * size * 0.5, size * 0.55, size * 0.25, "glow" if k % 3 else "ember", "x", side=side)
    for k in range(10):   # the hot core near the jaws
        t = k / 10
        s.ball(m + d * t * reach * 0.5, 0.08 + 0.12 * t, "glow", "x")
    if stop_on_wall:
        at = m + d * reach
        for k in range(16):   # splashing out along the stone face, none past it
            x = (k - 7.5) / 7.5
            p = V((at.x, at.y, 0.0)) + side * x * 1.6 - d * 0.15 + UP * (0.2 + 0.9 * (1 - abs(x)) * rng.uniform(0.6, 1.0))
            s.blade(p, p + UP * 0.45 - d * 0.25, 0.22, 0.1, "glow" if k % 2 else "ember", "x", side=side)
    return static(s, "breath")


def wall_row(kind, piece, centre, along, count=4):
    """A short wall of count pieces across the fire, from Art/Feel/walls, standing on the ground."""
    made = []
    for k in range(count):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=WALLS + kind + ".glb")
        new = [o for o in bpy.data.objects if o not in before]
        keep = next(o for o in new if o.type == "MESH" and o.name.startswith(kind + "_" + piece))
        for o in new:
            if o is not keep:
                bpy.data.objects.remove(o)
        keep.parent = None
        keep.rotation_euler = (0.0, 0.0, math.atan2(along.y, along.x) - math.pi / 2)
        keep.location = centre + along * (k - (count - 1) / 2)
        bpy.context.view_layer.update()
        low = min((keep.matrix_world @ v.co).z for v in keep.data.vertices)
        keep.location.z -= low
        made.append(keep)
    return made


def wall_fire(walls, seed=5):
    """Flames standing on a burning wooden wall."""
    import random
    rng = random.Random(seed)
    s = Skin()
    for w in walls:
        c = w.location
        for k in range(5):
            p = c + V((rng.uniform(-0.45, 0.45), rng.uniform(-0.1, 0.1), rng.uniform(0.4, 1.4)))
            h = rng.uniform(0.35, 0.7)
            s.blade(p, p + UP * h, h * 0.35, h * 0.15, "glow" if k % 2 else "ember", "x")
    return static(s, "wall_fire")


rig, skin = build_drake(LENGTH)
bone_mat, glow_mat = ns["palette_material"](), ns["glow_material"]()
ob = ns["export"]("ember_drake", rig, skin, bone_mat, glow_mat)
print("ember_drake:", len(skin.f), "faces;", sorted(a.name for a in bpy.data.actions))
sc, cam = stage()
shots = []

# 1. Game size, the game's camera and ground, beside the bone dragon it borrowed until now (the dragon at its own size 4).
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=BONE_DRAGON)
dragon = [o for o in bpy.data.objects if o not in before]
# Both side on (walking to the left of the picture), the dragon 7 m to the east of the drake, so the camera sees their length.
def turn(obs, deg):
    """Turns these top level objects about the ground under each one (glTF roots use quaternions, so through the matrix)."""
    for o in obs:
        if o.parent is None:
            c = o.matrix_world.translation.copy()
            o.matrix_world = Matrix.Translation(c) @ Matrix.Rotation(math.radians(deg), 4, "Z") @ Matrix.Translation(-c) @ o.matrix_world


def top_of(o):
    while o.parent is not None:
        o = o.parent
    return o


drake_top = list({top_of(o) for o in bpy.data.objects if o is rig.arm or o.name.startswith("ember_drake")})
print("drake top objects:", [o.name for o in drake_top])
for o in dragon:
    if o.parent is None:
        o.location.x += 7.0
bpy.context.view_layer.update()
turn(dragon, 90)
turn(drake_top, 90)
pose("Walk", 0.3)
# 1a. The real play camera (CameraRig at its starting distance 46 m: 40 degree lens, pitch 47), a 16:9 frame: what he sees.
sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
aim(cam, (3.5, 0.0, 0.0), 46.0, 47.0)
shots.append(shoot(sc, PICS + "drake_1_play.png", [("drake", (0.0, 0.0, 0.0)), ("dragon", (7.0, 0.0, 0.0))]))
# 1b. Closer (16 m), the same pitch.
sc.render.resolution_x, sc.render.resolution_y = 2700, 900
aim(cam, (3.5, 0.0, 1.2), 16.0, 47.0)
shots.append(shoot(sc, PICS + "drake_1_game.png", [("ember drake (new, %.1f long)" % LENGTH, (0.0, 0.0, 0.0)), ("bone dragon (size 4)", (7.0, 0.0, 0.0))]))
dims = {}
for name, obs in (("drake", [o for o in bpy.data.objects if o.name.startswith("ember_drake") and o.type == "MESH"]), ("dragon", [o for o in dragon if o.type == "MESH"])):
    pts = []
    for o in obs:
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = ev.to_mesh()
        pts += [o.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
    dims[name] = tuple(round(max(p[i] for p in pts) - min(p[i] for p in pts), 2) for i in range(3))
print("SIZES (wide, long, tall) at walk:", dims)
turn(drake_top, -90)
for o in dragon:
    o.hide_render = True
    for c in o.children_recursive:
        c.hide_render = True

# 2. Walk and rest, a closer look from the front left.
sc.render.resolution_x, sc.render.resolution_y = 900, 700
for k, (lab, act, share) in enumerate((("rest", None, 0.0), ("walk", "Walk", 0.3), ("walk, other foot", "Walk", 0.7))):
    pose(act, share)
    aim(cam, (0.0, -0.2 * K, 0.7 * K), 5.2 * K, 30.0, 145.0)   # from its front left: it faces -y
    shots.append(shoot(sc, PICS + "drake_2_%d.png" % k, [(lab, (0.0, 0.0, 0.0))]))

# 3. The breath at full effect: on a plank wall it reaches and sets it burning; on a stone wall it stops dead.
pose("Attack", 0.5)
m = mouth()
d = (FWD + V((0.0, 0.0, -0.12))).normalized()
for lab, kind, piece, stop in (("breath: the plank wall catches fire", "wall_plank", "charred", False),
                               ("breath: stopped dead by a stone wall", "wall_stone", "fresh", True)):
    reach = 6.0   # content's breathTiles
    at = V((m.x, m.y, 0.0)) + V((d.x, d.y, 0.0)).normalized() * reach
    walls = wall_row(kind, piece, at + V((0.0, -0.25, 0.0)), V((1.0, 0.0, 0.0)))
    fire = fire_cone(m, d, reach, 30.0, stop_on_wall=stop)
    extra = [] if stop else [wall_fire(walls)]
    sc.render.resolution_x, sc.render.resolution_y = 1350, 700
    aim(cam, (m.x - 0.8, m.y - 2.6, 0.9), 12.5, 28.0, -62.0)
    shots.append(shoot(sc, PICS + "drake_3_%s.png" % kind, [(lab, (m.x, m.y - 2.6, 0.0))]))
    for o in walls + [fire] + extra:
        o.hide_render = True

subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", PICS + "row_walk.png"] + shots[2:5], check=True)
subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", PICS + "row_breath.png"] + shots[5:7], check=True)
subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", "-v", PICS + "ember_drake.png", shots[1], PICS + "row_walk.png", PICS + "row_breath.png"], check=True)
print("PICTURE", PICS + "ember_drake.png")
