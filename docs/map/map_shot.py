"""Map shots: a map drawn large enough to zoom to a single tile, plus labelled close-ups of its named spots. No Unity.

His ask, 20 Nov: "when it is visual, I need a photo of what you're talking about ... a tool to easily take some defined screenshot
of the maps. As long as I can zoom in and move around, I can verify anything on the map".

    make map-shot MAP=abbey              the whole map and every spot
    make map-shot MAP=abbey SPOT=ramp-plateau_2

Writes tmp/map-shots/<map>/whole.png and tmp/map-shots/<map>/<spot>.png.

What is drawn, all read from the map file through content/terrain.py (the makers' own reading of the ground):
- ground: grass, grey rock, blue water, tan raised ground; every tile is shaded by its height (lighter is higher), so a ramp's
  slope reads as a smooth fade, with a thin line at each metre of rise and its grade written beside it;
- cliffs: a dark line wherever two tiles of different height meet with no ramp between them;
- trees and resource nodes as dots, the dirt road ("tracks") as a brown band, the monsters' road as a red line (terrain's model
  of the rules' cheapest walk, rift to fire, a step on the dirt road at limits.json trackStepPct), the start set (buildings, belts, walls, gates), rifts and the fire;
- a grid: a thin line every tile, a bold one every 10 tiles with its coordinate written on the edges.

Tower sight: make map-shot MAP=abbey SIGHT=content/his-bases/n3.json (or SIGHT=start for the map's start set) draws each tower's
reach ring and the road points in it, green where the rules say it sees them, red where a cliff hides them (21 Nov: only a cliff in front of a tower below a plateau hides; walls, trees and towers never do); the answer comes from the
rules (Hollowtide.Headless sight), never from a copy of their sight rule. Into tmp/map-shots/<map>/sight-<base>/.

Spots: one per ramp (ramp-<plateau id>), rift (rift-<id>), gate (gate-<n>) and the start camp (start-camp), plus any written in
docs/map/spots/<map>.json as {"<name>": {"at": [x, y], "size": <tiles across>, "label": "<words>"}}.
"""
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(REPO, "content"))
import terrain  # noqa: E402

WHOLE_PX = 24        # pixels per tile on the whole map (108 tiles wide: about 2600 pixels)
SPOT_PX = 64         # pixels per tile in a close-up
SPOT_SIZE = 30       # tiles across a close-up unless the spot says otherwise
MAX_BYTES = 5_000_000

GRASS, ROCK, WATER, RAISED = (125, 163, 90), (138, 127, 114), (74, 144, 200), (201, 178, 124)
TREE, DIRT, ROAD, CLIFF = (31, 74, 28), (150, 112, 70), (200, 30, 30), (60, 45, 30)
NODE = {"quarry": (141, 141, 141), "iron": (138, 75, 42), "coal": (34, 34, 34), "copper": (194, 112, 61), "silver": (217, 221, 227)}
FONT = "/System/Library/Fonts/Helvetica.ttc"


def font(size):
    try:
        return ImageFont.truetype(FONT, size)
    except OSError:
        return ImageFont.load_default()


def heights(m, t):
    """Metres above the low ground per tile centre: a plateau's height on its top, a straight rise from foot to top on its slope."""
    h = {}
    for c, i in t.plateau_of.items():
        h[c] = float(m["plateaus"][i].get("height", 6))
    for p in m.get("plateaus", []):
        sl = p.get("slope")
        if not (sl and "foot" in sl and "top" in sl):
            continue
        run = math.dist(sl["foot"], sl["top"])
        n = ((sl["top"][0] - sl["foot"][0]) / run, (sl["top"][1] - sl["foot"][1]) / run)
        for c in terrain.slope_tiles(dict(m, plateaus=[p])):
            up = (c[0] - sl["foot"][0]) * n[0] + (c[1] - sl["foot"][1]) * n[1]
            h[c] = max(0.0, min(1.0, up / run)) * p.get("height", 6)
    return h


def grades(m):
    """Per plateau with a slope: (its id, rise in metres, run in metres, grade in percent)."""
    out = []
    for p in m.get("plateaus", []):
        sl = p.get("slope")
        if sl and "foot" in sl and "top" in sl:
            run = math.dist(sl["foot"], sl["top"])
            out.append((p["id"], p.get("height", 6), run, 100 * p.get("height", 6) / run))
    return out


def monster_roads(m, t):
    """The monsters' road from each rift as the rules pick it (terrain.monster_road with limits.json trackStepPct)."""
    pct = json.load(open(os.path.join(REPO, "content", "limits.json"))).get("trackStepPct", 100)
    cheap = terrain.on_track(m)
    return {r["id"]: terrain.monster_road(m, r["pos"], pct, t, cheap) for r in m.get("rifts", [])}


