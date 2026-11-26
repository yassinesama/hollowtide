"""The heavy runner (art, 26 Nov, card heavy-runner-art; his word through design on FTT-074): the plain runner's body
(KayKit Skeleton_Minion, the crowd's runner) in visible armour, so a heavy runner reads apart from a runner at play distance.

What it wears, each piece fixed to one bone of the runner's own rig, so it follows every clip the runner has:
- a round iron helm sized to the skull, with a brim, a neck plate, a nose bar and a red crest fan (head)
- a steel breastplate and back plate over the cloak, with a red stripe down the front (chest, its lower edge on the spine)
- dark iron shoulder plates with a steel rim (upper arms)
- a leather belt with a gold buckle, two steel thigh plates and a red cloth hanging between them (hips)
- steel shin guards (lower legs)

Every colour is a cell of the skeleton picture (Characters/skeleton_texture.png), the one picture the crowd paints every
body with, so the crowd draws it as it draws the runner: no new code, no new picture. The pieces' faces all point at the
middle of their cell.

Run headless (never in the live Blender):
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_heavy_runner.py
It writes the model with all of the runner's clips to
    unity/Assets/Hollowtide/Art/Feel/Resources/Characters/Heavy_Runner.fbx (and its .meta: legacy clips, as the runner's)
then loads that file back, checks its bones move exactly as the runner's, and takes the pictures into
docs/playtest/2026-11-26-heavy-runner/. HEAVY_PICTURES=0 skips the pictures.

HEAVY_KIND=raider (26 Nov, card FTT-274 runner-ladder, his words: "half heavy, the full heavy with the helmet") builds the
Raider from the same pieces with every helm piece left out, to Characters/Raider.fbx, and takes the ladder pictures (scamp,
runner, raider, heavy runner side by side, each at its look row's scale) into docs/playtest/2026-11-26-runner-ladder/.
"""
import math
import os
import re
import subprocess
import uuid

import bmesh
import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
CHARS = REPO + "/unity/Assets/Hollowtide/Resources/Characters/"
OUT_DIR = REPO + "/unity/Assets/Hollowtide/Art/Feel/Resources/Characters/"
RAIDER = os.environ.get("HEAVY_KIND", "heavy_runner") == "raider"
NAME = "Raider" if RAIDER else "Heavy_Runner"   # the model's name, Characters/<NAME> in the look row
OUT = OUT_DIR + NAME + ".fbx"
HEAVY = OUT_DIR + "Heavy_Runner.fbx"
PICS = REPO + ("/docs/playtest/2026-11-26-runner-ladder/" if RAIDER else "/docs/playtest/2026-11-26-heavy-runner/")
SCAMP_SCALE = 0.8125   # how the game draws the scamp ("like": "runner"): LookTable.SizeShare, content size 0.65 over the runner's 0.8
CLIPS = ("Running_C", "1H_Melee_Attack_Chop", "Death_A")   # what the crowd plays for a runner: walk, hit, death

# Cells of skeleton_texture.png (1024 px, 8 by 4 cells of 128 x 256), picked at a pixel well inside each cell.
CELL = {
    "steel": (440, 330),    # light steel, column 4 row 2
    "iron": (560, 110),     # dark iron, column 5 row 1
    "leather": (800, 640),  # grey brown, column 7 row 3
    "red": (300, 560),      # crimson, column 3 row 3
    "gold": (180, 830),     # amber, column 2 row 4
}


def uv_of(colour):
    x, y = CELL[colour]
    return (x / 1024.0, 1.0 - y / 1024.0)


# ---- shapes, in the rig's own space at rest: y up, z forward, the runner 2.17 tall (skull top), its skull centre at y 1.74

def ellipsoid(c, r, segs=16, rings=10, ymin=None):
    """An ellipsoid at c with radii r; ymin cuts away what lies below it (a helm's open bottom)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in bm.verts:
        v.co = Vector((c[0] + v.co.x * r[0], c[1] + v.co.z * r[1], c[2] + v.co.y * r[2]))
    if ymin is not None:
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < ymin - 1e-4], context="VERTS")
    return bm


def tube(c, r, y0, y1, segs=16, cap=True, flat=None):
    """An upright elliptic tube from y0 to y1 round c (x, z), radii r (x, z); flat squashes its back (a breastplate)."""
    bm = bmesh.new()
    rings = []
    for y in (y0, y1):
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            x, z = r[0] * math.sin(a), r[1] * math.cos(a)
            ring.append(bm.verts.new((c[0] + x, y, c[1] + z)))
        rings.append(ring)
    for k in range(segs):
        bm.faces.new((rings[0][k], rings[0][(k + 1) % segs], rings[1][(k + 1) % segs], rings[1][k]))
    if cap:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def box(c, size, tilt=0.0):
    """A box at c of full size (x, y, z), tilted forward by tilt degrees about x."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(c) @ Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Diagonal((*size, 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return bm


