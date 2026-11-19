#!/usr/bin/env python3
"""The map designer page (/maps on the wave designer's server): Yassine paints a map from above, tile by tile.

A design is a grid of letters, one per one metre tile, plus the base and the rifts (format agreed with shift-content,
18 Nov). Row 0 is the north edge: the tile in row r, column c has its centre at x = -w/2 + c + 0.5, y = h/2 - r - 0.5.
  "#" rock (cannot walk)   "." flat ground   "^" raised ground (a plateau)   "/" ramp (raised ground you can walk on and off by)
  "T" forest (one tree a tile)   "s" stone   "i" iron   "c" coal   "u" copper
from_map() turns one of content's maps (the abbey) into a design, using content/terrain.py so a tile is solid here
exactly when the game's own walking check says so. Designs are kept in DESIGNS; shift-content's maker (BUILDER) turns
one into a playable map in content/maps/.

Usage: mapdesign.py [map name, default abbey]   prints the design made from that map as JSON (a check)
"""
import datetime
import importlib.util
import json
import math
import pathlib
import re
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
CONTENT = ROOT / "content"
DESIGNS = ROOT / "content/maps/designs"      # where shift-content asked for them (18 Nov)
BUILDER = CONTENT / "map_from_design.py"     # shift-content's maker: exit 0 and a line per rift, or exit 1 and a line per reason
LEGEND = {"#": "rock", ".": "flat", "^": "high", "/": "ramp", "T": "forest", "s": "stone", "i": "iron", "c": "coal", "u": "copper"}
ORES = {"iron": "i", "coal": "c", "copper": "u"}
NAME = re.compile(r"^[a-z0-9][a-z0-9-]{0,39}$")


