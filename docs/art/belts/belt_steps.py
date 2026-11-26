"""Belt looks for the plank, stone and iron steps (25 Nov, BRIEF-next-build section D, card belt-looks).

The cheapest look first: the SAME belt models as today's wood belt (build_belts.py), only their colours changed. The frame
keeps its parts and names and takes other palette colours (recolour), and the moving band gets a picture of its own:
  wood    today's belt, for comparison
  plank   pale sawn boards, four a tile, pale beams
  stone   mid grey flagstones in two staggered rows a tile (darker than snow and than a stone block), dark grey beams
  iron    dark iron plates with bright ribs and rivets, iron beams, light iron straps
26 Nov (card belt-tier-files): with STEPS_EXPORT set it also writes the game files, for plank, stone and iron: every belt
piece of build_belts.py (straight, both turns, bridge, end, junction, overflow, the three water pieces) as
<file>_<step>.glb with its parts named after that file (belt_straight_plank_frame, belt_straight_plank_tread, the
junction's arms and paddle the same way), plus the band picture belt_band_<step>.png, and a sheet of every piece in
every step (belt_pieces_steps.png in STEPS_PICS).

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/belt_steps.py
    STEPS_EXPORT=unity/Assets/Hollowtide/Art/Feel/belts STEPS_SHOTS=pieces Blender -b ... -P docs/art/belts/belt_steps.py
Env: STEPS_PICS = the folder for the pictures (default docs/playtest/2026-11-25-belt-looks); STEPS_SHOTS = which
sheets, "belts" (straight, junction, corner), "blocks" (gate, filter, overflow, bridge) and/or "pieces" (every game file
in every step), default belts and blocks.
"""
import math
import os
import tempfile

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
W = REPO + "/docs/art/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py", "belts/build_belts.py", "wood-set/build_belt_blocks.py"):
    exec(open(W + f).read(), globals())
exec(open(W + "ballista/stage.py").read(), globals())
try:
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"
bpy.context.scene.view_settings.view_transform = "Standard"
PICS = os.environ.get("STEPS_PICS", REPO + "/docs/playtest/2026-11-25-belt-looks") + "/"
os.makedirs(PICS, exist_ok=True)
materials(tempfile.mkdtemp(prefix="belt_steps_"))
MAT = bpy.data.materials["oak"]
C = oak.COLOURS

STEPS = ("wood", "plank", "stone", "iron")

# Which palette colour each frame colour becomes, per step (the same idea as build_building_steps' recolour maps).
FRAME = {
    "wood": {},
    "plank": {"frame": "table", "bark": "frame", "peg": "seam", "cut": "plank"},
    "stone": {"frame": "stone_dark", "bark": "mortar", "peg": "mortar", "cut": "stone", "table": "stone"},
    "iron": {"frame": "iron_dark", "iron_dark": "iron", "bark": "coal_light", "peg": "coal", "cut": "iron", "table": "iron"},
}


# ---------------------------------------------------------------- the band's picture per step

def shade(c, f):
    return tuple(min(1.0, ch * f) for ch in c)


def plank_band(x, y):
    """Four pale sawn boards a tile, thin seams between them, each board a touch of its own tone."""
    per = BAND_H // 4
    b, k = y // per, y % per
    if k < 2:
        return C["seam"]
    return shade(C["plank"], (1.0, 0.96, 1.03, 0.98)[b] * (1.0 + 0.03 * math.sin(6.0 * x / BAND_W + b)))


def stone_band(x, y):
    """Two rows of flagstones a tile, the joints across staggered, wide dark mortar, each stone its own grey."""
    per = BAND_H // 2
    row, k = y // per, y % per
    off = 0.0 if row == 0 else 0.5
    u = ((x + 0.5) / BAND_W + off) % 1.0
    stone = int(u * 2)
    if k < 5 or min(u % 0.5, 0.5 - u % 0.5) < 0.035:
        return shade(C["mortar"], 0.8)
    tone = (1.0, 0.93, 0.97, 1.04)[row * 2 + stone]
    return shade(C["stone"], tone * (1.0 - 0.05 * ((x * 7 + y * 13) % 5 == 0)))


def iron_band(x, y):
    """Two dark iron plates a tile, a bright raised rib across each plate, a rivet at each plate corner."""
    per = BAND_H // 2
    k = y % per
    u = (x + 0.5) / BAND_W
    if k < 3:
        return C["coal"]
    if abs(k - per / 2) < 5:
        return C["iron"]
    for ru in (0.12, 0.88):
        for rk in (12, per - 12):
            if (u - ru) ** 2 * BAND_W ** 2 + (k - rk) ** 2 < 16:
                return C["silver"]
    return C["iron_dark"]


def wood_band(x, y):
    return None


BANDS = {"plank": plank_band, "stone": stone_band, "iron": iron_band}


