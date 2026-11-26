"""The cartoon shock (art, 26 Nov, card FTT-249 electrified-look; his words: "when stunned by lightning we see the monster
being electrified, as a cartoon"). Pictures only: the look is data (docs/art/shock/shock.json) that the drawing plays on ANY
monster, whatever draws it (crowd, creature, posed, boss), so nothing here is per monster.

What the pictures show, on the game's own models (the pack runner, the shield giant, the bone hound):
  copper jolt (0.2 s)   one bright flash with a dark outline, one bolt on the body, a few sparks
  silver stun (1 s)     the hit (bright), the flicker (dark body, bright outline, bolts crawling, sparks, hair or bones
                        standing up, shake lines), the end (sooty body, the hair still up, a puff of smoke)
and a meteor and a catapult stone zapped in the air by the lightning tower: the hit, the burst, the fall.

Every number the pictures use is read from shock.json, so what he says yes to is what world gets.

Run headless (no game files are written):
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/shock/build_shock.py
Pictures go to docs/playtest/2026-11-26-electrified/. SHOCK_ONLY=runner|giant|hound|meteor|stone draws one strip.
"""
import json
import math
import os
import random
import subprocess

import bpy
from mathutils import Vector

exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/enemies/new_monster.py").read(), globals())

PICS = REPO + "/docs/playtest/2026-11-26-electrified/"
os.makedirs(PICS, exist_ok=True)
LOOK = json.load(open(REPO + "/docs/art/shock/shock.json"))
SHOCK, ZAP = LOOK["shock"], LOOK["zappedInAir"]
ONLY = os.environ.get("SHOCK_ONLY", "")
ART = REPO + "/unity/Assets/Hollowtide/Art/"
random.seed(7)

sc, cam, MAT = stage()
sc.render.resolution_x, sc.render.resolution_y = 760, 760
MADE = []      # what the current frame added, removed before the next


# ---- materials

def emit(name, rgb, strength=1.0, cull=False):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        e = nt.nodes.new("ShaderNodeEmission")
        o = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(e.outputs[0], o.inputs[0])
    e = next(n for n in m.node_tree.nodes if n.type == "EMISSION")
    e.inputs["Color"].default_value = (*rgb, 1.0)
    e.inputs["Strength"].default_value = strength
    m.use_backface_culling = cull
    return m


