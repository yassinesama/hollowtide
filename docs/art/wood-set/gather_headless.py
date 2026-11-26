# The gather machines' four steps (cards sawmill-model FTT-298, fletcher-model FTT-299), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/gather_headless.py -- saw_table
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/gather_headless.py -- combiner
# Builds wood, plank, stone and iron from build_gather_machines.py, refuses when a step's parts or joints differ from the wood
# model's, writes the four files where the game reads them (and the fletcher's riding props), then the pictures at the play
# camera's pitch: the four steps side by side (day and night), close on the long side at rest and at work, and two steps
# between belts with an arrow tower beside them, from four sides, at rest and at work, on light and dark ground. The fletcher
# also gets one picture at the game's opening camera (40 m away).
# GATHER_PICS_ONLY=1 skips the export. GATHER_OUT_DIR=<folder> writes the files there instead (while the build lock is held;
# then copy each with unity/tools/with-lock.sh --no-grant cp). GATHER_SCENE_STEPS: the steps pictured between belts.
import math
import os
import subprocess
import sys
import tempfile

import bpy

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
W = ROOT + "docs/art/"
ART = ROOT + "unity/Assets/Hollowtide/Art/"
KIND = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["saw_table"])[0]
FEEL, OAK = ART + "Feel/wood-set/", ART + "Models/oak/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_towers.py", "build_levels.py", "build_missiles.py", "build_arrow_tower.py",
          "build_plank.py", "build_building_steps.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="gather_"))
oak.material("oak", palette)
oak.material("oak_tread", slats)


def saw_work(objs, at_work):
    if at_work:
        objs[KIND + "_arm"].location.z -= ARM_TRAVEL


def fletcher_work(objs, at_work):
    if at_work:
        objs[KIND + "_hammer"].rotation_euler.x = math.radians(-35.0)
        objs[KIND + "_press"].location.z -= PRESS_TRAVEL


# What differs between the machines: where the files go, the picture names, the pose at work, what rides through.
MACHINES = {
    "saw_table": dict(
        files={"wood": FEEL + "saw_table.glb", "plank": FEEL + "saw_table_plank.glb", "stone": FEEL + "saw_table_stone.glb",
               "iron": FEEL + "saw_table_iron.glb"},
        pics=ROOT + "docs/playtest/2026-11-26-sawmill/", shown="sawmill", work=saw_work, poses=("blade up", "blade down"),
        riding=[(OAK + "item_wood.glb", oak.TOP, -1.7), (OAK + "item_wood.glb", BED_Y, -0.62), (OAK + "item_plank.glb", BED_Y, 0.62),
                (OAK + "item_plank.glb", oak.TOP, 1.8)],
        tips=None, scene_tips={}),
    "combiner": dict(
        files={"wood": OAK + "combiner.glb", "plank": FEEL + "combiner_plank.glb", "stone": OAK + "combiner_stone.glb",
               "iron": FEEL + "combiner_iron.glb"},
        pics=ROOT + "docs/playtest/2026-11-26-fletcher/", shown="fletcher", work=fletcher_work, poses=("tools up", "hammer and press down"),
        riding=[(OAK + "item_wood.glb", oak.TOP, -1.7), (OAK + "item_wood.glb", BED_Y, -0.82), ("combiner_stick", BED_Y, -0.15),
                ("combiner_stick_head", BED_Y, 0.42), (OAK + "item_stone_arrow.glb", BED_Y, 0.86), (OAK + "item_stone.glb", UPPER_Y, -0.86),
                ("combiner_head", UPPER_Y, -0.52), (OAK + "item_stone_arrow.glb", oak.TOP, 1.8)],
        tips=list(TIPS), scene_tips={"wood": "stone", "iron": "fire"}),
}
M = MACHINES[KIND]
FILES, PICS_DIR = M["files"], M["pics"]


def make(step):
    shapes, piv, ch = building_step(KIND, step)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch)
    print("STEP", step, "tris", tris(obs), sorted(o.name for o in obs))
    return obs


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


def props():
    return assemble(fletcher_props(), bpy.data.materials["oak"], {}, {}) if KIND == "combiner" else []


if not os.environ.get("GATHER_PICS_ONLY"):
    out = os.environ.get("GATHER_OUT_DIR")
    where = lambda path: os.path.join(out, os.path.basename(path)) if out else path
    joints = {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in make("wood")}
    clear()
    for step, path in FILES.items():
        obs = make(step)
        if {o.name: (o.parent.name if o.parent else None, tuple(round(c, 4) for c in o.location)) for o in obs} != joints:
            raise SystemExit("%s %s: the parts or joints differ from the wood model's" % (KIND, step))
        oak.export(where(path), obs)
        clear()
    for ob in props():
        oak.export(where(FEEL + ob.name + ".glb"), [ob])
        print("PROP", ob.name, "tris", tris([ob]))
    clear()

exec(open(W + "wood-set/steps_stage.py").read(), globals())


def stand(step, gx, gz=0.0, at_work=False, tag=None, sideways=False, tip=None):
    """The model at a game spot; sideways turns it a quarter so its long side, with the wheel holes, faces south. tip: the
    sign tip shown (the others hidden)."""
    tag = tag or step
    root = bpy.data.objects.new(tag + "_root", None)
    sc.collection.objects.link(root)
    root.location = (-gx, -gz, 0.0)            # game x is Blender -x, game z is Blender -y
    root.rotation_euler.z = math.radians(90.0) if sideways else 0.0
    obs = make(step)
    objs = {o.name: o for o in obs}
    M["work"](objs, at_work)
    for o in obs:
        if o.parent is None:
            o.parent = root
        if M["tips"] and o.name.startswith(KIND + "_tip_") and o.name != "%s_tip_%s" % (KIND, tip or M["tips"][0]):
            o.hide_render = True
        o.name = tag + "_" + o.name
        if o.data is not None:
            o.data.name = tag + "_" + o.data.name
    return root


