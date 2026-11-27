"""Draw a Hollowtide map file as a picture, so it can be reviewed without reading JSON.

Usage: python3 -I draw_map.py <map.json> <out.svg>

Reads the map (content/maps/*.json) and writes one SVG: the keep and its start light in the middle,
each resource node as a coloured circle sized by its radius with its purity written on it
(0.5x poor, 1x normal, 2x rich), the lake, the two rifts, the ruins, and straight dashed lines
showing the summer road from each rift to the keep around the lake. A legend sits on the right.
"""

import json
import math
import os
import re
import sys

SCALE = 14  # pixels per old two metre tile (draw() halves it for a map in one metre tiles)
LEGEND_W = 300

NODE_COLOURS = {
    "woods": "#2f7d32",
    "quarry": "#8d8d8d",
    "iron": "#8a4b2a",
    "coal": "#222222",
    "copper": "#c2703d",
    "silver": "#d9dde3",
    "pond": "#3b82c4",
}

NODE_WORDS = {
    "woods": "woods (wood)",
    "quarry": "quarry (stone)",
    "iron": "iron seam (iron ore)",
    "coal": "coal seam (coal)",
    "copper": "copper seam (copper)",
    "silver": "silver vein (silver)",
    "pond": "pond (fish)",
}


# colour and the short label written on each prebuilt building
BUILDING_LOOK = {
    "arrow_tower": ("#2f6b2f", "ARR"),
    "flame_tower": ("#b5361a", "FLM"),
    "frost_tower": ("#2b6cb0", "FRS"),
    "tesla_tower": ("#b7791f", "TSL"),
    "holy_tower": ("#a08a2a", "HLY"),
    "catapult": ("#6b4a2b", "CAT"),
    "lumber_camp": ("#5a3b1f", "lc"),
    "mine": ("#555555", "mn"),
    "forge": ("#7a3b1f", "frg"),
    "fletcher": ("#8a5a2b", "flt"),
    "kiln": ("#3b5b8a", "kln"),
    "pot_maker": ("#8a3b3b", "pot"),
    "storehouse": ("#6b5a3a", "store"),
}


def to_px(m, pos):
    """Map tiles (origin at the centre, y north) to SVG pixels (origin top left, y down)."""
    x, y = pos
    return ((x + m["width"] / 2) * SCALE, (m["height"] / 2 - y) * SCALE)


def esc(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def groves_of(nodes):
    """Wood comes as groves of single trees (content/groves.py): node ids <grove>_1 .. <grove>_n. Returns
    {grove id: [tree nodes]} for the woods, so a grove is labelled once and listed once."""
    out = {}
    for n in nodes:
        if n["kind"] == "woods":
            out.setdefault(re.sub(r"_\d+$", "", n["id"]), []).append(n)
    return out


def draw(m, roads=None):
    """A map in one metre tiles ("tileMetres": 1, the grid halved on 8 Nov) is drawn at half the pixels per tile, so the
    picture keeps its size and every distance label reads in the map's own tiles."""
    global SCALE, K
    base, K = SCALE, (2 if m.get("tileMetres") == 1 else 1)
    SCALE = base / K
    try:
        return _draw(m, roads)
    finally:
        SCALE = base


K = 1  # tiles per old two metre tile, set by draw()


def _sides():
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "content", "buildings.json")
    try:
        with open(path) as f:
            return {k: b.get("tiles", 1) for k, b in json.load(f).items() if isinstance(b, dict) and "displayName" in b}
    except OSError:
        return {}