def tread_material(step):
    if step == "wood":
        return bpy.data.materials["oak_tread"]
    img = bpy.data.images.new("band_" + step, BAND_W, BAND_H, alpha=False)
    px = []
    for y in range(BAND_H):
        for x in range(BAND_W):
            c = BANDS[step](x, y)
            px += [c[0], c[1], c[2], 1.0]
    img.pixels = px
    return oak.material("tread_" + step, img)


TREADS = {}
FILE_STEPS = ("plank", "stone", "iron")   # the steps that get game files (wood is today's belt_*.glb)


def recolour(shapes, step):
    for sh in shapes:
        sh.colour = [FRAME[step].get(c, c) for c in sh.colour]
    return shapes


def export_steps(folder):
    """The game files of each step: the band picture, and every piece recoloured, its tread on the step's band."""
    os.makedirs(folder, exist_ok=True)
    tex = next(n for n in bpy.data.materials["oak_tread"].node_tree.nodes if n.type == "TEX_IMAGE")
    wood = tex.image
    for step in FILE_STEPS:
        band = next(n for n in TREADS[step].node_tree.nodes if n.type == "TEX_IMAGE").image
        band.filepath_raw = os.path.join(folder, "belt_band_%s.png" % step)
        band.file_format = "PNG"
        band.save()
        tex.image = band                     # the tread keeps the material name world looks for (oak_tread), on this step's band
        for name, shapes in build_all("_" + step).items():
            obs = make(name, recolour(shapes, step), MAT)
            oak.export(os.path.join(folder, name + ".glb"), obs)
            print(name, "tris", tris(obs), "parts", " ".join(sorted(o.name for o in obs)))
            for o in obs:
                bpy.data.objects.remove(o)
    tex.image = wood

# ---------------------------------------------------------------- putting pieces down

count = [0]


def put(builder, step, x, z, yaw, keep=None, hide=()):
    """A fresh copy of a belt piece in the step's colours on the tile whose middle is (x, z), turned yaw degrees.
    builder returns the shapes, or (shapes, pivots, children, empties) for a block with moving parts. keep: the junction
    arms and arrows to show (the rest hidden); hide: name endings of parts to hide (a gate's open bar)."""
    count[0] += 1
    built = builder()
    shapes, piv, ch, empties = (built, {}, {}, ()) if isinstance(built, list) else built
    recolour(shapes, step)
    obs = assemble(shapes, MAT, piv, ch, empties=empties)
    holder = bpy.data.objects.new("p%d" % count[0], None)
    bpy.context.scene.collection.objects.link(holder)
    holder.location = Vector(game_to_blender((x, 0.0, z)))
    holder.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    for o in obs:
        base = o.name
        o.name = "p%d_%s" % (count[0], base)       # out of the way of the next copy, which assemble would replace
        if o.data is not None:
            o.data.name = o.name
            if o.data.materials and o.data.materials[0].name == "oak_tread":
                o.data.materials[0] = TREADS[step]
        if o.parent is None:
            o.parent = holder
        if keep is not None and ("_arm_" in base or "_arrow_" in base) and not any(base.endswith(k) for k in keep):
            o.hide_render = True
        if any(base.endswith(h) for h in hide):
            o.hide_render = True
    return obs


ITEM_MATS = {}


def item_material(name, colour):
    m = ITEM_MATS.get(name)
    if m is None:
        m = bpy.data.materials.new("item_" + name)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Base Color"].default_value = (*colour, 1.0)
        p.inputs["Roughness"].default_value = 0.8
        ITEM_MATS[name] = m
    return m


def item(kind, x, z, along_x=True):
    """An item lying on the band: a log, a stone block or an iron bar, about the size the game draws them."""
    p = Vector(game_to_blender((x, TOP + 0.07, z)))
    if kind == "log":
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.07, depth=0.32, location=p)
        o = bpy.context.object
        o.rotation_euler = (0.0, math.radians(90), 0.0) if not along_x else (math.radians(90), 0.0, 0.0)
        o.data.materials.append(item_material("log", C["bark"]))
    elif kind == "block":
        bpy.ops.mesh.primitive_cube_add(size=0.17, location=p)
        o = bpy.context.object
        o.data.materials.append(item_material("block", C["block"]))
    else:
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=p)
        o = bpy.context.object
        o.scale = (0.26, 0.09, 0.07) if along_x else (0.09, 0.26, 0.07)
        o.data.materials.append(item_material("bar", C["copper"]))
    return o


ROW_ITEMS = {"wood": "log", "plank": "log", "stone": "block", "iron": "bar"}
JUNCTION_KEEP = ("_arm_w", "_arm_w_in", "_arrow_w_in", "_arm_e", "_arm_e_out", "_arrow_e_out", "_arm_s", "_arm_s_out", "_arrow_s_out")


