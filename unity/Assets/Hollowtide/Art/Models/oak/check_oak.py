"""Reads every glb in this folder without Blender and prints what is really in it: triangles, size, tread uv.
Fails if a belt piece leaves its tile by more than the pegs, an item goes under the ground, or a tread has no uv along the belt.
Run: python3 check_oak.py"""
import glob
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TILE_HALF = 1.0
JOBS = ("blade", "bow", "axe", "windlass", "wheel", "hammer", "fire", "vise", "dummy", "crate", "crystal", "arm", "bellows", "bar")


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
    for node in doc["nodes"]:
        if "mesh" not in node:
            continue
        # A moving part sits at its pivot, and is the only thing with a position.
        at = node.get("translation", [0.0, 0.0, 0.0])
        assert "translation" not in node or node["name"].rsplit("_", 1)[1] in JOBS, (name, node)
        assert "rotation" not in node and "scale" not in node, (name, node)
        for prim in doc["meshes"][node["mesh"]]["primitives"]:
            tris += doc["accessors"][prim["indices"]]["count"] // 3
            a = doc["accessors"][prim["attributes"]["POSITION"]]
            low = [min(x, y + t) for x, y, t in zip(low, a["min"], at)]
            high = [max(x, y + t) for x, y, t in zip(high, a["max"], at)]
            parts.append(node["name"])
            if node["name"].endswith("_tread"):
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
        if max(abs(low[0]), abs(high[0]), abs(low[2]), abs(high[2])) > (2.0 if name == "hearthfire" else TILE_HALF) + 0.001:
            errors.append(f"{name}: leaves its tile")
    elif max(size[0], size[2]) > 0.75:
        errors.append(f"{name}: longer than the 0.75 between two items on a belt")

items = json.load(open(os.path.join(HERE, "..", "..", "..", "..", "..", "..", "content", "items.json")))
for key in items:
    if not os.path.exists(os.path.join(HERE, f"item_{key}.glb")):
        errors.append(f"no model for item {key}")
for path in glob.glob(os.path.join(HERE, "item_*.glb")):
    if os.path.basename(path)[5:-4] not in items:
        errors.append(f"{os.path.basename(path)}: not in items.json")

print("errors:", errors if errors else "none")
sys.exit(1 if errors else 0)
