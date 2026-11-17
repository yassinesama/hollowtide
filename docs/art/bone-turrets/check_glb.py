# Prints each node of a .glb: name, parent, position, mesh bounds and triangle count, so a turret can be
# checked by numbers (pivot at the base centre on the ground, +Y up, the shot on the +Z side).
import json, struct, sys

def read(path):
    b = open(path, "rb").read()
    n = struct.unpack_from("<I", b, 12)[0]
    return json.loads(b[20:20 + n])

for path in sys.argv[1:]:
    g = read(path)
    parent = {c: i for i, nd in enumerate(g["nodes"]) for c in nd.get("children", [])}
    print(path.rsplit("/", 1)[-1], "size", round(len(open(path, "rb").read()) / 1024, 1), "KB")
    for i, nd in enumerate(g["nodes"]):
        line = "  %-28s parent %-22s at %s" % (nd["name"], g["nodes"][parent[i]]["name"] if i in parent else "-", [round(v, 2) for v in nd.get("translation", [0, 0, 0])])
        if "mesh" in nd:
            pr = g["meshes"][nd["mesh"]]["primitives"][0]
            acc = g["accessors"][pr["attributes"]["POSITION"]]
            tris = g["accessors"][pr["indices"]]["count"] // 3
            line += " min %s max %s tris %d" % ([round(v, 2) for v in acc["min"]], [round(v, 2) for v in acc["max"]], tris)
        print(line)