def row(step, z):
    """One step's row, running east: a straight run of three, a junction, a straight, then a corner turning north."""
    for x in (-4.5, -3.5, -2.5):
        put(lambda: build_straight("belt_straight"), step, x, z, 90.0)
    put(lambda: build_junction("belt_junction"), step, -1.5, z, 0.0, keep=JUNCTION_KEEP)
    put(lambda: build_straight("belt_straight"), step, -0.5, z, 90.0)
    put(lambda: build_turn("belt_turn_from_left", "left"), step, 0.5, z, 90.0)
    put(lambda: build_straight("belt_straight"), step, -1.5, z - 1.0, 180.0)
    kind = ROW_ITEMS[step]
    for x in (-4.2, -2.9, -0.5):
        item(kind, x, z, along_x=True)


def game_camera(target, dist, yaw=0.0):
    cam = bpy.context.scene.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)   # CameraRig.Place
    d = Vector((math.sin(math.radians(yaw)) * math.cos(p), math.cos(math.radians(yaw)) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def ground(colour):
    g = bpy.data.materials["ground"]
    p = next(n for n in g.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (*colour, 1.0)


def label(text, x, z):
    bpy.ops.object.text_add(location=game_to_blender((x, 0.02, z)))
    t = bpy.context.object
    t.data.body = text
    t.data.size = 0.6
    t.rotation_euler = (0.0, 0.0, math.pi)
    t.data.align_x = "RIGHT"
    t.data.align_y = "CENTER"
    t.data.materials.append(item_material("label", (0.08, 0.08, 0.1)))


def clear():
    for o in list(bpy.data.objects):
        if o.name not in ("ground", "sun", "shot_cam"):
            bpy.data.objects.remove(o)


def row_blocks(step, z):
    """One step's row of the other pieces, running east: gate (shut), filter (sending left), overflow, bridge over a belt."""
    straight = lambda: build_straight("belt_straight")
    for x in (-5.5, -3.5, -1.5, 0.5, 2.5):
        put(straight, step, x, z, 90.0)
    put(lambda: BLOCKS["belt_gate"](), step, -4.5, z, 90.0, hide=("_bar_open", "_lamp_open"))
    put(lambda: BLOCKS["belt_filter"](), step, -2.5, z, 90.0, hide=("_chute_right",))
    put(lambda: build_overflow("belt_overflow"), step, -0.5, z, 0.0, keep=JUNCTION_KEEP)
    put(lambda: build_bridge("belt_bridge"), step, 1.5, z, 90.0)
    for dz in (0.0, -1.0):
        put(straight, step, 1.5, z + dz, 0.0)                        # the belt crossing under the bridge
    kind = ROW_ITEMS[step]
    for x in (-5.5, -3.5, 2.5):
        item(kind, x, z, along_x=True)


def row_pieces(step, z):
    """One step's row of every game file, west to east, each on its own tile with a gap."""
    for i, (base, build) in enumerate(PIECES):
        x = -7.0 + i * 1.6
        keep = JUNCTION_KEEP if base in ("belt_junction", "belt_overflow") else None
        put(lambda b=build, n=base: b(n), step, x, z, 0.0, keep=keep)


def shoot_rows(name, build_row, rows, centre, label_x=-6.2, far=14.0):
    for step, z in rows.items():
        build_row(step, z)
        label(step, label_x, z)
    for season, colour in (("summer", SUMMER), ("winter", WINTER)):
        ground(colour)
        game_camera(game_to_blender(centre), far)
        shoot(PICS + "%s_%s_game.png" % (name, season))
    ground(SUMMER)
    game_camera(game_to_blender((centre[0], 0.0, centre[2] - 0.2)), 9.0)
    shoot(PICS + "%s_summer_close.png" % name)
    clear()


for step in STEPS:
    TREADS[step] = tread_material(step)
ROWS = {"wood": 3.0, "plank": 0.5, "stone": -2.0, "iron": -4.5}
ROWS_BLOCKS = {"wood": 4.0, "plank": 1.0, "stone": -2.0, "iron": -5.0}   # wider apart: the belt under each bridge needs a tile south and a gap
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
SUMMER, WINTER = (0.42, 0.55, 0.28), (0.86, 0.89, 0.93)
WHICH = os.environ.get("STEPS_SHOTS", "belts blocks").split()
if "belts" in WHICH:
    shoot_rows("belt_steps", row, ROWS, (-1.8, 0.0, -0.6))
if os.environ.get("STEPS_EXPORT"):
    export_steps(os.environ["STEPS_EXPORT"])
if "pieces" in WHICH:
    shoot_rows("belt_pieces_steps", row_pieces, {"wood": 4.5, "plank": 1.5, "stone": -1.5, "iron": -4.5}, (-0.6, 0.0, 0.0), label_x=-8.0, far=19.0)
if "blocks" in WHICH:
    shoot_rows("belt_blocks_steps", row_blocks, ROWS_BLOCKS, (-1.5, 0.0, -0.8))
