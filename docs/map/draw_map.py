"""Draw a Hollowtide map file as a picture, so it can be reviewed without reading JSON.

Usage: python3 -I draw_map.py <map.json> <out.svg>

Reads the map (content/maps/*.json) and writes one SVG: the keep and its start light in the middle,
each resource node as a coloured circle sized by its radius with its purity written on it
(0.5x poor, 1x normal, 2x rich), the lake, the two rifts, the ruins, and straight dashed lines
showing the summer road from each rift to the keep around the lake. A legend sits on the right.
"""

import json
import math
import sys

SCALE = 7  # pixels per metre
LEGEND_W = 300

NODE_COLOURS = {
    "woods": "#2f7d32",
    "quarry": "#8d8d8d",
    "iron": "#8a4b2a",
    "coal": "#222222",
    "lapis": "#2563eb",
    "copper": "#c2703d",
    "silver": "#d9dde3",
}

NODE_WORDS = {
    "woods": "woods (wood)",
    "quarry": "quarry (stone)",
    "iron": "iron seam (iron ore)",
    "coal": "coal seam (coal)",
    "lapis": "lapis vein (lapis)",
    "copper": "copper seam (copper)",
    "silver": "silver vein (silver)",
}


def to_px(m, pos):
    """Map metres (origin at the centre, y north) to SVG pixels (origin top left, y down)."""
    x, y = pos
    return ((x + m["width"] / 2) * SCALE, (m["height"] / 2 - y) * SCALE)