class Canvas:
    """The map drawn into a picture of the box x0..x1, y0..y1 (map tiles, y north) at px pixels per tile."""

    def __init__(self, box, px):
        self.x0, self.y0, self.x1, self.y1 = box
        self.px = px
        self.img = Image.new("RGB", (int((self.x1 - self.x0) * px), int((self.y1 - self.y0) * px)), GRASS)
        self.d = ImageDraw.Draw(self.img)

    def at(self, x, y):
        return ((x - self.x0) * self.px, (self.y1 - y) * self.px)

    def tile(self, c, colour):
        x, y = c
        a, b = self.at(x - 0.5, y + 0.5)
        self.d.rectangle([a, b, a + self.px, b + self.px], fill=colour)

    def line(self, pts, colour, width):
        self.d.line([self.at(*p) for p in pts], fill=colour, width=max(1, int(width)), joint="curve")

    def dot(self, p, r, colour, outline=None):
        x, y = self.at(*p)
        rr = r * self.px
        self.d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=colour, outline=outline, width=max(1, self.px // 12))

    def text(self, p, words, size, colour=(20, 20, 20), anchor="mm", box=True):
        f = font(size)
        x, y = self.at(*p)
        if box:
            l, t_, r, b = self.d.textbbox((x, y), words, font=f, anchor=anchor)
            self.d.rectangle([l - 4, t_ - 3, r + 4, b + 3], fill=(250, 246, 235), outline=(40, 40, 40))
        self.d.text((x, y), words, font=f, fill=colour, anchor=anchor)


def shade(colour, h, top):
    k = 0.82 + 0.3 * (h / top if top else 0)
    return tuple(min(255, int(v * k)) for v in colour)


def draw(m, box, px, fine_grid):
    t = terrain.Terrain(m)
    h = heights(m, t)
    top = max([p.get("height", 6) for p in m.get("plateaus", [])] or [1])
    cv = Canvas(box, px)
    x0, y0, x1, y1 = box
    slope = terrain.slope_tiles(m)
    # Ground, shaded by height.
    for i in range(int(math.floor(x0)), int(math.ceil(x1))):
        for j in range(int(math.floor(y0)), int(math.ceil(y1))):
            c = (i + 0.5, j + 0.5)
            if c in t.rock:
                cv.tile(c, ROCK)
            elif c in t.water:
                cv.tile(c, WATER)
            else:
                base = RAISED if c in t.plateau_of else GRASS
                if c in slope:   # a slope fades from the low green to the raised tan as it climbs
                    k = h.get(c, 0) / top
                    base = tuple(int(g + (r - g) * k) for g, r in zip(GRASS, RAISED))
                cv.tile(c, shade(base, h.get(c, 0), top))
    # Cliffs: a height step with no ramp between the two tiles.
    w = max(2, px // 6)
    for i in range(int(math.floor(x0)), int(math.ceil(x1))):
        for j in range(int(math.floor(y0)), int(math.ceil(y1))):
            c = (i + 0.5, j + 0.5)
            for n, edge in (((c[0] + 1, c[1]), ((i + 1, j), (i + 1, j + 1))), ((c[0], c[1] + 1), ((i, j + 1), (i + 1, j + 1)))):
                if c in t.rock or n in t.rock:
                    continue
                if abs(h.get(c, 0) - h.get(n, 0)) > 0.01 and not (c in slope and n in slope) and not t.step_ok(c, n):
                    cv.line(edge, CLIFF, w)
                elif abs(h.get(c, 0) - h.get(n, 0)) > 0.01 and (c in slope) != (n in slope) and t.plateau_of.get(c) == t.plateau_of.get(n):
                    cv.line(edge, CLIFF, w)   # a slope's side: a wall on one level
    # A line at each metre of rise on every slope, and its grade.
    for p in m.get("plateaus", []):
        sl = p.get("slope")
        if not (sl and "foot" in sl and "top" in sl):
            continue
        hgt = p.get("height", 6)
        run = math.dist(sl["foot"], sl["top"])
        dx, dy = (sl["top"][0] - sl["foot"][0]) / run, (sl["top"][1] - sl["foot"][1]) / run
        for a, b in p.get("ramps", []):
            for k in range(1, int(hgt)):
                s = run * (1 - k / hgt)   # metres from the top down to the k-th metre
                off = (-dx * s, -dy * s)
                cv.line([(a[0] + off[0], a[1] + off[1]), (b[0] + off[0], b[1] + off[1])], (90, 70, 40), max(1, px // 16))
            cv.line([a, b], (247, 236, 200), max(3, px // 4))
            mid = ((a[0] + b[0]) / 2 - dx * run / 2, (a[1] + b[1]) / 2 - dy * run / 2)
            cv.text(mid, f"ramp {p['id']}: up {hgt:g} m over {run:g} m = {100 * hgt / run:.0f}%", max(11, px // 3))
    # Dirt road.
    for tr in m.get("tracks", []):
        cv.line([tuple(q) for q in tr["points"]], DIRT, tr.get("width", 2) * px)
    # Trees and nodes.
    for n in m.get("nodes", []):
        if n["kind"] == "woods":
            if n.get("amount", 1) > 0:
                cv.dot(n["pos"], 0.45, TREE)
        else:
            cv.dot(n["pos"], n.get("radius", 1), NODE.get(n["kind"], (200, 200, 200)), (20, 20, 20))
    # The monsters' road (the maker's model of the rules' shortest walk).
    for rid, cells in monster_roads(m, t).items():
        if len(cells) > 1:
            cv.line(cells, ROAD, max(2, px // 8))
    # Start set.
    sides = {}
    try:
        sides = {k: b.get("tiles", 1) for k, b in json.load(open(os.path.join(REPO, "content", "buildings.json"))).items() if isinstance(b, dict)}
    except (OSError, ValueError):
        pass
    pre = m.get("prebuilt", {})
    for belt in pre.get("belts", []):
        cv.line([tuple(q) for q in belt], (59, 59, 59), max(3, px // 3))
        cv.line([tuple(q) for q in belt], (232, 210, 122), max(1, px // 10))
    for wall in pre.get("walls", []):
        cv.line([tuple(wall["from"]), tuple(wall["to"])], (240, 192, 64) if wall["kind"] == "gate" else (90, 90, 90), max(3, px // 3))
    for b in pre.get("buildings", []):
        s = sides.get(b["kind"], 1) / 2
        (ax, ay), (bx, by) = cv.at(b["pos"][0] - s, b["pos"][1] + s), cv.at(b["pos"][0] + s, b["pos"][1] - s)
        cv.d.rectangle([ax, ay, bx, by], fill=(90, 60, 30), outline=(10, 10, 10), width=max(1, px // 12))
        cv.text(b["pos"], b["kind"].replace("_", " "), max(9, px // 3), (255, 255, 255), box=False)
    for r in m.get("rifts", []):
        cv.dot(r["pos"], 2.5, (75, 16, 96), (217, 70, 239))
        cv.text((r["pos"][0], r["pos"][1] - 4), r["id"].replace("_", " "), max(11, px // 2))
    f = m["hearthfire"]["pos"]
    (ax, ay), (bx, by) = cv.at(f[0] - 3, f[1] + 3), cv.at(f[0] + 3, f[1] - 3)
    cv.d.rectangle([ax, ay, bx, by], fill=(90, 70, 50), outline=(10, 10, 10), width=max(2, px // 8))
    cv.dot(f, 1.2, (255, 122, 26))
    # Grid with coordinates.
    for i in range(int(math.floor(x0)), int(math.ceil(x1)) + 1):
        bold = i % 10 == 0
        if fine_grid or bold:
            a, b = cv.at(i, y1), cv.at(i, y0)
            cv.d.line([a, b], fill=(30, 30, 30) if bold else (70, 90, 60), width=2 if bold else 1)
            if bold:
                cv.text((i, y1 - 0.8), f"x {i}", max(10, px // 3))
    for j in range(int(math.floor(y0)), int(math.ceil(y1)) + 1):
        bold = j % 10 == 0
        if fine_grid or bold:
            a, b = cv.at(x0, j), cv.at(x1, j)
            cv.d.line([a, b], fill=(30, 30, 30) if bold else (70, 90, 60), width=2 if bold else 1)
            if bold:
                cv.text((x0 + 1.5, j), f"y {j}", max(10, px // 3))
    return cv


def spots(m):
    """Every named spot of the map: {name: (centre, tiles across, label)}."""
    out = {"start-camp": (tuple(m["hearthfire"]["pos"]), SPOT_SIZE, "start camp: the fire and the start set")}
    for p in m.get("plateaus", []):
        sl = p.get("slope")
        for a, b in p.get("ramps", []):
            mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            if sl and "foot" in sl:
                mid = ((mid[0] + sl["foot"][0]) / 2, (mid[1] + sl["foot"][1]) / 2)
            out[f"ramp-{p['id']}"] = (mid, SPOT_SIZE, f"ramp of {p['id']}")
    for r in m.get("rifts", []):
        out[f"rift-{r['id']}"] = (tuple(r["pos"]), SPOT_SIZE, f"{r['id'].replace('_', ' ')}")
    gates = [w for w in m.get("prebuilt", {}).get("walls", []) if w["kind"] == "gate"]
    for i, g in enumerate(gates, 1):
        c = ((g["from"][0] + g["to"][0]) / 2, (g["from"][1] + g["to"][1]) / 2)
        out[f"gate-{i}"] = (c, 20, f"gate {i} at x {c[0]:g}, y {c[1]:g}")
    extra = os.path.join(HERE, "spots", m.get("_file", "") + ".json")
    if os.path.exists(extra):
        for name, s in json.load(open(extra)).items():
            out[name] = (tuple(s["at"]), s.get("size", SPOT_SIZE), s.get("label", name))
    return out


def save(img, path):
    img.save(path, optimize=True)
    while os.path.getsize(path) > MAX_BYTES:   # never over 5 MB: shrink a little until it fits
        img = img.resize((int(img.width * 0.85), int(img.height * 0.85)), Image.LANCZOS)
        img.save(path, optimize=True)
    return path


def shoot(name, only=None, out_dir=None):
    m = json.load(open(os.path.join(REPO, "content", "maps", name + ".json")))
    m["_file"] = name
    out_dir = out_dir or os.path.join(REPO, "tmp", "map-shots", name)
    os.makedirs(out_dir, exist_ok=True)
    hw, hh = m["width"] / 2, m["height"] / 2
    made = []
    if only is None:
        cv = draw(m, (-hw, -hh, hw, hh), WHOLE_PX, fine_grid=True)
        lines = [m.get("name", name), "red line: monsters' road   brown band: dirt road   lighter ground is higher"]
        lines += [f"ramp {i}: up {r:g} m over {run:g} m = {g:.0f}%" for i, r, run, g in grades(m)]
        f = font(28)
        y = 12
        for s in lines:
            l, t_, r, b = cv.d.textbbox((12, y), s, font=f)
            cv.d.rectangle([l - 6, t_ - 4, r + 6, b + 4], fill=(250, 246, 235))
            cv.d.text((12, y), s, font=f, fill=(20, 20, 20))
            y = b + 10
        made.append(save(cv.img, os.path.join(out_dir, "whole.png")))
    for sname, (c, size, label) in spots(m).items():
        if only is not None and sname != only:
            continue
        half = size / 2
        box = (max(-hw, c[0] - half), max(-hh, c[1] - half), min(hw, c[0] + half), min(hh, c[1] + half))
        cv = draw(m, box, SPOT_PX, fine_grid=True)
        f = font(30)
        l, t_, r, b = cv.d.textbbox((14, 14), label, font=f)
        cv.d.rectangle([l - 8, t_ - 6, r + 8, b + 6], fill=(250, 246, 235), outline=(20, 20, 20), width=2)
        cv.d.text((14, 14), label, font=f, fill=(20, 20, 20))
        made.append(save(cv.img, os.path.join(out_dir, sname + ".png")))
    if only is not None and not made:
        sys.exit(f"no spot {only} on {name}; spots: {', '.join(spots(m))}")
    return made


# ----- tower sight (20 Nov, his ask: "how can I see that tower sight works"): asked of the rules, never worked out here -----

SEEN, HIDDEN = (40, 170, 60), (215, 35, 35)


def ask_sight(name, base=None):
    """The rules' answer (Hollowtide.Headless sight): every tower with its reach, the walls, and each road point seen or hidden."""
    import subprocess
    sys.path.insert(0, os.path.join(REPO, "content"))
    import headless_tool
    cmd = [headless_tool.tool(), "sight", "--content", os.path.join(REPO, "content"), "--map", name]
    if base:
        cmd += ["--base", base]
    out = subprocess.run(cmd, capture_output=True, text=True, env=dict(os.environ, DOTNET_ROOT=os.path.expanduser("~/.dotnet")))
    if out.returncode:
        sys.exit("the rules' sight command failed:\n" + (out.stdout + out.stderr)[-1500:])
    return json.loads(out.stdout)


def draw_sight(cv, data, tower_ids=None):
    """Each tower's reach ring (its reach on its own ground, dashed further where high ground looks down), its walls, and the road
    points in its reach: green where the rules say it sees them, red where a cliff hides them."""
    px = cv.px
    for w in data.get("walls", []):
        cv.line([tuple(w["from"]), tuple(w["to"])], (240, 192, 64) if w["kind"] == "gate" else (70, 70, 70), max(4, px // 3))
    towers = [t for t in data["towers"] if tower_ids is None or t["id"] in tower_ids]
    ids = {t["id"] for t in towers}
    for t in towers:
        x, y = cv.at(*t["pos"])
        rings = [(t["reach"], max(2, px // 8))] + ([(t["reachHigh"], max(1, px // 14))] if t.get("tier") and t.get("reachHigh") else [])
        for r, width in rings:
            rr = r * px
            cv.d.ellipse([x - rr, y - rr, x + rr, y + rr], outline=(30, 60, 160), width=width)
        h = 1.0
        (ax, ay), (bx, by) = cv.at(t["pos"][0] - h, t["pos"][1] + h), cv.at(t["pos"][0] + h, t["pos"][1] - h)
        cv.d.rectangle([ax, ay, bx, by], fill=(30, 60, 160) if t.get("tier") else (90, 60, 30), outline=(0, 0, 0), width=max(2, px // 10))
        cv.text((t["pos"][0], t["pos"][1] + 1.8), f"{t['kind'].replace('_', ' ')} {'high' if t.get('tier') else 'ground'}", max(10, px // 3))
    for p in data["points"]:
        seen = set(p.get("seenBy", [])) & ids
        hid = set(p.get("hiddenFrom", [])) & ids
        if seen or hid:
            cv.dot(p["at"], 0.35, SEEN if seen else HIDDEN, (0, 0, 0))


def shoot_sight(name, base=None, out_dir=None):
    """The whole map with every tower's sight, and one close-up per tower, into tmp/map-shots/<map>/sight-<base>/."""
    m = json.load(open(os.path.join(REPO, "content", "maps", name + ".json")))
    data = ask_sight(name, base)
    tag = os.path.basename(base)[:-5] if base else "start"
    out_dir = out_dir or os.path.join(REPO, "tmp", "map-shots", name, "sight-" + tag)
    os.makedirs(out_dir, exist_ok=True)
    hw, hh = m["width"] / 2, m["height"] / 2
    m.setdefault("prebuilt", {})
    if base:
        m["prebuilt"] = {}   # his base replaces the start set; the rules' answer carries its towers and walls
    made = []
    key = "green dot: a road point the tower sees   red dot: in its reach but a cliff hides it   ring: its reach (thin: from high ground)"
    cv = draw(m, (-hw, -hh, hw, hh), WHOLE_PX, fine_grid=False)
    draw_sight(cv, data)
    _label(cv, [f"{m.get('name', name)}: tower sight ({tag})", key])
    made.append(save(cv.img, os.path.join(out_dir, "whole.png")))
    for t in data["towers"]:
        r = t.get("reachHigh", t["reach"]) + 2
        c = t["pos"]
        box = (max(-hw, c[0] - r), max(-hh, c[1] - r), min(hw, c[0] + r), min(hh, c[1] + r))
        cv = draw(m, box, SPOT_PX // 2, fine_grid=True)
        draw_sight(cv, data, {t["id"]})
        n = sum(1 for p in data["points"] if t["id"] in p.get("seenBy", []))
        hid = sum(1 for p in data["points"] if t["id"] in p.get("hiddenFrom", []))
        _label(cv, [f"{t['kind'].replace('_', ' ')} at x {c[0]:g}, y {c[1]:g} on {'high' if t.get('tier') else 'low'} ground: sees {n} road points, {hid} hidden by a cliff", key])
        made.append(save(cv.img, os.path.join(out_dir, f"tower-{c[0]:g}_{c[1]:g}.png")))
    return made


def _label(cv, lines):
    f = font(26)
    y = 10
    for s in lines:
        l, t_, r, b = cv.d.textbbox((12, y), s, font=f)
        cv.d.rectangle([l - 6, t_ - 4, r + 6, b + 4], fill=(250, 246, 235), outline=(20, 20, 20))
        cv.d.text((12, y), s, font=f, fill=(20, 20, 20))
        y = b + 10


def main():
    if len(sys.argv) < 2:
        sys.exit("usage: map_shot.py <map> [spot] | map_shot.py <map> --sight [<his-bases json>]")
    if "--sight" in sys.argv:
        rest = sys.argv[sys.argv.index("--sight") + 1:]
        for p in shoot_sight(sys.argv[1], rest[0] if rest and rest[0] else None):
            print(p)
        return
    for p in shoot(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 and sys.argv[2] else None):
        print(p)


if __name__ == "__main__":
    main()