def place(path, gx, gy, gz, tag):
    """A game model file, as the game has it (or one of the fletcher's props by name), at a game spot."""
    before = set(bpy.data.objects)
    if path.endswith(".glb"):
        bpy.ops.import_scene.gltf(filepath=path)
    else:
        for o in props():
            if o.name != path:
                bpy.data.objects.remove(o)
    for o in set(bpy.data.objects) - before:
        o.name = tag + "_" + o.name
        if o.data is not None:
            o.data.name = tag + "_" + o.data.name
        if o.parent is None:
            o.location.x -= gx
            o.location.y -= gz
            o.location.z += gy


def neighbours():
    """Two belt tiles in and two out along z, what rides in, through and out, an arrow tower beside it."""
    for k, z in enumerate((-2.5, -1.5, 1.5, 2.5)):
        place(OAK + "belt_straight.glb", 0.0, 0.0, z, "belt%d" % k)
    for k, (path, y, z) in enumerate(M["riding"]):
        place(path, 0.0, y, z, "ride%d" % k)
    place(FEEL + "arrow_tower.glb", -2.5, 0.0, 2.6, "tower")


os.makedirs(PICS_DIR, exist_ok=True)
name = M["shown"]
cols = list(FILES)
gap = 2.6
xs = [((len(cols) - 1) / 2 - i) * gap for i in range(len(cols))]
clear()
tips = M["tips"] or [None] * len(cols)
for step, gx, tip in zip(cols, xs, tips):
    stand(step, -gx, sideways=True, tip=tip)
for when, night in (("day", False), ("night", True)):
    mood(night)
    sc.render.resolution_x, sc.render.resolution_y = 1900, 1000
    camera(gap * 4.0, 0.9, PITCH_46)
    p = PICS_DIR + "%s_steps_%s.png" % (name, when)
    shoot(p)
    label(p, [(s + (", %s tip" % tp if tp else ""), (gx, 2.0, 0.0)) for s, gx, tp in zip(cols, xs, tips)])
close = []
mood(False)
for at_work in (False, True):        # close, the long side: the wheels in their holes, the bed, the tools at rest then at work
    clear()
    stand("wood", 0.0, at_work=at_work, sideways=True)
    sc.render.resolution_x, sc.render.resolution_y = 1200, 900
    camera(3.6 if KIND == "saw_table" else 4.4, 0.85, PITCH_46)
    p = PICS_DIR + "%s_close_%d.png" % (name, at_work)
    shoot(p)
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "860", "wood, %s@600" % M["poses"][at_work]], check=True)
    close.append(p)
subprocess.run(["python3", W + "ballista/strip.py", PICS_DIR + "%s_close.png" % name] + close, check=True)
for p in close:
    os.remove(p)
for step in os.environ.get("GATHER_SCENE_STEPS", "wood iron").split():
    for at_work in (False, True):
        for night in (False, True):
            clear()
            mood(night)
            stand(step, 0.0, at_work=at_work, tip=M["scene_tips"].get(step))
            neighbours()
            sc.render.resolution_x, sc.render.resolution_y = 900, 760
            sides = []
            for side, yaw in (("south", 0.0), ("east", -90.0), ("north", 180.0), ("west", 90.0)):
                camera(7.0, 0.7, PITCH_46, yaw)
                p = PICS_DIR + "%s_%s_%s.png" % (name, step, side)
                shoot(p)
                subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "725", "%s %s, %s@450" % (step, side, M["poses"][at_work])], check=True)
                sides.append(p)
            out = PICS_DIR + "%s_%s_%s_%s.png" % (name, step, "work" if at_work else "rest", "night" if night else "day")
            subprocess.run(["python3", W + "ballista/strip.py", out] + sides, check=True)
            for p in sides:
                os.remove(p)
if KIND == "combiner":               # the game's opening camera: 40 m away, its pitch there, a 60 degree tall view
    clear()
    mood(False)
    stand("wood", 0.0, tip="stone")
    neighbours()
    sc.render.resolution_x, sc.render.resolution_y = 3840, 2160      # a proof photo is twice the window's size
    camera(40.0, 0.8, 68.0 - 34.0 * (110.0 - 40.0) / 102.0, -90.0)   # from the long side
    cam.data.angle_y = math.radians(60.0)
    p = PICS_DIR + "fletcher_opening_camera.png"
    shoot(p)
    crop = PICS_DIR + "fletcher_opening_camera_middle.png"     # the middle sixth of the same picture, pixels as rendered, no zoom
    subprocess.run(["python3", "-c", "import sys; from PIL import Image; Image.open(sys.argv[1]).crop((1600, 900, 2240, 1260)).resize((1280, 720), Image.NEAREST).save(sys.argv[2])", p, crop], check=True)
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "2060", "the fletcher at the game's opening camera, 40 m away@1920"], check=True)
    subprocess.run(["python3", W + "wood-set/label_picture.py", crop, crop, "670", "the middle of the same picture, each pixel drawn twice@640"], check=True)
mood(False)
print("PICTURES", PICS_DIR)
