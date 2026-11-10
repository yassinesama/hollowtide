"""The grid is halved (8 Nov, DESIGN.md "The grid is halved"): a tile was two metres and is now one, so a map keeps its
real size and holds four times the tiles. The map makers (hand_maps.py, mapgen.py) still draw in the old two metre
tiles, where all their tuning lives; grow() turns what they make into one metre tiles just before it is written, and
shrink() turns a written map back when a maker reads one in. A grown map says "tileMetres": 1.

What grow() does, every length times two:
- width, height, startRevealRadius, fireClearTiles, polygons and ramps, node radii;
- nodes, rifts, ruins and the fire: their point times two, which lands on a tile corner. A tree (radius 1) then covers the
  four tiles of its old tile, a rift's portal (10 tiles) is centred on it;
- prebuilt buildings: a building with an even side (2, 4) on the corner, one with an odd side (1, 3) on the tile south
  west of it, so it still covers its old tile; belts the same way, one tile south west, so every belt point is a tile
  centre inside the same old tile;
- walls: their corner ends times two; a gate is three pieces wide now, so a gate grown to two pieces gets one more on
  its "from" side.

Run on files: python3 -I halve_grid.py <map.json> ...   (a map already grown is left alone)"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OLD_TILE = 2  # metres in an old tile, so the factor every length takes
GATE_PIECES = 3


def _sides():
    with open(os.path.join(HERE, "buildings.json")) as f:
        rows = json.load(f)
    return {k: b.get("tiles", 1) for k, b in rows.items() if isinstance(b, dict) and "displayName" in b}


def _pt(p, shift=0.0):
    return [p[0] * OLD_TILE + shift, p[1] * OLD_TILE + shift]


def _poly(poly, k):
    return [[x * k, y * k] for x, y in poly]


def grow(m):
    """An old two metre map to one metre tiles. Returns a new map."""
    if m.get("tileMetres") == 1:
        return m
    k = OLD_TILE
    g = {}
    for key, v in m.items():
        g[key] = v
        if key == "lengthsIn":
            g["tileMetres"] = 1
    g["width"], g["height"] = m["width"] * k, m["height"] * k
    for key in ("startRevealRadius", "fireClearTiles"):
        if key in m:
            g[key] = m[key] * k
    g["hearthfire"] = {**m["hearthfire"], "pos": _pt(m["hearthfire"]["pos"])}
    g["nodes"] = [{**n, "pos": _pt(n["pos"]), "radius": n["radius"] * k} for n in m["nodes"]]
    for key in ("rifts", "ruins"):
        if key in m:
            g[key] = [{**r, "pos": _pt(r["pos"])} for r in m[key]]
    for key in ("water", "mountains", "forest", "plateaus", "beltOnly"):
        if key in m:
            g[key] = [{**row, "polygon": _poly(row["polygon"], k),
                       **({"ramps": [_poly(r, k) for r in row["ramps"]]} if "ramps" in row else {}),
                       **({"fords": [_pt(f) for f in row["fords"]]} if "fords" in row else {})} for row in m[key]]
    if "prebuilt" in m:
        sides = _sides()
        pre = m["prebuilt"]
        walls = []
        for w in pre.get("walls", []):
            a, b = _pt(w["from"]), _pt(w["to"])
            if w.get("kind") == "gate":
                length = abs(b[0] - a[0]) + abs(b[1] - a[1])
                if length < GATE_PIECES:
                    dx, dy = (b[0] - a[0]) / length, (b[1] - a[1]) / length
                    a = [a[0] - dx * (GATE_PIECES - length), a[1] - dy * (GATE_PIECES - length)]
            walls.append({**w, "from": a, "to": b})
        buildings = [{**b, "pos": _pt(b["pos"], 0.0 if sides.get(b["kind"], 1) % 2 == 0 else -0.5)} for b in pre.get("buildings", [])]
        squares = [_square(b["pos"], sides.get(b["kind"], 1)) for b in buildings]
        g["prebuilt"] = {
            "buildings": buildings,
            "splitters": [{**s, "pos": _pt(s["pos"], -0.5)} for s in pre.get("splitters", [])],
            "belts": [_trim([_pt(p, -0.5) for p in line], squares) for line in pre.get("belts", [])],
            "walls": walls,
        }
    return g


def _square(pos, side):
    """The tile centres under a side by side building at pos."""
    h = (side - 1) / 2
    return {(pos[0] - h + i, pos[1] - h + j) for i in range(side) for j in range(side)}


def _trim(line, squares):
    """A belt that starts or ends inside a building bigger than its old tile keeps only the building's edge tile: the
    belt leaves from the tile where it crosses out of the building and ends on the first tile it enters."""
    cells = [tuple(line[0])]
    for a, b in zip(line, line[1:]):
        n = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
        cells += [(a[0] + (b[0] - a[0]) * s / n, a[1] + (b[1] - a[1]) * s / n) for s in range(1, n + 1)]
    start = next((sq for sq in squares if cells[0] in sq), None)
    if start:
        while len(cells) > 1 and cells[1] in start:
            cells.pop(0)
    end = next((sq for sq in squares if cells[-1] in sq), None)
    if end:
        while len(cells) > 1 and cells[-2] in end:
            cells.pop()
    corners = [cells[0]]
    for i in range(1, len(cells) - 1):
        (ax, ay), (bx, by), (cx, cy) = cells[i - 1], cells[i], cells[i + 1]
        if (bx - ax, by - ay) != (cx - bx, cy - by):
            corners.append(cells[i])
    if len(cells) > 1:
        corners.append(cells[-1])
    return [list(c) for c in corners]


def shrink(m):
    """A grown map back to old two metre tiles, for a maker that reads its map in. Prebuilt pieces are not read back
    (the makers write them from their own tables)."""
    if m.get("tileMetres") != 1:
        return m
    k = 1 / OLD_TILE
    s = {key: v for key, v in m.items() if key != "tileMetres"}
    s["width"], s["height"] = m["width"] // OLD_TILE, m["height"] // OLD_TILE
    for key in ("startRevealRadius", "fireClearTiles"):
        if key in m:
            s[key] = m[key] * k
    s["hearthfire"] = {**m["hearthfire"], "pos": [v * k for v in m["hearthfire"]["pos"]]}
    s["nodes"] = [{**n, "pos": [v * k for v in n["pos"]], "radius": n["radius"] * k} for n in m["nodes"]]
    for key in ("rifts", "ruins"):
        if key in m:
            s[key] = [{**r, "pos": [v * k for v in r["pos"]]} for r in m[key]]
    for key in ("water", "mountains", "forest", "plateaus", "beltOnly"):
        if key in m:
            s[key] = [{**row, "polygon": _poly(row["polygon"], k),
                       **({"ramps": [_poly(r, k) for r in row["ramps"]]} if "ramps" in row else {})} for row in m[key]]
    return s


def main():
    spec_dump = os.path.join(HERE, "mapgen.py")
    import importlib.util
    spec = importlib.util.spec_from_file_location("mapgen", spec_dump)
    mapgen = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mapgen)
    hm_spec = importlib.util.spec_from_file_location("hand_maps", os.path.join(HERE, "hand_maps.py"))
    hand_maps = importlib.util.module_from_spec(hm_spec)
    hm_spec.loader.exec_module(hand_maps)
    for path in sys.argv[1:]:
        with open(path) as f:
            m = json.load(f)
        if m.get("tileMetres") == 1:
            print(f"{path}: already in one metre tiles")
            continue
        g = grow(m)
        with open(path, "w") as f:
            f.write(hand_maps.dump_prebuilt(g) if "prebuilt" in g else mapgen.dump(g))
        print(f"{path}: {m['width']} by {m['height']} to {g['width']} by {g['height']} tiles")


if __name__ == "__main__":
    main()
