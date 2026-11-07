"""Reads skinned glb files back and checks what glTFast needs: JOINTS_0 unsigned byte or short, WEIGHTS_0 float,
every vertex's weights summing to 1, and (for our rigid bosses) exactly one weight of 1.0 per vertex.
Run: python3 -I check_skin.py <file.glb> ..."""
import json
import struct
import sys

TYPES = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
COUNT = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read(path):
    data = open(path, "rb").read()
    n = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20:20 + n])
    binary = data[20 + n + 8:]
    return gltf, binary


def accessor(gltf, binary, i):
    a = gltf["accessors"][i]
    view = gltf["bufferViews"][a["bufferView"]]
    fmt, size = TYPES[a["componentType"]]
    k = COUNT[a["type"]]
    stride = view.get("byteStride", size * k)
    base = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    rows = [struct.unpack_from("<" + fmt * k, binary, base + r * stride) for r in range(a["count"])]
    if a.get("normalized"):
        top = {5121: 255.0, 5123: 65535.0}[a["componentType"]]
        rows = [tuple(x / top for x in row) for row in rows]
    return a, rows


def main():
    bad = 0
    for path in sys.argv[1:]:
        gltf, binary = read(path)
        for mesh in gltf["meshes"]:
            for p, prim in enumerate(mesh["primitives"]):
                at = prim["attributes"]
                if "JOINTS_0" not in at:
                    continue
                ja, joints = accessor(gltf, binary, at["JOINTS_0"])
                wa, weights = accessor(gltf, binary, at["WEIGHTS_0"])
                extra = sorted(k for k in at if k.startswith(("JOINTS_", "WEIGHTS_")) and k[-1] != "0")
                off = [i for i, w in enumerate(weights) if abs(sum(w) - 1.0) > 1e-3]
                multi = [i for i, w in enumerate(weights) if sum(1 for x in w if x > 1e-6) != 1]
                zero_joint_weight = [i for i, (j, w) in enumerate(zip(joints, weights)) if any(x > 1e-6 and jj < 0 for jj, x in zip(j, w))]
                ok = ja["componentType"] in (5121, 5123) and wa["componentType"] == 5126 and not off and not multi and not extra
                bad += not ok
                print(f"{path.split('/')[-1]} {mesh['name']}[{p}]: {len(weights)} verts, JOINTS_0 type {ja['componentType']}, "
                      f"WEIGHTS_0 type {wa['componentType']} normalized={wa.get('normalized', False)}, extra sets {extra}, "
                      f"sum off {len(off)}, not single {len(multi)}, {'OK' if ok else 'BAD'}")
    sys.exit(1 if bad else 0)


main()