def terrain_module():
    spec = importlib.util.spec_from_file_location("hollowtide_terrain", CONTENT / "terrain.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def from_map(name="abbey"):
    """A design made from content/maps/<name>.json: rock, trees, raised ground, ramps, stone, ore, base and rifts."""
    T = terrain_module()
    m = json.loads((CONTENT / "maps" / (name + ".json")).read_text())
    w, h = int(m["width"]), int(m["height"])
    grid = [["."] * w for _ in range(h)]
    t = T.Terrain(m)

    def put(cells, ch):
        for x, y in cells:
            c, r = int(math.floor(x + w / 2)), int(math.floor(h / 2 - y))
            if 0 <= c < w and 0 <= r < h:
                grid[r][c] = ch

    put(t.plateau_of.keys(), "^")
    put([c for c in t.ramp_tiles if c in t.plateau_of], "/")
    for f in m.get("forest", []):
        put(T.cells_in(f["polygon"], t.hw, t.hh), "T")
    for mt in m.get("mountains", []):
        put(T.cells_in(mt["polygon"], t.hw, t.hh), "#")
    for n in m.get("nodes", []):
        if n.get("kind") == "woods":
            put(T.tree_cells(n), "T")
        elif n.get("kind") == "quarry":
            put(T.tree_cells(n), "s")
        elif n.get("kind") in ORES:
            put(T.tree_cells(n), ORES[n["kind"]])
    zones = [z for z in m.get("groundZones", []) if z.get("zone") == "rift"]
    rifts = []
    for r in m.get("rifts", []):
        dead = 10
        for z in zones:   # the dead soil drawn round this rift: its mean distance from the rift
            if T.inside(z["polygon"], *r["pos"]):
                dead = round(sum(math.hypot(p[0] - r["pos"][0], p[1] - r["pos"][1]) for p in z["polygon"]) / len(z["polygon"]))
        rifts.append({"id": r["id"], "pos": list(r["pos"]), "deadRadius": dead, "widthTiles": r.get("widthTiles", 12), "opensNight": r.get("opensNight", 0)})
    return {"version": 1, "name": name + "-copy", "from": name, "width": w, "height": h,
            "rows": ["".join(row) for row in grid], "legend": LEGEND,
            "base": list(m.get("hearthfire", {}).get("pos", [0, 0])), "rifts": rifts, "keep": {"waves": name}}


def check(d):
    """Refuse a design the maker could not read. Returns the reason, or None."""
    if not isinstance(d, dict):
        return "not a design"
    if not NAME.match(str(d.get("name", ""))):
        return "the name must be small letters, digits and hyphens, up to 40"
    if str(d["name"]).endswith("-design"):
        return "the name may not end in -design (the game skips maps named that way)"
    w, h, rows = d.get("width"), d.get("height"), d.get("rows")
    if not (isinstance(w, int) and isinstance(h, int) and 20 <= w <= 400 and 20 <= h <= 400):
        return "the size must be between 20 and 400 tiles"
    if not (isinstance(rows, list) and len(rows) == h and all(isinstance(r, str) and len(r) == w for r in rows)):
        return "the grid does not match the size"
    bad = set("".join(rows)) - set(LEGEND)
    if bad:
        return "unknown ground letters: " + "".join(sorted(bad))
    b = d.get("base")
    if not (isinstance(b, list) and len(b) == 2 and all(isinstance(v, (int, float)) for v in b)):
        return "the map has no base"
    rf = d.get("rifts")
    if not (isinstance(rf, list) and rf):
        return "the map has no rift"
    for r in rf:
        if not (isinstance(r, dict) and isinstance(r.get("id"), str) and isinstance(r.get("pos"), list) and len(r["pos"]) == 2):
            return "a rift without an id or a place"
    return None


def names():
    return sorted(p.name[:-len(".map.json")] for p in DESIGNS.glob("*.map.json"))


def load(name):
    if not NAME.match(name or ""):
        return None
    f = DESIGNS / (name + ".map.json")
    return json.loads(f.read_text()) if f.exists() else None


def save(d):
    why = check(d)
    if why:
        return False, why
    d = dict(d, legend=LEGEND, saved=datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"))
    DESIGNS.mkdir(parents=True, exist_ok=True)
    f = DESIGNS / (d["name"] + ".map.json")
    tmp = f.with_name("." + f.name + ".tmp")
    # One row a line, so a design reads (and diffs) as a picture.
    head = {k: v for k, v in d.items() if k != "rows"}
    text = json.dumps(head, indent=1)[:-2] + ',\n "rows": [\n' + ",\n".join("  " + json.dumps(r) for r in d["rows"]) + "\n ]\n}\n"
    tmp.write_text(text)
    tmp.replace(f)
    return True, str(f)


def build_map(name):
    """Run shift-content's maker on a saved design. Returns (ok, lines): its reasons when it refused."""
    if not NAME.match(name or ""):
        return False, ["give the map a name and save it first"]
    f = DESIGNS / (name + ".map.json")
    if not f.exists():
        return False, ["save the map first"]
    if not BUILDER.exists():
        return False, ["shift-content's map maker is not there yet (%s), so the map cannot be built" % BUILDER.name]
    try:
        r = subprocess.run(["python3", "-I", "-B", str(BUILDER), str(f)], cwd=ROOT, capture_output=True, text=True, timeout=120)
    except subprocess.TimeoutExpired:
        return False, ["the map maker took more than 2 minutes and was stopped"]
    lines = [x.strip() for x in ((r.stdout or "") + "\n" + (r.stderr or "")).splitlines() if x.strip()]
    if r.returncode == 0:
        return True, lines[-8:] or ["map built"]
    return False, lines[-8:] or ["the map maker stopped with code %d" % r.returncode]


def build_page():
    enemies = json.loads((CONTENT / "enemies.json").read_text())
    base = json.loads((CONTENT / "buildings.json").read_text()).get("hearthfire", {}).get("tiles", 6)
    data = {"runnerSpeed": enemies["runner"]["speed"], "batSpeed": enemies["bat"]["speed"], "legend": LEGEND, "baseTiles": base,
            "maps": sorted(p.stem for p in (CONTENT / "maps").glob("*.json") if not p.stem.endswith("-design"))}
    page = (HERE / "mapdesign_page.html").read_text().replace("/*DATA*/", json.dumps(data, separators=(",", ":")))
    for bad in ("\u2014", "\u2013"):
        assert bad not in page, bad
    return page


if __name__ == "__main__":
    d = from_map(sys.argv[1] if len(sys.argv) > 1 else "abbey")
    from collections import Counter
    print(d["width"], d["height"], d["base"], d["rifts"], dict(Counter("".join(d["rows"]))))
    for row in d["rows"][::4]:
        print(row[::2])