def _draw(m, roads=None):
    """roads, when given (mapgen.py does): {(rift id, "summer" or "winter"): [points from the rift to the keep]}."""
    w = m["width"] * SCALE
    h = m["height"] * SCALE
    out = []
    add = out.append
    add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{w + LEGEND_W}" height="{h}" viewBox="0 0 {w + LEGEND_W} {h}" font-family="Helvetica, Arial, sans-serif">')
    add(f'<rect x="0" y="0" width="{w}" height="{h}" fill="#7da35a"/>')
    add(f'<rect x="{w}" y="0" width="{LEGEND_W}" height="{h}" fill="#f4f1ea"/>')

    # Grid every 5 tiles, light, so distances can be read.
    for gx in range(0, m["width"] + 1, 5 * K):
        add(f'<line x1="{gx * SCALE}" y1="0" x2="{gx * SCALE}" y2="{h}" stroke="#6b9150" stroke-width="1"/>')
    for gy in range(0, m["height"] + 1, 5 * K):
        add(f'<line x1="0" y1="{gy * SCALE}" x2="{w}" y2="{gy * SCALE}" stroke="#6b9150" stroke-width="1"/>')

    # Rings of distance from the keep: the start light, then 20 and 35 tiles.
    cx, cy = to_px(m, m["hearthfire"]["pos"])
    for r, label in ((20 * K, f"{20 * K} tiles"), (35 * K, f"{35 * K} tiles")):
        add(f'<circle cx="{cx}" cy="{cy}" r="{r * SCALE}" fill="none" stroke="#3f5f2a" stroke-width="2" stroke-dasharray="6 6"/>')
        add(f'<text x="{cx + 4}" y="{cy - r * SCALE + 16}" font-size="14" fill="#2d4520">{label}</text>')

    # Water.
    for water in m.get("water", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in water["polygon"]))
        add(f'<polygon points="{pts}" fill="#4a90c8" stroke="#1e5a8a" stroke-width="3"/>')
        xs = [p[0] for p in water["polygon"]]
        ys = [p[1] for p in water["polygon"]]
        lx, ly = to_px(m, (sum(xs) / len(xs), sum(ys) / len(ys)))
        name = water.get("kind", "lake")
        add(f'<text x="{lx}" y="{ly}" font-size="16" fill="white" text-anchor="middle" font-weight="bold">{name}</text>')
        for f in water.get("fords", []):  # a ford: a water tile walkers can cross, drawn as a sandy square
            fx, fy = to_px(m, f)
            add(f'<rect x="{fx - SCALE / 2:.1f}" y="{fy - SCALE / 2:.1f}" width="{SCALE:.1f}" height="{SCALE:.1f}" fill="#d9c08a" stroke="#8a6a3a"/>')
        if water.get("fords"):
            fx, fy = to_px(m, water["fords"][0])
            add(f'<text x="{fx - 8}" y="{fy + 4}" font-size="13" fill="#14171c" text-anchor="end" font-weight="bold">ford</text>')
        if water.get("freezes"):
            add(f'<text x="{lx}" y="{ly + 18}" font-size="13" fill="white" text-anchor="middle">frozen in winter</text>')

    # Mountains: solid rock nobody walks through (bats fly over).
    for rock in m.get("mountains", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in rock["polygon"]))
        add(f'<polygon points="{pts}" fill="#8a7f72" stroke="#4d453c" stroke-width="3"/>')
    # Dense forest: a wall of trees nobody walks through (not the woods you cut).
    for wood in m.get("forest", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in wood["polygon"]))
        add(f'<polygon points="{pts}" fill="#1f4a1c" stroke="#0f2a0d" stroke-width="3"/>')
    # Plateaus: high ground, a cliff all round except at the ramps (pale thick lines).
    for hill in m.get("plateaus", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in hill["polygon"]))
        add(f'<polygon points="{pts}" fill="#c9b27c" stroke="#5a4426" stroke-width="5"/>')
        sl = hill.get("slope")
        for a, b in hill.get("ramps", []):
            if sl and "foot" in sl and "top" in sl:
                # The ramp's slope (19 Nov late): it runs out from the rim over the low ground, from its top (the pale bar) down to
                # its foot. One band a tile, the high ground's tan fading to the low ground's green, a dark line down each side
                # (a slope's sides are walls: on and off only at the foot and the top).
                dx, dy = sl["foot"][0] - sl["top"][0], sl["foot"][1] - sl["top"][1]
                bands = max(1, int(round(math.hypot(dx, dy))))
                for i in range(bands):
                    t0, t1, mix = i / bands, (i + 1) / bands, (i + 0.5) / bands
                    quad = [(a[0] + dx * t0, a[1] + dy * t0), (b[0] + dx * t0, b[1] + dy * t0), (b[0] + dx * t1, b[1] + dy * t1), (a[0] + dx * t1, a[1] + dy * t1)]
                    pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, q) for q in quad))
                    rgb = tuple(int(hi + (lo - hi) * mix) for hi, lo in zip((0xc9, 0xb2, 0x7c), (0x7d, 0xa3, 0x5a)))
                    add(f'<polygon points="{pts}" fill="#{rgb[0]:02x}{rgb[1]:02x}{rgb[2]:02x}" stroke="#5a4426" stroke-width="0.6" stroke-opacity="0.5"/>')
                for p in (a, b):
                    (x1, y1), (x2, y2) = to_px(m, p), to_px(m, (p[0] + dx, p[1] + dy))
                    add(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="#5a4426" stroke-width="3"/>')
            (ax, ay), (bx, by) = to_px(m, a), to_px(m, b)
            add(f'<line x1="{ax:.1f}" y1="{ay:.1f}" x2="{bx:.1f}" y2="{by:.1f}" stroke="#f7ecc8" stroke-width="8" stroke-linecap="round"/>')

    if roads is not None:
        for (rid, season), path in roads.items():
            pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in path))
            if season == "summer":
                add(f'<polyline points="{pts}" fill="none" stroke="#7a1f1f" stroke-width="3" stroke-dasharray="10 8" opacity="0.8"/>')
            elif path != roads.get((rid, "summer")):
                add(f'<polyline points="{pts}" fill="none" stroke="#ffffff" stroke-width="3" stroke-dasharray="4 8" opacity="0.9"/>')
    # Summer roads, drawn as a rough guide: rift to keep, through its pass and around the lake when they are in the way.
    rocky = bool(m.get("mountains"))
    for rift in (m["rifts"] if roads is None else []):
        rx, ry = rift["pos"]
        path = [rift["pos"]]
        if rx < 0 and rocky:  # first map: the west pass
            path += [[-25.5, -3]]
        if rx > 0 and rocky:  # first map: the east pass, then north round the lake
            path += [[31.5, 4.5], [28, 11], [23, 14.5], [13, 11]]
        elif rx > 0 and m.get("water"):  # the east rift has the lake in front of it (first map)
            path += [[28, 15], [13, 11]]
        path.append(m["hearthfire"]["pos"])
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in path))
        add(f'<polyline points="{pts}" fill="none" stroke="#7a1f1f" stroke-width="3" stroke-dasharray="10 8" opacity="0.8"/>')
    # Winter road for the east rift, straight over the ice.
    east = [r for r in m["rifts"] if r["pos"][0] > 0]
    if east and m.get("water") and roads is None:
        path = [east[0]["pos"]] + ([[31.5, 4.5]] if rocky else []) + [m["hearthfire"]["pos"]]
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in path))
        add(f'<polyline points="{pts}" fill="none" stroke="#ffffff" stroke-width="3" stroke-dasharray="4 8" opacity="0.9"/>')

    # Start light around the keep (only when it is smaller than the map, otherwise it hides everything).
    r0 = m["startRevealRadius"] * SCALE
    if m["startRevealRadius"] < min(m["width"], m["height"]) / 2:
        add(f'<circle cx="{cx}" cy="{cy}" r="{r0}" fill="#ffe9a8" fill-opacity="0.35" stroke="#f2b632" stroke-width="3"/>')

    # Nodes, under anything built on them. An endless node (100000 or more) shows its kind only.
    pre = m.get("prebuilt", {})
    groves = groves_of(m["nodes"])
    for node in m["nodes"]:
        nx, ny = to_px(m, node["pos"])
        r = node["radius"] * SCALE
        colour = NODE_COLOURS[node["kind"]]
        text_colour = "#111" if node["kind"] in ("silver", "quarry", "copper") else "#fff"
        rich = node.get("purity", 1.0) >= 2.0
        stroke = "#ffd400" if rich else "#111"
        sw = 4 if rich else 2
        add(f'<circle cx="{nx}" cy="{ny}" r="{r}" fill="{colour}" stroke="{stroke}" stroke-width="{sw}"/>')
        endless = node["amount"] >= 100000
        if node["kind"] == "woods":
            continue  # one tree of a grove: the grove gets one label below
        if node["kind"] == "quarry" and node["radius"] <= 0.75 * K and not endless:
            # A boulder: a rock group is labelled once on its middle rock; ring rocks and loose rocks get no label.
            ring = [n for n in m["nodes"] if n["kind"] == "quarry" and re.sub(r"_\d+$", "", n["id"]) == node["id"] and n is not node]
            if ring:
                words = f'{len(ring) + 1} rocks x {node["amount"]}, {node.get("purity", 1.0):g}x'
                add(f'<text x="{nx}" y="{ny + r + 14}" font-size="11" fill="#10220a" text-anchor="middle">{esc(words)}</text>')
            continue
        if not pre:
            add(f'<text x="{nx}" y="{ny + 5}" font-size="13" fill="{text_colour}" text-anchor="middle" font-weight="bold">{node.get("purity", 1.0):g}x</text>')
        label = node["kind"] if endless else f'{node["kind"]} {node["amount"]}'
        add(f'<text x="{nx}" y="{ny + r + 14}" font-size="11" fill="#10220a" text-anchor="middle">{esc(label)}</text>')

    # One label per grove: under its lowest tree, how many trees, the wood in each, the purity.
    for gid, trees in groves.items():
        if any(k in gid for k in ("_wood_", "_lane_", "_cut_", "_loose_")):
            continue  # the woods that fill the map are drawn but not labelled; only resource groves get a label
        gx = sum(t["pos"][0] for t in trees) / len(trees)
        low = min(t["pos"][1] for t in trees)
        px, py = to_px(m, (gx, low))
        t0 = trees[0]
        each = "" if t0["amount"] >= 100000 else f' x {t0["amount"]}'
        words = f"{len(trees)} trees{each}, {t0.get('purity', 1.0):g}x"
        add(f'<text x="{px}" y="{py + t0["radius"] * SCALE + 14}" font-size="11" fill="#10220a" text-anchor="middle">{esc(words)}</text>')

    # Prebuilt pieces (the equilibrium map): belts under buildings, then walls, buildings and splitters.
    for belt in pre.get("belts", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in belt))
        add(f'<polyline points="{pts}" fill="none" stroke="#3b3b3b" stroke-width="5" stroke-linejoin="round"/>')
        add(f'<polyline points="{pts}" fill="none" stroke="#e8d27a" stroke-width="1.5" stroke-dasharray="3 5"/>')
        hx, hy = to_px(m, belt[-1])
        add(f'<circle cx="{hx}" cy="{hy}" r="3.5" fill="#e8d27a" stroke="#3b3b3b"/>')
    for wall in sorted(pre.get("walls", []), key=lambda w: w["kind"] == "gate"):  # a gate shows on top of its wall line
        (ax, ay), (bx, by) = to_px(m, wall["from"]), to_px(m, wall["to"])
        colour = "#f0c040" if wall["kind"] == "gate" else "#6b6b6b"
        add(f'<line x1="{ax}" y1="{ay}" x2="{bx}" y2="{by}" stroke="{colour}" stroke-width="7" stroke-linecap="square"/>')
    sides = _sides() if K == 2 else {}
    for b in pre.get("buildings", []):
        kind = b["kind"]
        size = SCALE * sides.get(kind, 1) if K == 2 else SCALE
        bx, by = to_px(m, b["pos"])
        fill, short = BUILDING_LOOK.get(kind, ("#999999", kind[:3]))
        add(f'<rect x="{bx - size / 2}" y="{by - size / 2}" width="{size}" height="{size}" fill="{fill}" stroke="#111" stroke-width="2"/>')
        add(f'<text x="{bx}" y="{by + 4}" font-size="8" fill="#fff" text-anchor="middle" font-weight="bold">{esc(short)}</text>')
    for s in pre.get("splitters", []):
        sx, sy = to_px(m, s["pos"])
        add(f'<rect x="{sx - 6}" y="{sy - 6}" width="12" height="12" fill="#e8d27a" stroke="#111" stroke-width="2" transform="rotate(45 {sx} {sy})"/>')

    # Ruins.
    for ruin in m.get("ruins", []):
        ux, uy = to_px(m, ruin["pos"])
        add(f'<rect x="{ux - 12}" y="{uy - 12}" width="24" height="24" fill="#a68a64" stroke="#3b2f20" stroke-width="3" transform="rotate(45 {ux} {uy})"/>')
        reward = ", ".join(f"{v} {k}" for k, v in ruin["reward"].items())
        add(f'<text x="{ux}" y="{uy + 30}" font-size="12" fill="#10220a" text-anchor="middle">ruin: {esc(reward)}</text>')

    # Rifts.
    for rift in m["rifts"]:
        rx, ry = to_px(m, rift["pos"])
        add(f'<circle cx="{rx}" cy="{ry}" r="22" fill="#4b1060" stroke="#d946ef" stroke-width="5"/>')
        add(f'<text x="{rx}" y="{ry + 42}" font-size="14" fill="#2a0636" text-anchor="middle" font-weight="bold">{esc(rift["id"].replace("_", " "))}</text>')

    # The keep and the Hearthfire.
    add(f'<rect x="{cx - 14}" y="{cy - 14}" width="28" height="28" fill="#5a4632" stroke="#111" stroke-width="3"/>')
    add(f'<circle cx="{cx}" cy="{cy}" r="7" fill="#ff7a1a"/>')
    add(f'<text x="{cx}" y="{cy + 32}" font-size="13" fill="#111" text-anchor="middle" font-weight="bold">Hearthfire</text>')

    # Legend.
    lx = w + 20
    y = 36
    add(f'<text x="{lx}" y="{y}" font-size="20" font-weight="bold" fill="#111">{esc(m.get("name", "map"))}</text>')
    y += 22
    add(f'<text x="{lx}" y="{y}" font-size="13" fill="#333">{m["width"]} by {m["height"]} tiles, grid {5 * K} tiles</text>')
    y += 34
    for kind, colour in NODE_COLOURS.items():
        add(f'<circle cx="{lx + 10}" cy="{y - 5}" r="9" fill="{colour}" stroke="#111" stroke-width="2"/>')
        add(f'<text x="{lx + 28}" y="{y}" font-size="14" fill="#111">{esc(NODE_WORDS[kind])}</text>')
        y += 26
    y += 8
    lines = [
        ("number on a node", "purity: 0.5x poor, 1x normal, 2x rich"),
        ("small green dots", "trees, one dot each; packed dots block"),
        ("small grey dots", "boulders: stone, a group of 4 for a mine"),
        ("yellow ring", "a rich node (2x)"),
        ("number under it", "how many items it holds"),
        ("pale yellow circle", "the start light, seen from minute one"),
        ("red dashes", "summer road from a rift"),
        ("white dashes", "winter road over the ice"),
        ("purple circle", "a rift"),
        ("grey rock", "mountain: no walking, no building"),
        ("dark green", "dense forest: a wall of trees"),
        ("tan with a dark rim", "high ground; pale bar = ramp up"),
        ("tan fading to green", "the ramp's slope, down from the bar"),
        ("brown diamond", "a ruin and what it gives"),
    ]
    for head, text in lines:
        add(f'<text x="{lx}" y="{y}" font-size="13" fill="#111" font-weight="bold">{esc(head)}</text>')
        y += 17
        add(f'<text x="{lx}" y="{y}" font-size="13" fill="#333">{esc(text)}</text>')
        y += 24

    # A prebuilt map gets a key to the building labels instead of the distance list.
    if pre:
        y += 6
        add(f'<text x="{lx}" y="{y}" font-size="14" fill="#111" font-weight="bold">Buildings (all placed at the start)</text>')
        y += 22
        for kind, (fill, short) in BUILDING_LOOK.items():
            add(f'<rect x="{lx}" y="{y - 12}" width="34" height="16" fill="{fill}" stroke="#111"/>')
            add(f'<text x="{lx + 17}" y="{y}" font-size="10" fill="#fff" text-anchor="middle" font-weight="bold">{esc(short)}</text>')
            add(f'<text x="{lx + 44}" y="{y}" font-size="13" fill="#333">{esc(kind.replace("_", " "))}</text>')
            y += 21
        add(f'<text x="{lx}" y="{y + 6}" font-size="13" fill="#333">grey bar: stone wall; dark line: belt</text>')
        add(f'<text x="{lx}" y="{y + 24}" font-size="13" fill="#333">dot: the end it feeds; diamond: splitter</text>')
        add("</svg>")
        return "\n".join(out)

    # Distances from the keep, as a quick check of "near" and "far".
    y += 6
    add(f'<text x="{lx}" y="{y}" font-size="14" fill="#111" font-weight="bold">Distance from the keep</text>')
    y += 20
    top, col = y, 0
    rows = [(n["pos"], n["kind"], n.get("purity", 1.0)) for n in m["nodes"] if n["kind"] != "woods"
            and not (n["kind"] == "quarry" and (re.search(r"_\d+$", n["id"]) or "_loose_" in n["id"]))]
    for gid, trees in groves.items():  # a resource grove is listed once, at its middle; lane, cut and loose clusters are not
        if any(k in gid for k in ("_wood_", "_lane_", "_cut_", "_loose_")):
            continue
        mid = (sum(t["pos"][0] for t in trees) / len(trees), sum(t["pos"][1] for t in trees) / len(trees))
        rows.append((mid, f"grove of {len(trees)}", trees[0].get("purity", 1.0)))
    for pos, kind, purity in sorted(rows, key=lambda r: math.dist(r[0], m["hearthfire"]["pos"])):
        if y > h - 8:  # second column when the first is full
            y, col = top, col + 1
        d = math.dist(pos, m["hearthfire"]["pos"])
        add(f'<text x="{lx + col * 135}" y="{y}" font-size="12" fill="#333">{d:5.0f} tiles  {esc(kind)} {purity:g}x</text>')
        y += 15
    add("</svg>")
    return "\n".join(out)


def main():
    global SCALE
    if len(sys.argv) not in (3, 4):
        sys.exit("usage: draw_map.py <map.json> <out.svg> [pixels per tile, default 14]")
    if len(sys.argv) == 4:
        SCALE = float(sys.argv[3])
    with open(sys.argv[1]) as f:
        m = json.load(f)
    with open(sys.argv[2], "w") as f:
        f.write(draw(m))
    print(f"wrote {sys.argv[2]}")


if __name__ == "__main__":
    main()