def flat(name, rgb, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Roughness"].default_value = rough
    return m


# ---- the body: bright, dark, sooty, or as it is

SAVED = {}


def meshes(objs):
    return [o for o in objs if o.type == "MESH" and not o.hide_render]


def body_paint(objs, mode, height):
    """mode: plain, bright, dark, soot. Bright and dark swap every slot for one flat colour and add an outline shell
    (an inverted copy pushed out, the cartoon ink line), as SHOCK.body says."""
    B = SHOCK["body"]
    for o in meshes(objs):
        if o.name not in SAVED:
            SAVED[o.name] = [s.material for s in o.material_slots]
        for md in [m for m in o.modifiers if m.name == "shock_outline"]:
            o.modifiers.remove(md)
        o.data.materials.clear()
        for m in SAVED[o.name]:
            o.data.materials.append(m)
        if mode == "plain":
            continue
        if mode == "soot":
            soot = flat("soot", B["soot"])
            for i in range(len(o.data.materials)):
                o.data.materials[i] = soot
            continue
        fill = emit("fill_" + mode, B[mode], B[mode + "Strength"])
        line = emit("line_" + mode, B[mode + "Outline"], B[mode + "OutlineStrength"], cull=True)
        n = len(o.data.materials)
        for i in range(n):
            o.data.materials[i] = fill
        o.data.materials.append(line)
        md = o.modifiers.new("shock_outline", "SOLIDIFY")
        md.thickness = -B["outline"] * height / max(o.matrix_world.to_scale().x, 1e-3)
        md.offset = 1.0
        md.use_flip_normals = True
        md.use_rim = False
        md.material_offset = n


def body_points(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in meshes(objs):
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        pts += [o.matrix_world @ v.co for v in me.vertices]
        ev.to_mesh_clear()
    return pts


def bounds(pts):
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


# ---- the marks: bolts, sparks, hair, shake lines, smoke, the glow on the ground

def polyline(name, pts, width, mat):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = width
    cu.bevel_resolution = 1
    sp = cu.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (p.x, p.y, p.z, 1.0)
    ob = bpy.data.objects.new(name, cu)
    ob.data.materials.append(mat)
    ob.visible_shadow = False
    sc.collection.objects.link(ob)
    MADE.append(ob)
    return ob


def zigzag(a, b, zigs, jag, rng):
    d = b - a
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    side.normalize()
    up = d.cross(side).normalized()
    pts = [a]
    for i in range(1, zigs):
        t = i / zigs
        k = (1 if i % 2 else -1) * jag * d.length * rng.uniform(0.6, 1.0)
        pts.append(a + d * t + side * k + up * rng.uniform(-0.5, 0.5) * jag * d.length)
    pts.append(b)
    return pts


def bolts(pts, height, count, rng, tag):
    A = SHOCK["arcs"]
    core = emit("bolt_core", A["core"], A["coreStrength"])
    glow = emit("bolt_glow", A["glow"], A["glowStrength"])
    for i in range(count):
        a = rng.choice(pts)
        near = [p for p in pts if A["reach"][0] * height < (p - a).length < A["reach"][1] * height]
        if not near:
            continue
        b = rng.choice(near)
        line = zigzag(a, b, A["zigs"], A["jag"], rng)
        polyline("%s_bolt%d" % (tag, i), line, A["width"] * height, core)
        polyline("%s_boltg%d" % (tag, i), line, A["width"] * height * 2.6, glow)
        # a short fork off the middle, outward
        mid = line[len(line) // 2]
        out = mid + (mid - centre(pts)).normalized() * A["fork"] * height
        polyline("%s_fork%d" % (tag, i), zigzag(mid, out, 3, A["jag"], rng), A["width"] * height * 0.7, core)


def centre(pts):
    lo, hi = bounds(pts)
    return (lo + hi) / 2


def star(name, at, size, rgb, strength, points=4):
    me = bpy.data.meshes.new(name)
    v = [(0, 0, 0)]
    for i in range(points * 2):
        a = i * math.pi / points
        r = size if i % 2 == 0 else size * 0.28
        v.append((math.cos(a) * r, 0.0, math.sin(a) * r))
    f = [(0, 1 + i, 1 + (i + 1) % (points * 2)) for i in range(points * 2)]
    me.from_pydata(v, [], f)
    ob = bpy.data.objects.new(name, me)
    ob.location = at
    ob.data.materials.append(emit("spark_" + name[:3], rgb, strength))
    c = ob.constraints.new("TRACK_TO")
    c.target = cam
    c.track_axis = "TRACK_NEGATIVE_Y"
    c.up_axis = "UP_Z"
    ob.visible_shadow = False
    sc.collection.objects.link(ob)
    MADE.append(ob)
    return ob


def sparks(pts, height, count, rng):
    S = SHOCK["sparks"]
    c = centre(pts)
    for i in range(count):
        p = rng.choice(pts)
        out = p + (p - c).normalized() * rng.uniform(*S["flyOut"]) * height
        star("spk%d" % i, out, S["size"] * height * rng.uniform(0.6, 1.2), S["colour"], S["strength"])


def hair(pts, height, rng, bright_tips=True):
    """The cartoon hair standing up: short jagged spikes straight up from the top of the body."""
    H = SHOCK["hair"]
    lo, hi = bounds(pts)
    top = sorted(pts, key=lambda p: -p.z)[:max(8, len(pts) // 40)]
    ink = flat("hair_ink", H["colour"], 0.6)
    tip = emit("hair_tip", SHOCK["sparks"]["colour"], 3.0)
    used = []
    for i in range(H["spikes"]):
        a = None
        for _ in range(30):
            c = rng.choice(top)
            if all((c - u).length > H["apart"] * height for u in used):
                a = c
                break
        if a is None:
            continue
        used.append(a)
        lean = Vector(((a.x - (lo.x + hi.x) / 2), (a.y - (lo.y + hi.y) / 2), 0)) * H["fan"]
        b = a + Vector((0, 0, H["height"] * height * rng.uniform(0.7, 1.15))) + lean
        polyline("hair%d" % i, zigzag(a, b, 4, 0.14, rng), H["width"] * height, ink)
        if bright_tips:
            star("htp%d" % i, b, H["width"] * height * 2.4, SHOCK["sparks"]["colour"], 3.0)


def shake_lines(pts, height):
    """Cartoon shake: two short curved strokes on each side of the body, in the camera's plane."""
    K = SHOCK["shake"]
    lo, hi = bounds(pts)
    c = (lo + hi) / 2
    right = (cam.matrix_world.to_3x3() @ Vector((1, 0, 0))).normalized()
    half = max((hi - lo).x, (hi - lo).y) / 2
    mat = emit("shake_line", K["lineColour"], 2.0)
    for s in (-1, 1):
        for j in range(K["lines"]):
            off = half + (0.12 + 0.11 * j) * height
            mid = c + right * s * off
            arc = []
            for k in range(7):
                t = (k / 6 - 0.5)
                arc.append(mid + Vector((0, 0, t * 0.42 * height * (1 - 0.18 * j))) - right * s * (t * t) * 0.35 * height)
            polyline("shk%d%d" % (s, j), arc, 0.012 * height, mat)


def smoke(pts, height, rng):
    M = SHOCK["after"]
    lo, hi = bounds(pts)
    m = flat("smoke", M["smoke"], 1.0)
    for i in range(M["puffs"]):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=M["puffSize"] * height * rng.uniform(0.6, 1.1),
                                              location=(rng.uniform(lo.x, hi.x) * 0.6 + (lo.x + hi.x) * 0.2,
                                                        rng.uniform(lo.y, hi.y) * 0.6 + (lo.y + hi.y) * 0.2,
                                                        hi.z + height * (0.12 + 0.13 * i)))
        o = bpy.context.active_object
        o.data.materials.append(m)
        o.visible_shadow = False
        bpy.ops.object.shade_smooth()
        MADE.append(o)


def ground_glow(pts, height, rgb, energy):
    c = centre(pts)
    li = bpy.data.lights.new("glow", "POINT")
    li.color = rgb
    li.energy = energy * height * height
    li.shadow_soft_size = 0.3 * height
    ob = bpy.data.objects.new("glow", li)
    ob.location = c
    sc.collection.objects.link(ob)
    MADE.append(ob)


def incoming(pts, height, rng):
    """The tower's bolt coming down on it from the upper left (the game already draws this bolt; here for the story)."""
    lo, hi = bounds(pts)
    a = Vector((lo.x - 2.5 * height, hi.y + 1.5 * height, hi.z + 2.8 * height))
    b = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, hi.z * 0.8))
    line = zigzag(a, b, 9, 0.09, rng)
    polyline("in_core", line, 0.02 * height, emit("bolt_core", SHOCK["arcs"]["core"], SHOCK["arcs"]["coreStrength"]))
    polyline("in_glow", line, 0.05 * height, emit("bolt_glow", SHOCK["arcs"]["glow"], SHOCK["arcs"]["glowStrength"]))


def clear():
    for o in MADE:
        bpy.data.objects.remove(o, do_unlink=True)
    MADE.clear()


# ---- one monster's strip

def frame_shot(objs, mode, height, look, path, title, rng, jitter=0.0, holder=None):
    clear()
    if holder is not None and jitter:
        holder.location.x += jitter
    body_paint(objs, "plain" if mode in ("plain",) else ("soot" if mode == "end" else ("bright" if mode in ("hit", "jolt") else "dark")), height)
    bpy.context.view_layer.update()
    pts = body_points(objs)
    if mode == "jolt":
        bolts(pts, height, SHOCK["jolt"]["arcs"], rng, "j")
        sparks(pts, height, SHOCK["jolt"]["sparks"], rng)
        ground_glow(pts, height, SHOCK["body"]["glowLight"], SHOCK["body"]["glowEnergy"] * 0.6)
        incoming(pts, height, rng)
    elif mode == "hit":
        bolts(pts, height, 2, rng, "h")
        sparks(pts, height, SHOCK["sparks"]["perFlip"], rng)
        ground_glow(pts, height, SHOCK["body"]["glowLight"], SHOCK["body"]["glowEnergy"])
        incoming(pts, height, rng)
    elif mode == "flicker":
        bolts(pts, height, SHOCK["arcs"]["count"], rng, "f")
        sparks(pts, height, SHOCK["sparks"]["perFlip"] + 4, rng)
        hair(pts, height, rng)
        shake_lines(pts, height)
        ground_glow(pts, height, SHOCK["body"]["glowLight"], SHOCK["body"]["glowEnergy"] * 0.7)
    elif mode == "end":
        hair(pts, height, rng, bright_tips=False)
        smoke(pts, height, rng)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    _label(path, 18, [(title, 380)])
    if holder is not None and jitter:
        holder.location.x -= jitter
    return path


def strip(objs, height, look, name, aim_at, far, holder=None):
    rng = random.Random(name)
    ns["aim"](cam, aim_at, far, 32.0, 0.0, game=True)
    bpy.context.view_layer.update()
    shots = [
        frame_shot(objs, "plain", height, look, PICS + name + "_0.png", "as it walks", rng),
        frame_shot(objs, "jolt", height, look, PICS + name + "_1.png", "copper: a tiny jolt (0.2 s)", rng),
        frame_shot(objs, "hit", height, look, PICS + name + "_2.png", "silver: the hit", rng),
        frame_shot(objs, "flicker", height, look, PICS + name + "_3.png", "silver: the shock (flickers, shakes)", rng,
                   jitter=SHOCK["shake"]["metres"] * height, holder=holder),
        frame_shot(objs, "end", height, look, PICS + name + "_4.png", "silver: the end (soot, smoke)", rng),
    ]
    clear()
    body_paint(objs, "plain", height)
    out = PICS + name + "_shock.png"
    subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", out] + shots, check=True)
    print("STRIP", out)
    return out


def all_under(h):
    return [h] + list(h.children_recursive)


# ---- the three bodies

def runner():
    frame, made = ns["stand_in"]("Skeleton_Minion", "Running_C", ns["CROWD"], (1.0, 1.0, 1.0), x=0.0, lift=0.0, yaw=180.0, share=0.3)
    sc.frame_set(frame)
    h = made[-1]
    objs = [o for o in made if o.type == "MESH"]
    for o in objs:
        o.hide_render = False
    bpy.context.view_layer.update()
    lo, hi = bounds(body_points(objs))
    strip(objs, hi.z - lo.z, None, "runner", game_to_blender((0.0, 0.55, 0.0)), 3.6, holder=h)
    ns["hide"](made)


def giant():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=GIANT_GLB)
    g = [o for o in bpy.data.objects if o not in before]
    for o in g:
        o.hide_render = True
    gpose = json.load(open(GIANT_POSES))["poses"]["walk_0.550"]
    h, copies = ns["place"](g, gpose, 0.0, 0.0, 180.0, 1.0, True, "shield_husk")
    objs = [c for c in copies.values() if c.type == "MESH"]
    for o in objs:
        o.hide_render = False
    bpy.context.view_layer.update()
    lo, hi = bounds(body_points(objs))
    strip(objs, hi.z - lo.z, None, "shield_giant", game_to_blender((0.0, 2.0, 0.0)), 12.5, holder=h)
    ns["hide"](g + [h] + list(copies.values()))


def hound():
    before = set(bpy.data.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=ART + "Models/bosses/bone_hound.glb")
    new = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new if o.type == "ARMATURE"), None)
    if arm is not None:
        act = next((a for a in bpy.data.actions if a.name.endswith("Gallop")), None)
        if act is not None:
            arm.animation_data_create()
            arm.animation_data.action = act
            f0, f1 = act.frame_range
            sc.frame_set(int(f0 + (f1 - f0) * 0.35))
    h = bpy.data.objects.new("hound_h", None)
    sc.collection.objects.link(h)
    for o in new:
        if o.parent is None:
            o.parent = h
    h.rotation_euler = (0.0, 0.0, math.radians(110.0))
    objs = [o for o in new if o.type == "MESH"]
    bpy.context.view_layer.update()
    lo, hi = bounds(body_points(objs))
    strip(objs, hi.z - lo.z, None, "bone_hound", ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (hi.z - lo.z) * 0.45), 5.0, holder=h)
    ns["hide"](new + [h])