def lathe(c, profile, segs=20, sx=1.0, sz=1.0):
    """An upright solid of revolution round c (x, z) through profile [(y, radius), ...] from the bottom up; sx and sz squash it."""
    bm = bmesh.new()
    rings = [[bm.verts.new((c[0] + r * sx * math.sin(2 * math.pi * k / segs), y, c[1] + r * sz * math.cos(2 * math.pi * k / segs)))
              for k in range(segs)] for y, r in profile]
    for a, b in zip(rings, rings[1:]):
        for k in range(segs):
            bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


HELM_C, HELM_R, HELM_CUT = Vector((0.0, 1.74, 0.0)), Vector((0.44, 0.43, 0.46)), 1.73


def helm_radii(skull):
    """The helm's radii: the skull's own shape grown until no point of the skull above the cut pokes out, plus a margin."""
    worst = max(math.sqrt(sum(((p[i] - HELM_C[i]) / HELM_R[i]) ** 2 for i in range(3))) for p in skull if p.y > HELM_CUT)
    r = HELM_R * worst * 1.06
    print("helm: skull fills %.2f of the first guess, radii %s" % (worst, tuple(round(v, 3) for v in r)))
    return r


# Each piece: (name, bone or "torso", colour, the shape), in the rig's space at rest.
def pieces(skull):
    r = helm_radii(skull)
    out = []
    # The helm: a dome over the skull's top half, its rim just above the eye glow (eyes top at 1.70), a neck plate behind.
    out.append(("helm", "head", "iron", ellipsoid(tuple(HELM_C), tuple(r), segs=20, rings=14, ymin=HELM_CUT)))
    out.append(("helm_brim", "head", "steel", tube((0.0, 0.0), (r.x + 0.03, r.z + 0.03), HELM_CUT - 0.04, HELM_CUT + 0.04, segs=24)))
    out.append(("helm_neck", "head", "iron", box((0.0, 1.57, -0.47), (0.6, 0.32, 0.07), tilt=-10.0)))   # flat on the skull's back (it reaches z -0.46)
    out.append(("helm_nose", "head", "steel", box((0.0, 1.62, r.z + 0.02), (0.08, 0.26, 0.06))))
    # The crest: a red fan along the top, from the brow to the back, rising toward the back.
    top = HELM_C.y + r.y
    out.append(("helm_crest_foot", "head", "steel", box((0.0, top - 0.02, -0.02), (0.14, 0.07, r.z * 1.7))))
    for k in range(11):
        z = r.z * 0.8 * (1.0 - 2.0 * k / 10.0)
        h = 0.2 + 0.022 * k
        y = HELM_C.y + r.y * math.sqrt(max(0.0, 1.0 - (z / r.z) ** 2))
        out.append(("helm_crest", "head", "red", box((0.0, y + h / 2.0 - 0.02, z), (0.1, h, r.z * 0.2))))
    # The breastplate over the cloak (the cloak reaches x 0.44, z -0.36 to 0.39): a barrel, widest at the chest.
    out.append(("cuirass", "torso", "steel", lathe((0.0, 0.02), [(0.74, 0.4), (0.86, 0.45), (1.02, 0.48), (1.18, 0.47), (1.27, 0.4)],
                                                     sx=1.0, sz=0.95)))
    out.append(("cuirass_stripe", "torso", "red", box((0.0, 1.0, 0.475), (0.12, 0.42, 0.05))))
    out.append(("cuirass_rim", "torso", "iron", tube((0.0, 0.02), (0.43, 0.41), 1.24, 1.31, segs=20)))
    for s, bone in ((1, "upperarm.l"), (-1, "upperarm.r")):   # shoulder plates, out over the top of each arm
        out.append(("pauldron", bone, "iron", ellipsoid((s * 0.5, 1.16, 0.0), (0.2, 0.17, 0.22), ymin=1.08)))
        out.append(("pauldron_rim", bone, "steel", tube((s * 0.5, 0.0), (0.21, 0.23), 1.05, 1.1, segs=14)))
    # The belt, its buckle, two thigh plates and a red cloth between them.
    out.append(("belt", "hips", "leather", tube((0.0, 0.01), (0.41, 0.39), 0.62, 0.73, segs=20)))
    out.append(("buckle", "hips", "gold", box((0.0, 0.675, 0.405), (0.13, 0.11, 0.05))))
    for s in (1, -1):
        out.append(("tasset", "hips", "steel", box((s * 0.2, 0.52, 0.33), (0.2, 0.2, 0.05), tilt=-12.0)))
    out.append(("tabard", "hips", "red", box((0.0, 0.48, 0.38), (0.14, 0.28, 0.04), tilt=-6.0)))
    for s, bone in ((1, "lowerleg.l"), (-1, "lowerleg.r")):   # shin guards (the leg is about 0.12 across there)
        out.append(("greave", bone, "steel", tube((s * 0.171, 0.03), (0.1, 0.11), 0.12, 0.29, segs=12)))
    if RAIDER:   # the half armoured runner: everything but the helm, the bare skull shows
        out = [x for x in out if not x[0].startswith("helm")]
    return out