def esc(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def draw(m):
    w = m["width"] * SCALE
    h = m["height"] * SCALE
    out = []
    add = out.append
    add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{w + LEGEND_W}" height="{h}" viewBox="0 0 {w + LEGEND_W} {h}" font-family="Helvetica, Arial, sans-serif">')
    add(f'<rect x="0" y="0" width="{w}" height="{h}" fill="#7da35a"/>')
    add(f'<rect x="{w}" y="0" width="{LEGEND_W}" height="{h}" fill="#f4f1ea"/>')

    # Grid every 10 m, light, so distances can be read.
    for gx in range(0, m["width"] + 1, 10):
        add(f'<line x1="{gx * SCALE}" y1="0" x2="{gx * SCALE}" y2="{h}" stroke="#6b9150" stroke-width="1"/>')
    for gy in range(0, m["height"] + 1, 10):
        add(f'<line x1="0" y1="{gy * SCALE}" x2="{w}" y2="{gy * SCALE}" stroke="#6b9150" stroke-width="1"/>')

    # Rings of distance from the keep: the start light, then 40 m and 70 m.
    cx, cy = to_px(m, m["hearthfire"]["pos"])
    for r, label in ((40, "40 m"), (70, "70 m")):
        add(f'<circle cx="{cx}" cy="{cy}" r="{r * SCALE}" fill="none" stroke="#3f5f2a" stroke-width="2" stroke-dasharray="6 6"/>')
        add(f'<text x="{cx + 4}" y="{cy - r * SCALE + 16}" font-size="14" fill="#2d4520">{label}</text>')

    # Water.
    for water in m.get("water", []):
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in water["polygon"]))
        add(f'<polygon points="{pts}" fill="#4a90c8" stroke="#1e5a8a" stroke-width="3"/>')
        xs = [p[0] for p in water["polygon"]]
        ys = [p[1] for p in water["polygon"]]
        lx, ly = to_px(m, (sum(xs) / len(xs), sum(ys) / len(ys)))
        add(f'<text x="{lx}" y="{ly}" font-size="16" fill="white" text-anchor="middle" font-weight="bold">lake</text>')
        add(f'<text x="{lx}" y="{ly + 18}" font-size="13" fill="white" text-anchor="middle">frozen in winter</text>')

    # Summer roads, drawn as a rough guide: rift to keep, bending around the lake when it is in the way.
    for rift in m["rifts"]:
        rx, ry = rift["pos"]
        path = [rift["pos"]]
        if rx > 0:  # the east rift has the lake in front of it
            path += [[56, 30], [26, 22]]
        path.append(m["hearthfire"]["pos"])
        pts = " ".join(f"{px:.1f},{py:.1f}" for px, py in (to_px(m, p) for p in path))
        add(f'<polyline points="{pts}" fill="none" stroke="#7a1f1f" stroke-width="3" stroke-dasharray="10 8" opacity="0.8"/>')
    # Winter road for the east rift, straight over the ice.
    east = [r for r in m["rifts"] if r["pos"][0] > 0]
    if east:
        ax, ay = to_px(m, east[0]["pos"])
        add(f'<line x1="{ax}" y1="{ay}" x2="{cx}" y2="{cy}" stroke="#ffffff" stroke-width="3" stroke-dasharray="4 8" opacity="0.9"/>')

    # Start light around the keep.
    r0 = m["startRevealRadius"] * SCALE
    add(f'<circle cx="{cx}" cy="{cy}" r="{r0}" fill="#ffe9a8" fill-opacity="0.35" stroke="#f2b632" stroke-width="3"/>')

    # Nodes.
    for node in m["nodes"]:
        nx, ny = to_px(m, node["pos"])
        r = node["radius"] * SCALE
        colour = NODE_COLOURS[node["kind"]]
        text_colour = "#111" if node["kind"] in ("silver", "quarry", "copper") else "#fff"
        rich = node.get("purity", 1.0) >= 2.0
        stroke = "#ffd400" if rich else "#111"
        sw = 4 if rich else 2
        add(f'<circle cx="{nx}" cy="{ny}" r="{r}" fill="{colour}" stroke="{stroke}" stroke-width="{sw}"/>')
        pur = node.get("purity", 1.0)
        pur_txt = f"{pur:g}x"
        add(f'<text x="{nx}" y="{ny + 5}" font-size="13" fill="{text_colour}" text-anchor="middle" font-weight="bold">{pur_txt}</text>')
        add(f'<text x="{nx}" y="{ny + r + 14}" font-size="11" fill="#10220a" text-anchor="middle">{esc(node["kind"])} {node["amount"]}</text>')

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
    add(f'<text x="{lx}" y="{y}" font-size="13" fill="#333">{m["width"]} m by {m["height"]} m, grid 10 m</text>')
    y += 34
    for kind, colour in NODE_COLOURS.items():
        add(f'<circle cx="{lx + 10}" cy="{y - 5}" r="9" fill="{colour}" stroke="#111" stroke-width="2"/>')
        add(f'<text x="{lx + 28}" y="{y}" font-size="14" fill="#111">{esc(NODE_WORDS[kind])}</text>')
        y += 26
    y += 8
    lines = [
        ("number on a node", "purity: 0.5x poor, 1x normal, 2x rich"),
        ("yellow ring", "a rich node (2x)"),
        ("number under it", "how many items it holds"),
        ("pale yellow circle", "the start light, seen from minute one"),
        ("red dashes", "summer road from a rift"),
        ("white dashes", "winter road over the ice"),
        ("purple circle", "a rift"),
        ("brown diamond", "a ruin and what it gives"),
    ]
    for head, text in lines:
        add(f'<text x="{lx}" y="{y}" font-size="13" fill="#111" font-weight="bold">{esc(head)}</text>')
        y += 17
        add(f'<text x="{lx}" y="{y}" font-size="13" fill="#333">{esc(text)}</text>')
        y += 24

    # Distances from the keep, as a quick check of "near" and "far".
    y += 6
    add(f'<text x="{lx}" y="{y}" font-size="14" fill="#111" font-weight="bold">Distance from the keep</text>')
    y += 20
    for node in sorted(m["nodes"], key=lambda n: math.dist(n["pos"], m["hearthfire"]["pos"])):
        d = math.dist(node["pos"], m["hearthfire"]["pos"])
        add(f'<text x="{lx}" y="{y}" font-size="12" fill="#333">{d:5.0f} m  {esc(node["kind"])} {node.get("purity", 1.0):g}x</text>')
        y += 15
    add("</svg>")
    return "\n".join(out)


def main():
    if len(sys.argv) != 3:
        sys.exit("usage: draw_map.py <map.json> <out.svg>")
    with open(sys.argv[1]) as f:
        m = json.load(f)
    with open(sys.argv[2], "w") as f:
        f.write(draw(m))
    print(f"wrote {sys.argv[2]}")


if __name__ == "__main__":
    main()