# ---- the meteor and the catapult stone zapped in the air

def load(path, at, scale):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    h = bpy.data.objects.new("h_" + os.path.basename(path), None)
    sc.collection.objects.link(h)
    for o in new:
        if o.parent is None:
            o.parent = h
    h.location = at
    h.scale = (scale, scale, scale)
    bpy.context.view_layer.update()
    return h, new


def tower_bolt(top, target, rng):
    A = SHOCK["arcs"]
    line = zigzag(top, target, 12, 0.07, rng)
    polyline("tb_core", line, 0.05, emit("bolt_core", A["core"], A["coreStrength"]))
    polyline("tb_glow", line, 0.13, emit("bolt_glow", A["glow"], A["glowStrength"]))


def ball(name, at, r, mat):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=at, segments=24, ring_count=12)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    bpy.ops.object.shade_smooth()
    MADE.append(o)
    return o


def ring(name, at, r, width, mat):
    bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=width, location=at, major_segments=48, minor_segments=8)
    o = bpy.context.active_object
    o.name = name
    o.rotation_euler = (math.radians(90), 0, 0)
    c = o.constraints.new("TRACK_TO")
    c.target = cam
    c.track_axis = "TRACK_Z"
    c.up_axis = "UP_Y"
    o.data.materials.append(mat)
    MADE.append(o)
    return o