def torso_weights(y):
    """The breastplate bends with the body: its lower edge rides the spine, its top the chest."""
    t = min(1.0, max(0.0, (y - 0.86) / 0.2))
    return {"spine": 1.0 - t, "chest": t}


def dress(rig, body, head):
    """Adds every piece as one skinned mesh under the rig, coloured from the skeleton picture."""
    to_mesh = (body.matrix_basis @ body.matrix_parent_inverse).inverted()
    to_rig = head.matrix_basis @ head.matrix_parent_inverse
    skull = [to_rig @ v.co for v in head.data.vertices]
    bm_all = bmesh.new()
    uv = bm_all.loops.layers.uv.new("UVMap")
    weights = bm_all.verts.layers.deform.new()
    groups = {}
    for name, bone, colour, bm in pieces(skull):
        u = uv_of(colour)
        start = len(bm_all.verts)
        tmp = bpy.data.meshes.new("tmp")
        bm.to_mesh(tmp)
        bm.free()
        bm_all.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
        bm_all.verts.ensure_lookup_table()
        new = bm_all.verts[start:]
        for v in new:
            w = torso_weights(v.co.y) if bone == "torso" else {bone: 1.0}
            for b, x in w.items():
                if x > 0.0:
                    v[weights][groups.setdefault(b, len(groups))] = x
        for f in {f for v in new for f in v.link_faces}:
            for l in f.loops:
                l[uv].uv = u
    for v in bm_all.verts:
        v.co = to_mesh @ v.co
    me = bpy.data.meshes.new(NAME + "_Armour")
    bm_all.to_mesh(me)
    bm_all.free()
    if not me.uv_layers:
        raise SystemExit("armour lost its UVs")
    for p in me.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new(NAME + "_Armour", me)
    bpy.context.scene.collection.objects.link(ob)
    for b, i in sorted(groups.items(), key=lambda kv: kv[1]):
        ob.vertex_groups.new(name=b)
    ob.parent = rig
    ob.matrix_parent_inverse = body.matrix_parent_inverse.copy()
    ob.matrix_basis = body.matrix_basis.copy()
    ob.modifiers.new("Armature", "ARMATURE").object = rig
    me.materials.append(body.data.materials[0])
    return ob


def build_and_export():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=CHARS + "Skeleton_Minion.fbx")
    rig = bpy.data.objects["Rig"]
    body = bpy.data.objects["Skeleton_Minion_Body"]
    head = bpy.data.objects["Skeleton_Minion_Head"]
    for o in list(bpy.data.objects):
        if o.name.startswith("Skeleton_Minion_"):
            o.name = o.name.replace("Skeleton_Minion_", NAME + "_")
    dress(rig, body, head)
    for a in bpy.data.actions:   # the import calls them Rig|<clip>; the runner's file names its takes <clip>
        a.name = a.name.split("|", 1)[-1]
    rig.animation_data_create()
    rig.animation_data.action = None
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    print("wrote", OUT)
    write_meta()


def write_meta():
    """The runner's import settings (legacy clips, one per take), with a guid of its own. Kept if it exists already."""
    meta = OUT + ".meta"
    if os.path.exists(meta):
        return
    src = open(CHARS + "Skeleton_Minion.fbx.meta").read()
    src = re.sub(r"^guid: [0-9a-f]+", "guid: " + uuid.uuid4().hex, src, count=1, flags=re.M)
    open(meta, "w").write(src)
    print("wrote", meta)


