"""Reads every glb in this folder without Blender and prints what is really in it: triangles, size, tread uv.
Fails if a belt piece leaves its tile by more than the pegs, an item goes under the ground, or a tread has no uv along the belt.
Run: python3 check_oak.py"""
import glob
import re
import json
import os
import struct
import sys

HERE = os.environ.get("OAK_OUT") or os.path.dirname(os.path.abspath(__file__))
CONTENT = os.environ.get("OAK_CONTENT") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "..", "..", "content")
TILE_HALF = 0.5   # a tile is 1 by 1 since the grid was halved (8 Nov)
# Half the side of what a model stands on, where it is more than one tile: 2 by 2, 3 by 3 and 4 by 4 buildings, the 3 long gate.
HALF_SIDE = {"lumber_camp": 1.0, "mine": 1.0, "outpost": 1.0, "unloader": 1.0, "arrow_tower": 1.0, "flame_tower": 1.0, "frost_tower": 1.0,
             "tesla_tower": 1.0, "holy_tower": 1.0,
             "saw_table": 1.5, "pot_maker": 1.5, "mason": 1.5, "forge": 1.5, "kiln": 1.5, "combiner": 1.5, "catapult": 1.5,
             "storehouse_rack": 2.0, "hearthfire": 2.0, "gate": 1.5, "gate_plank": 1.5, "ballista_mast": 1.0, "harpoon_pier": 1.0}
JOBS = ("paddle", "blade", "bow", "axe", "windlass", "wheel", "hammer", "fire", "vise", "dummy", "crate", "crystal", "arm", "bellows", "bar", "bolt", "stone", "cord", "winch", "ball", "shard", "coil", "spark", "light", "limb", "top", "rope", "bucket", "motes", "breath", "swivel", "cradle", "launcher", "gun", "reel", "line", "harpoon", "turn")


def read(path):
    data = open(path, "rb").read()
    assert data[:4] == b"glTF", path
    n = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:20 + n])
    bin_start = 20 + n + 8
    return doc, data[bin_start:]


def accessor_values(doc, blob, index):
    a = doc["accessors"][index]
    view = doc["bufferViews"][a["bufferView"]]
    assert a["componentType"] == 5126 and a["type"] == "VEC2"
    start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    return struct.unpack_from(f"<{a['count'] * 2}f", blob, start)


errors = []
for path in sorted(glob.glob(os.path.join(HERE, "*.glb"))):
    name = os.path.basename(path)[:-4]
    doc, blob = read(path)
    tris, low, high = 0, [9e9] * 3, [-9e9] * 3
    parts = []
    # A child part's node holds its pivot as seen from its parent's: add the parents up to place it in the model.
    parent = {c: i for i, n in enumerate(doc["nodes"]) for c in n.get("children", [])}

    def placed(i):
        at = list(doc["nodes"][i].get("translation", [0.0, 0.0, 0.0]))
        while i in parent:
            i = parent[i]
            at = [a + b for a, b in zip(at, doc["nodes"][i].get("translation", [0.0, 0.0, 0.0]))]
        return at

    for index, node in enumerate(doc["nodes"]):
        if "mesh" not in node:
            continue
        # A moving part sits at its pivot, and is the only thing with a position.
        at = placed(index)
        assert "translation" not in node or re.sub(r"_(\d+|l|r)$", "", node["name"]).rsplit("_", 1)[1] in JOBS, (name, node)
        assert "rotation" not in node and "scale" not in node, (name, node)
        for prim in doc["meshes"][node["mesh"]]["primitives"]:
            tris += doc["accessors"][prim["indices"]]["count"] // 3
            a = doc["accessors"][prim["attributes"]["POSITION"]]
            low = [min(x, y + t) for x, y, t in zip(low, a["min"], at)]
            high = [max(x, y + t) for x, y, t in zip(high, a["max"], at)]
            parts.append(node["name"])
            if node["name"].endswith("_tread") or re.search(r"_arm_[nesw]_(in|out)$", node["name"]):
                uv = accessor_values(doc, blob, prim["attributes"]["TEXCOORD_0"])
                vs = uv[1::2]
                if max(vs) - min(vs) < 0.2:
                    errors.append(f"{node['name']}: no uv along the belt")
                print(f"    {node['name']}: v {min(vs):.2f} to {max(vs):.2f}")
    size = [h - l for h, l in zip(high, low)]
    print(f"{name}: {tris} triangles, {len(parts)} meshes, x {low[0]:.2f} to {high[0]:.2f}, y {low[1]:.2f} to {high[1]:.2f}, z {low[2]:.2f} to {high[2]:.2f}")
    if low[1] < -0.001:
        errors.append(f"{name}: under the ground")
    if not name.startswith("item_"):
        if max(abs(low[0]), abs(high[0]), abs(low[2]), abs(high[2])) > HALF_SIDE.get(name[:-6] if name.endswith("_stone") else name, TILE_HALF) + 0.001:
            errors.append(f"{name}: leaves its tile")
    elif max(size[0], size[2]) > 0.75:
        errors.append(f"{name}: longer than the 0.75 between two items on a belt")

# Turn ends must meet straight ends exactly: the same rail and tread outline, across and up, at every edge a belt enters or leaves by.
def edge(path, axis, at):
    doc, blob = read(path)
    pts = set()
    for node in doc["nodes"]:
        for prim in doc["meshes"][node["mesh"]]["primitives"] if "mesh" in node else []:
            a = doc["accessors"][prim["attributes"]["POSITION"]]
            view = doc["bufferViews"][a["bufferView"]]
            vals = struct.unpack_from(f"<{a['count'] * 3}f", blob, view.get("byteOffset", 0) + a.get("byteOffset", 0))
            for i in range(0, len(vals), 3):
                x, y, z = vals[i:i + 3]
                if abs((x, y, z)[axis] - at) < 1e-4:
                    across = z if axis == 0 else x
                    if abs(across) <= 0.46 and y < 0.3:
                        pts.add((round(abs(across), 3), round(y, 3)))
    return pts


straight_end = edge(os.path.join(HERE, "belt_straight.glb"), 2, TILE_HALF)
for turn, side in (("belt_turn_from_right", -TILE_HALF), ("belt_turn_from_left", TILE_HALF)):
    path = os.path.join(HERE, turn + ".glb")
    for label, pts in (("leaves", edge(path, 2, TILE_HALF)), ("enters", edge(path, 0, side))):
        if pts != straight_end:
            errors.append(f"{turn}: where it {label}, its outline is not the straight tile's ({len(pts)} points against {len(straight_end)})")
print(f"turn ends checked against the straight tile: {len(straight_end)} outline points each")

items = json.load(open(os.path.join(CONTENT, "items.json")))
for key in items:
    if not os.path.exists(os.path.join(HERE, f"item_{key}.glb")):
        errors.append(f"no model for item {key}")
for path in glob.glob(os.path.join(HERE, "item_*.glb")):
    if os.path.basename(path)[5:-4] not in items:
        errors.append(f"{os.path.basename(path)}: not in items.json")

print("errors:", errors if errors else "none")
sys.exit(1 if errors else 0)