def zapped(kind):
    """kind: meteor or stone. The rows in ZAP say how each bursts."""
    Z = ZAP[kind]
    rng = random.Random(kind)
    tower, tparts = load(ART + "Feel/wood-set/tesla_tower_iron.glb", Vector(game_to_blender((-4.0, 0.0, 1.0))), 1.0)
    top = Vector(game_to_blender((-4.0, 3.2, 1.0)))
    at = Vector(game_to_blender((1.0, Z["height"], 0.0)))
    model = ART + ("Feel/missiles/meteor.glb" if kind == "meteor" else "Feel/missiles/rock.glb")
    shots = []
    ns["aim"](cam, game_to_blender((-1.0, 2.6, 0.0)), 15.0, 30.0, 0.0, game=True)
    sc.render.resolution_x, sc.render.resolution_y = 900, 760

    # 1. the hit: the shot in the air, flashing bright with the dark ink line, the tower's bolt on it
    clear()
    h, parts = load(model, at, Z["modelScale"])
    objs = [o for o in parts if o.type == "MESH"]
    body_paint(objs, "bright", Z["size"])
    tower_bolt(top, at, rng)
    pts = body_points(objs)
    bolts(pts, Z["size"], 3, rng, "z")
    sparks(pts, Z["size"], 8, rng)
    ground_glow(pts, 2.0, SHOCK["body"]["glowLight"], 60)
    p = PICS + kind + "_zap_1.png"
    ns["shoot"](sc, p)
    _label(p, 18, [("the tower's bolt hits it in the air", 450)])
    shots.append(p)
    body_paint(objs, "plain", Z["size"])
    for o in parts + [h]:
        o.hide_render = True

    # 2. the burst: a flash ball and ring, the pieces flying out, embers (meteor) or dust (stone)
    clear()
    B = Z["burst"]
    ball("flash", at, B["flash"], emit("flash", B["flashColour"], 6.0))
    ring("ring", at, B["ring"], 0.06, emit("ring", B["ringColour"], 4.0))
    chunks = burst_pieces(kind, at, B["pieces"], B["spread"] * 0.55, rng, fall=0.0)
    embers(at, B, rng, 0.55)
    ground_glow([at], 2.0, B["flashColour"], 120)
    p = PICS + kind + "_zap_2.png"
    ns["shoot"](sc, p)
    _label(p, 18, [("it bursts in the air", 450)])
    shots.append(p)
    hide_chunks(chunks)

    # 3. the fall: the pieces lower and spread, smoke where it burst, embers falling
    clear()
    chunks = burst_pieces(kind, at, B["pieces"], B["spread"], rng, fall=Z["height"] * 0.55)
    puff_cloud(at, B, rng)
    embers(at - Vector((0, 0, Z["height"] * 0.35)), B, rng, 1.0, falling=True)
    p = PICS + kind + "_zap_3.png"
    ns["shoot"](sc, p)
    _label(p, 18, [("the pieces fall, harmless; smoke where it was", 450)])
    shots.append(p)
    hide_chunks(chunks)

    # 4. the landing (his add on, 26 Nov): the pieces crash on the ground, a small dust puff each, no damage, no crater
    clear()
    L = Z["land"]
    chunks = burst_pieces(kind, at, B["pieces"], B["spread"] * 1.15, rng, fall=None)
    dust = flat("land_dust", L["dustColour"], 1.0)
    for o in chunks:
        if o.type != "MESH" or o.hide_render:
            continue
        for k in range(2):
            side = -1 if k == 0 else 1
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=L["dustSize"] * rng.uniform(0.5, 0.8),
                                                  location=o.location + Vector((side * rng.uniform(0.3, 0.45), rng.uniform(0.1, 0.3), 0.08)))
            d = bpy.context.active_object
            d.scale.z = 0.6
            d.data.materials.append(dust)
            d.visible_shadow = False
            bpy.ops.object.shade_smooth()
            MADE.append(d)
    p = PICS + kind + "_zap_4.png"
    ns["shoot"](sc, p)
    _label(p, 18, [("they crash on the ground: a small dust puff each, no damage", 450)])
    shots.append(p)
    hide_chunks(chunks)
    clear()
    for o in tparts + [tower]:
        o.hide_render = True
    out = PICS + kind + "_zapped.png"
    subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", out] + shots, check=True)
    print("STRIP", out)