def bone_track(path, clip, rigname="Rig"):
    """Every bone's place in the world over a clip, from a freshly loaded file."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rig = bpy.data.objects[rigname]
    act = next(a for a in bpy.data.actions if a.name.split("|")[-1] == clip)
    rig.animation_data_create()
    rig.animation_data.action = act
    f0, f1 = act.frame_range
    out = []
    for f in range(int(f0), int(f1) + 1, 4):
        bpy.context.scene.frame_set(f)
        out.append([(rig.matrix_world @ pb.head).copy() for pb in rig.pose.bones if not ("IK" in pb.name or "control" in pb.name)])
    names = sorted(a.name.split("|")[-1] for a in bpy.data.actions)
    return out, (f0, f1), names


def check_same_motion():
    """The new file must move exactly as the runner's: same takes, same frame ranges, same bone places on every 4th frame."""
    for clip in CLIPS:
        a, ra, na = bone_track(CHARS + "Skeleton_Minion.fbx", clip)
        b, rb, nb = bone_track(OUT, clip)
        if ra != rb or len(a) != len(b):
            raise SystemExit("heavy runner %s: frames %s, the runner's %s" % (clip, rb, ra))
        worst = max((p - q).length for fa, fb in zip(a, b) for p, q in zip(fa, fb))
        print("CHECK %s frames %s, worst bone gap %.5f m" % (clip, rb, worst))
        if worst > 1e-3:
            raise SystemExit("heavy runner %s moves differently from the runner (%.4f m)" % (clip, worst))
    missing = sorted(set(na) - set(nb))
    print("CHECK takes: runner %d, heavy runner %d, missing %s" % (len(na), len(nb), missing))
    if missing:
        raise SystemExit("heavy runner lacks takes " + ", ".join(missing))


# ---- pictures

