"""The ember drake's own model (feel, 19 Nov, design: until now it borrows the bone dragon, shrunk to 0.6 and tinted red).
Built with the boss kit (unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py): our own bone pieces, each skinned wholly
to one bone of a Quaternius rig, so every animation of the pack plays. The rig is the Stegosaurus (the same bone names as
the dragon's Apatosaurus), whose low stance makes a drake, not a long necked dragon: charred dark bones, an ember core
glowing in the ribs, a sail of spikes tipped with embers, folded bony wings, a long lizard skull with fire in its jaws.
2.4 long nose to tail, as content's size. Pictures first; not exported until Yassine has seen it.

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
ns["COLOURS"].update({"char": (0.3, 0.19, 0.16), "char_light": (0.56, 0.38, 0.3), "ember": (0.93, 0.42, 0.12), "ash": (0.72, 0.66, 0.6),
                      "wing": (0.62, 0.17, 0.08)})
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
        wrist = root + Vector((sx * u * 1.3, u * 0.3, u * 2.0))   # half open, so the red skin shows from above
        s.rod(root, wrist, u * 0.2, u * 0.15, "bone", "Shoulders", sides=8, knobs=1.3)
        s.ball(wrist + Vector((0, -u * 0.15, u * 0.15)), u * 0.12, "glow", "Shoulders")
        tips = [root + Vector((sx * u * (2.9 - 0.45 * k), u * (1.6 + 1.1 * k), u * (1.5 - 0.55 * k))) for k in range(3)]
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


rig, skin = build_drake(2.4)
bone_mat, glow_mat = ns["palette_material"](), ns["glow_material"]()
ob = ns["export"]("ember_drake", rig, skin, bone_mat, glow_mat)
print("ember_drake:", len(skin.f), "faces;", sorted(a.name for a in ns["bpy"].data.actions))
frames = [("rest", None, 0), ("walk", "Walk", 0.3), ("walk2", "Walk", 0.7), ("breath", "Attack", 0.5), ("side", None, 0, 90, 0.25),
          ("front", None, 0, -20, 0.5)]
ns["render"]("ember_drake", rig, frames, ob=ob)
shots = [PICS + "ember_drake_%s.png" % f[0] for f in frames]
subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", PICS + "ember_drake.png"] + shots[:3], check=True)
subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", PICS + "ember_drake_b.png"] + shots[3:], check=True)
subprocess.run(["python3", REPO + "/docs/art/ballista/strip.py", "-v", PICS + "ember_drake.png", PICS + "ember_drake.png", PICS + "ember_drake_b.png"], check=True)
print("PICTURE", PICS + "ember_drake.png")