def burst_pieces(kind, at, n, spread, rng, fall):
    made = []
    if kind == "meteor":
        h, parts = load(ART + "Feel/missiles/meteor_debris.glb", Vector((0, 0, 0)), ZAP["meteor"]["pieceScale"])
        pieces = [o for o in parts if o.type == "MESH"]
        for o in parts:
            o.hide_render = True
        made += parts + [h]
    else:
        pieces = []
    rock = flat("pebble", ZAP["stone"]["burst"]["pieceColour"])
    for i in range(n):
        a = i * 2 * math.pi / n + rng.uniform(-0.3, 0.3)
        d = Vector((math.cos(a), rng.uniform(-0.4, 0.4), math.sin(a) * 0.6 + 0.25)).normalized()
        where = at + d * spread * rng.uniform(0.7, 1.1)
        if fall is None:      # on the ground
            where.z = 0.12
        else:
            where -= Vector((0, 0, fall * rng.uniform(0.8, 1.2)))
        if pieces:
            src = pieces[i % len(pieces)]
            o = src.copy()
            o.parent = None
            o.hide_render = False
            o.location = where
            o.scale = (ZAP["meteor"]["pieceScale"],) * 3
            o.rotation_euler = (rng.uniform(0, 6), rng.uniform(0, 6), rng.uniform(0, 6))
            sc.collection.objects.link(o)
        else:
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rng.uniform(0.09, 0.16), location=where)
            o = bpy.context.active_object
            o.data.materials.append(rock)
        made.append(o)
        if fall:
            trail = [where + Vector((0, 0, k * 0.22)) - d * k * 0.18 for k in range(4)]
            polyline("trail%d" % i, trail, 0.035, flat("trail", (0.35, 0.33, 0.32)))
    return made