def pictures():
    ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
    src = open(HERE + "build_enemies.py").read()
    exec(compile(src[:src.rindex("\nmain()")], HERE + "build_enemies.py", "exec"), ns)   # its first line empties the scene
    sc, cam = ns["stage"]()
    os.makedirs(PICS, exist_ok=True)
    size, mat = ns["CROWD"], ns["skel_mat"]((1.0, 1.0, 1.0))
    side = 115.0

    def body(path, clip, share, x, yaw, z=0.0, scale=1.0):
        before, acts = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.fbx(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        rig = next(o for o in new if o.type == "ARMATURE")
        for o in new:
            if o.type == "MESH":
                for i in range(len(o.data.materials)):
                    if o.data.materials[i] is None or "Glow" not in o.data.materials[i].name:
                        o.data.materials[i] = mat
        act = next(a for a in bpy.data.actions if a.name.split("|")[-1] == clip and a not in acts)
        f0, f1 = act.frame_range
        want = f0 + (f1 - f0) * share
        rig.animation_data_create()
        rig.animation_data.action = None
        strip = rig.animation_data.nla_tracks.new().strips.new(clip, int(f0), act)
        strip.frame_start = 1000 - (want - f0)
        strip.frame_end = strip.frame_start + (f1 - f0)
        h = ns["holder_at"]("holder", 0.0, 0.0, 0.0)
        rig.parent = h
        rig.matrix_parent_inverse.identity()
        h.scale = (size * scale, size * scale, size * scale)
        h.location = ns["game_to_blender"]((x, 0.0, z))
        h.rotation_euler = (0.0, 0.0, -math.radians(yaw))
        return new + [h]

    def row(name, items, target, far, pitch, res=(1800, 640), game=False):
        path = PICS + name
        sc.render.resolution_x, sc.render.resolution_y = res
        ns["aim"](cam, ns["game_to_blender"](target), far, pitch, 0.0, game=game)
        sc.frame_set(1000)
        bpy.context.view_layer.update()
        ns["shoot"](sc, path)
        ns["label"](path, path, 16 if res[1] < 700 else 20, [(n, ns["pixel_x"](sc, cam, Vector(ns["game_to_blender"]((x, 0, 0))))) for n, x in items])
        return path

    plain, heavy = CHARS + "Skeleton_Minion.fbx", OUT
    rows, made = [], []
    if RAIDER:
        ladder(body, row, plain, ns["hide"])
        return
    # 1. Side by side, close, from the front three quarters.
    made += body(plain, "Running_C", 0.3, -0.8, 200.0) + body(heavy, "Running_C", 0.3, 0.8, 200.0)
    rows.append(row("hr_1_pair.png", [("runner", -0.8), ("heavy runner", 0.8)], (0.0, 0.6, 0.0), 4.2, 30.0, (1800, 800)))
    ns["hide"](made)
    # 2. A mixed crowd at the game's camera and lens (pitch 47), from the near end of its zoom.
    made = []
    for i in range(10):
        heavy_one = i % 3 == 1
        made += body(heavy if heavy_one else plain, "Running_C", (i * 0.17) % 1.0, 40.0 + (i % 5) * 1.0 + (0.4 if i >= 5 else 0.0), 180.0 + (i * 7) % 20,
                     z=-1.0 if i >= 5 else 0.0)
    rows.append(row("hr_2_crowd.png", [("one in three is heavy", 42.0)], (42.2, 0.3, -0.5), 18.0, 47.0, (1800, 900), game=True))
    ns["hide"](made)
    # 3 to 5. Walk, hit and death, across the frames of each clip, from the side.
    for n, (clip, shares, lab) in enumerate((("Running_C", (0.0, 0.2, 0.4, 0.6, 0.8), "run"),
                                             ("1H_Melee_Attack_Chop", (0.0, 0.3, 0.45, 0.6, 0.85), "hit"),
                                             ("Death_A", (0.0, 0.25, 0.5, 0.75, 1.0), "death"))):
        made, items = [], []
        x0 = 100.0 + 50.0 * n
        for i, s in enumerate(shares):
            made += body(heavy, clip, s, x0 + i * 1.3, side)
            items.append(("%s %d%%" % (lab, int(s * 100)), x0 + i * 1.3))
        rows.append(row("hr_%d_%s.png" % (3 + n, lab), items, (x0 + 2.6, 0.45, 0.0), 9.5, 12.0))
        ns["hide"](made)
    out = PICS + "heavy_runner.png"
    subprocess.run(["python3", HERE + "../ballista/strip.py", "-v", out] + rows, check=True)
    print("PICTURE", out)


def ladder(body, row, plain, hide):
    """The four runners of the ladder side by side (FTT-274), each at its look row's scale, from four sides; then a crowd of
    all four at the game's camera; then the raider's run, hit and death."""
    four = [("scamp", plain, SCAMP_SCALE), ("runner", plain, 1.0), ("raider", OUT, 1.0), ("heavy runner", HEAVY, 1.0)]
    xs = [-2.4, -0.8, 0.8, 2.4]
    rows = []
    for yaw, side in ((200.0, "front"), (110.0, "east"), (20.0, "back"), (290.0, "west")):
        made = []
        for (n, path, scale), x in zip(four, xs):
            made += body(path, "Running_C", 0.3, x, yaw, scale=scale)
        rows.append(row("rl_1_%s.png" % side, [(n, x) for (n, _, _), x in zip(four, xs)], (0.0, 0.6, 0.0), 10.0, 22.0, (2000, 700)))
        hide(made)
    made = []
    for i in range(12):
        n, path, scale = four[i % 4]
        made += body(path, "Running_C", (i * 0.17) % 1.0, 40.0 + (i % 6) * 1.0 + (0.4 if i >= 6 else 0.0), 180.0 + (i * 7) % 20,
                     z=-1.0 if i >= 6 else 0.0, scale=scale)
    rows.append(row("rl_2_crowd.png", [("scamp, runner, raider, heavy runner, mixed", 42.5)], (42.7, 0.3, -0.5), 18.0, 47.0, (1800, 900), game=True))
    hide(made)
    for n, (clip, shares, lab) in enumerate((("Running_C", (0.0, 0.2, 0.4, 0.6, 0.8), "run"),
                                             ("1H_Melee_Attack_Chop", (0.0, 0.3, 0.45, 0.6, 0.85), "hit"),
                                             ("Death_A", (0.0, 0.25, 0.5, 0.75, 1.0), "death"))):
        made, items = [], []
        x0 = 100.0 + 50.0 * n
        for i, s in enumerate(shares):
            made += body(OUT, clip, s, x0 + i * 1.3, 115.0)
            items.append(("raider %s %d%%" % (lab, int(s * 100)), x0 + i * 1.3))
        rows.append(row("rl_%d_%s.png" % (3 + n, lab), items, (x0 + 2.6, 0.45, 0.0), 9.5, 12.0))
        hide(made)
    out = PICS + "runner_ladder.png"
    subprocess.run(["python3", HERE + "../ballista/strip.py", "-v", out] + rows, check=True)
    print("PICTURE", out)


build_and_export()
check_same_motion()
if os.environ.get("HEAVY_PICTURES", "1") != "0":
    pictures()
