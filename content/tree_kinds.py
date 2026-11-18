"""18 Nov (design, Yassine: "only the old pines around his lumber camps"; field agreed with shift-world): every woods node
says which tree world draws, "tree": "leafy" (three shapes that turn with the seasons, world picks one from the node id)
or "pine" (the conifer). Missing means leafy. Same wood yield for both.

The rule: a tree within PINE_NEAR_ROCK metres of rock (a mountain or cliff outline) is a pine, so the rocky edges stay
dark green; of the rest about one in PINE_EVERY is a pine, chosen from the node id so a rebuild gives the same trees.
Most woods are leafy, so the autumn shows where he works. mapgen.dump calls mark() on every map it writes; a node that
already says "tree" is left as it is (a hand choice wins)."""
import math
import zlib

PINE_NEAR_ROCK = 3.0   # metres (written maps are in one metre tiles)
PINE_EVERY = 5


def _seg_dist(px, py, a, b):
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    L = dx * dx + dy * dy
    t = 0.0 if L == 0 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / L))
    return math.hypot(px - ax - t * dx, py - ay - t * dy)


def _inside(poly, x, y):
    hit, j = False, len(poly) - 1
    for i in range(len(poly)):
        (xi, yi), (xj, yj) = poly[i], poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            hit = not hit
        j = i
    return hit


def near_rock(x, y, rocks, within=PINE_NEAR_ROCK):
    for poly in rocks:
        if _inside(poly, x, y):
            return True
        if any(_seg_dist(x, y, poly[i - 1], poly[i]) <= within for i in range(len(poly))):
            return True
    return False


def kind(node, rocks):
    x, y = node["pos"]
    if near_rock(x, y, rocks):
        return "pine"
    return "pine" if zlib.crc32(node["id"].encode()) % PINE_EVERY == 0 else "leafy"


def mark(m):
    """Writes "tree" on every woods node of a map that has none yet. Returns (leafy, pine) counts."""
    rocks = [mt["polygon"] for mt in m.get("mountains", []) if mt.get("polygon")]
    counts = {"leafy": 0, "pine": 0}
    for n in m.get("nodes", []):
        if not isinstance(n, dict) or n.get("kind") != "woods":
            continue
        if "tree" not in n:
            n["tree"] = kind(n, rocks)
        counts[n["tree"]] = counts.get(n["tree"], 0) + 1
    return counts["leafy"], counts["pine"]