def hide_chunks(objs):
    for o in objs:
        o.hide_render = True


def embers(at, B, rng, reach, falling=False):
    if not B.get("embers"):
        dust = flat("dust", B["dustColour"], 1.0)
        for i in range(B["dust"]):
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=rng.uniform(0.18, 0.35),
                                                  location=at + Vector((rng.uniform(-1, 1), rng.uniform(-0.5, 0.5), rng.uniform(-0.6, 0.6))) * reach * B["spread"] * 0.6)
            o = bpy.context.active_object
            o.data.materials.append(dust)
            o.visible_shadow = False
            bpy.ops.object.shade_smooth()
            MADE.append(o)
        return
    m = emit("ember", B["emberColour"], 8.0)
    for i in range(B["embers"]):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-0.6, 0.6), rng.uniform(-0.5, 1.0))).normalized()
        p = at + d * B["spread"] * reach * rng.uniform(0.3, 1.2)
        if falling:
            p.z -= rng.uniform(0.0, 0.8)
            polyline("et%d" % i, [p, p + Vector((0, 0, 0.35))], 0.012, m)
        else:
            star("emb%d" % i, p, 0.08, B["emberColour"], 8.0)


def puff_cloud(at, B, rng):
    m = flat("smoke", SHOCK["after"]["smoke"], 1.0)
    for i in range(B["smokePuffs"]):
        a = i * 2 * math.pi / B["smokePuffs"]
        p = at + Vector((math.cos(a) * B["spread"] * 0.45, math.sin(a) * 0.3, math.sin(a) * B["spread"] * 0.25))
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=rng.uniform(0.35, 0.6), location=p)
        o = bpy.context.active_object
        o.data.materials.append(m)
        o.visible_shadow = False
        bpy.ops.object.shade_smooth()
        MADE.append(o)


for name, fn in (("runner", runner), ("giant", giant), ("hound", hound),
                 ("meteor", lambda: zapped("meteor")), ("stone", lambda: zapped("stone"))):
    if not ONLY or ONLY == name:
        fn()
