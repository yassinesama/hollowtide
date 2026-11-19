"""Export an enemy built with the creature kit into Art/Feel/enemies, its colours pointing into content's creature_palette.png.

Why (18 Nov): world draws every creature over content's one picture, Art/Models/creatures/creature_palette.png, found by
name. The oak set has gained colours since content last built that picture, so the kit now lays the creature colours one
row later than content's file does. A model exported as built would show wrong colours in the game. So before export every
face's uv is moved to the cell of content's picture that holds the same colour (the nearest one when it is missing, which
is printed). Content's file is never touched.

Use, after make_model (all parts in rest, parented):
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(obs, "ram_carrier")
Writes nothing under unity/ while unity/.build-lock exists.
"""
import os

import bpy

REPO_E = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
ENEMY_OUT = os.environ.get("ENEMY_OUT_DIR") or REPO_E + "/unity/Assets/Hollowtide/Art/Feel/enemies"   # ENEMY_OUT_DIR: a dry run elsewhere
CONTENT_PALETTE = REPO_E + "/unity/Assets/Hollowtide/Art/Models/creatures/creature_palette.png"
CELLS = 8


def _cells(img):
    w, h = img.size
    px = list(img.pixels)
    out = {}
    for cy in range(CELLS):
        for cx in range(CELLS):
            x, y = int((cx + 0.5) * w / CELLS), int((cy + 0.5) * h / CELLS)
            i = (y * w + x) * 4
            out[(cx, cy)] = tuple(round(c, 3) for c in px[i:i + 3])
    return out


def export_enemy(obs, name):
    if ENEMY_OUT.startswith(REPO_E + "/unity") and os.path.exists(REPO_E + "/unity/.build-lock"):
        raise SystemExit("unity/.build-lock is held: not exporting %s" % name)
    mine = next(i for i in bpy.data.images if i.name.startswith("creature_palette"))
    theirs = bpy.data.images.load(CONTENT_PALETTE, check_existing=True)
    a, b = _cells(mine), _cells(theirs)
    by_colour = {}
    for cell, col in b.items():
        if col != (1.0, 0.0, 1.0):
            by_colour.setdefault(col, cell)
    move, missing = {}, set()
    for cell, col in a.items():
        if col in by_colour:
            move[cell] = by_colour[col]
        else:
            near = min(by_colour, key=lambda c: sum((p - q) ** 2 for p, q in zip(c, col)))
            move[cell] = by_colour[near]
            missing.add((cell, col))
    used = set()
    for ob in obs:
        if ob.type != "MESH" or not ob.data.uv_layers:
            continue
        uv = ob.data.uv_layers.active.data
        for loop in uv:
            u, v = loop.uv
            cell = (min(CELLS - 1, int(u * CELLS)), min(CELLS - 1, int(v * CELLS)))
            used.add(cell)
            to = move[cell]
            loop.uv = ((to[0] + (u * CELLS - cell[0])) / CELLS, (to[1] + (v * CELLS - cell[1])) / CELLS)
    if os.environ.get("ENEMY_PALETTE_REPORT"):
        for cell in sorted(used):
            print("PALETTE MAP:", cell, a[cell], "->", move[cell], b[move[cell]])
    for cell, col in sorted(missing):
        if cell in used:
            print("PALETTE: colour", col, "is not in content's picture; using the nearest")
    for ob in obs:
        if ob.type == "MESH":
            for slot in ob.material_slots:
                if slot.material is not None:
                    tex = next((n for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
                    if tex is not None:
                        tex.image = theirs
    os.makedirs(ENEMY_OUT, exist_ok=True)
    path = os.path.join(ENEMY_OUT, name + ".glb")
    kit["bo"].export(path, obs)
    print("exported", path, "parts", len([o for o in obs if o.type == "MESH"]))
    return path
