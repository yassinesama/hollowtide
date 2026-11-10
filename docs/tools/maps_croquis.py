#!/usr/bin/env python3
"""Draws docs/maps-croquis.html: three sketches of the new valley map for Yassine to pick from.

Each sketch is a 200 by 260 tile map (twice Mountain hold in each direction) drawn as plain SVG.
Run: python3 docs/tools/maps_croquis.py  (from the repo root). Writes docs/maps-croquis.html.
"""
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "docs" / "maps-croquis.html"
S = 1.6  # pixels per tile
W, H = int(200 * S), int(260 * S)

PLATEAU, FLOOR, WATER, RIFT, FIRE, WALL, GATE, TOWER = "#2f4a2f", "#6b5a44", "#2f5f8f", "#8a3fd6", "#f08a24", "#e6e8eb", "#f2c744", "#d9403a"
RES = {"wood": "#4caf50", "stone": "#9aa3ad", "iron": "#6d5a4a", "coal": "#1a1a1a", "silver": "#cfd8dc"}


def tip(short, long, cls=""):
    return '<span class="tip %s" tabindex="0">%s<span class="pop">%s</span></span>' % (cls, short, long)


def poly(points, fill, extra=""):
    pts = " ".join("%.0f,%.0f" % (x * S, y * S) for x, y in points)
    return '<polygon points="%s" fill="%s" %s/>' % (pts, fill, extra)


def path(points, stroke, width=3, dash="8 6"):
    d = "M " + " L ".join("%.0f %.0f" % (x * S, y * S) for x, y in points)
    return '<path d="%s" fill="none" stroke="%s" stroke-width="%d" stroke-dasharray="%s" marker-end="url(#arr)"/>' % (d, stroke, width, dash)


def circle(x, y, r, fill, extra=""):
    return '<circle cx="%.0f" cy="%.0f" r="%.0f" fill="%s" %s/>' % (x * S, y * S, r * S, fill, extra)


def bar(x1, y1, x2, y2, stroke, width=5):
    return '<line x1="%.0f" y1="%.0f" x2="%.0f" y2="%.0f" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (x1 * S, y1 * S, x2 * S, y2 * S, stroke, width)


def tri(x, y, fill=TOWER):
    return '<polygon points="%.0f,%.0f %.0f,%.0f %.0f,%.0f" fill="%s"/>' % ((x) * S, (y - 3) * S, (x - 3) * S, (y + 2) * S, (x + 3) * S, (y + 2) * S, fill)


def res(x, y, kind, n=3):
    out = []
    for i in range(n):
        out.append(circle(x + (i % 2) * 3, y + (i // 2) * 3, 1.6, RES[kind]))
    return "".join(out)


def label(x, y, text, fill="#e6e8eb", size=13):
    return '<text x="%.0f" y="%.0f" fill="%s" font-size="%d" font-weight="700" text-anchor="middle">%s</text>' % (x * S, y * S, fill, size, text)


def svg(body):
    return ('<svg class="map" viewBox="0 0 %d %d" xmlns="http://www.w3.org/2000/svg">'
            '<defs><marker id="arr" markerWidth="8" markerHeight="8" refX="6" refY="4" orient="auto"><path d="M0,0 L8,4 L0,8 z" fill="%s"/></marker></defs>'
            '<rect width="%d" height="%d" fill="%s"/>%s</svg>') % (W, H, RIFT, W, H, PLATEAU, body)


def common_legend():
    items = [(PLATEAU, "High ground", "Where we build. Towers here shoot down into the valley."),
             (FLOOR, "Valley floor", "The enemy road. Belts may cross it, towers may not stand on it, so it stays the monsters' lane."),
             (RIFT, "Rift", "Where the monsters come out. Two per map, far from each other, so the night can come from the left or the right."),
             (FIRE, "Hearthfire", "The base core. Lose it and the game ends."),
             (GATE, "Gate (entry)", "The only way from the valley floor up to the base. Two per map, one wall line each."),
             (WALL, "Wall line", "A short line of wall pieces at the gate. Upgrade wood, plank, stone."),
             (TOWER, "Tower spot", "A good place for a tower on the rim, the first ones prebuilt like today."),
             (WATER, "Water", "Lake or river. Freezes in winter, then monsters walk over it."),
             (RES["wood"], "Woods", "Trees, wood. About twice as many as Mountain hold."),
             (RES["stone"], "Stone", "Quarry rock."), (RES["iron"], "Iron", "Iron ore for the forge."), (RES["coal"], "Coal", "Coal for the forge."), (RES["silver"], "Silver", "The far node, worth a risky belt.")]
    return '<div class="key">' + "".join('<span class="k" style="background:%s;color:#fff;text-shadow:0 0 3px #000">%s</span>' % (c, tip(n, l)) for c, n, l in items) + "</div>"


def map_a():
    """Horseshoe: the valley wraps the base plateau on the left, the top and the right; each arm ends at a gate at the bottom."""
    b = []
    b.append(poly([(20, 40), (180, 40), (180, 215), (150, 215), (150, 70), (50, 70), (50, 215), (20, 215)], FLOOR))
    b.append(poly([(160, 120), (178, 118), (178, 150), (160, 150)], WATER))
    b.append(poly([(75, 110), (100, 105), (105, 135), (80, 140)], WATER))
    b.append(path([(35, 25), (35, 160), (35, 205), (62, 222)], RIFT))
    b.append(path([(165, 25), (165, 160), (165, 205), (138, 222)], RIFT))
    b.append(circle(35, 18, 6, RIFT)); b.append(circle(165, 18, 6, RIFT))
    b.append(circle(100, 228, 6, FIRE))
    b.append(bar(50, 212, 60, 226, WALL)); b.append(bar(150, 212, 140, 226, WALL))
    b.append(circle(55, 219, 3, GATE)); b.append(circle(145, 219, 3, GATE))
    for x, y in [(58, 100), (58, 160), (142, 100), (142, 160), (8, 120), (192, 120), (75, 215), (125, 215)]:
        b.append(tri(x, y))
    for x, y, k in [(90, 245, "wood"), (110, 245, "wood"), (70, 240, "stone"), (130, 240, "stone"), (100, 90, "iron"), (90, 160, "coal"), (110, 175, "wood"), (10, 60, "wood"), (190, 60, "stone"), (5, 180, "silver"), (190, 190, "iron"), (100, 15, "silver"), (60, 10, "wood"), (140, 10, "coal"), (20, 240, "coal"), (180, 240, "wood")]:
        b.append(res(x, y, k))
    b.append(label(100, 150, "base plateau")); b.append(label(100, 32, "far bank", "#c9ced4", 12)); b.append(label(35, 90, "left arm", "#f0e6d8", 12)); b.append(label(165, 90, "right arm", "#f0e6d8", 12))
    return svg("".join(b))


def map_b():
    """Twin valleys: two straight valleys from the top corners, a central ridge between them, the base at the bottom."""
    b = []
    left = [(0, 0), (40, 0), (70, 100), (70, 170), (60, 200), (20, 200), (10, 100), (0, 60)]
    right = [(160, 0), (200, 0), (200, 60), (190, 100), (180, 200), (140, 200), (130, 170), (130, 100)]
    b.append(poly(left, FLOOR)); b.append(poly(right, FLOOR))
    b.append(poly([(20, 90), (50, 95), (55, 120), (25, 125)], WATER))
    b.append(poly([(85, 150), (115, 150), (120, 175), (80, 175)], WATER))
    b.append(path([(20, 15), (40, 100), (45, 190), (70, 212)], RIFT))
    b.append(path([(180, 15), (160, 100), (155, 190), (130, 212)], RIFT))
    b.append(circle(20, 10, 6, RIFT)); b.append(circle(180, 10, 6, RIFT))
    b.append(circle(100, 225, 6, FIRE))
    b.append(bar(58, 202, 68, 218, WALL)); b.append(bar(142, 202, 132, 218, WALL))
    b.append(circle(63, 210, 3, GATE)); b.append(circle(137, 210, 3, GATE))
    for x, y in [(80, 60), (80, 120), (80, 180), (120, 60), (120, 120), (120, 180), (5, 150), (195, 150)]:
        b.append(tri(x, y))
    for x, y, k in [(100, 40, "silver"), (95, 80, "wood"), (105, 100, "stone"), (95, 130, "iron"), (105, 135, "coal"), (85, 240, "wood"), (115, 240, "wood"), (75, 230, "stone"), (125, 230, "stone"), (5, 20, "wood"), (195, 20, "stone"), (3, 180, "coal"), (195, 180, "iron"), (40, 240, "wood"), (160, 240, "wood"), (100, 10, "wood")]:
        b.append(res(x, y, k))
    b.append(label(100, 20, "central ridge")); b.append(label(35, 60, "left valley", "#f0e6d8", 12)); b.append(label(165, 60, "right valley", "#f0e6d8", 12)); b.append(label(100, 205, "base", "#e6e8eb", 12))
    return svg("".join(b))


def map_c():
    """Crossroad: one long valley across the map in front of the base, rifts at both ends, two ramps up."""
    b = []
    b.append(poly([(0, 120), (200, 120), (200, 170), (0, 170)], FLOOR))
    b.append(poly([(0, 60), (30, 60), (30, 120), (0, 120)], FLOOR)); b.append(poly([(170, 60), (200, 60), (200, 120), (170, 120)], FLOOR))
    b.append(poly([(90, 125), (110, 125), (110, 165), (90, 165)], WATER))
    b.append(path([(15, 50), (15, 145), (60, 145), (65, 180)], RIFT))
    b.append(path([(185, 50), (185, 145), (140, 145), (135, 180)], RIFT))
    b.append(circle(15, 45, 6, RIFT)); b.append(circle(185, 45, 6, RIFT))
    b.append(circle(100, 215, 6, FIRE))
    b.append(bar(52, 178, 70, 178, WALL)); b.append(bar(130, 178, 148, 178, WALL))
    b.append(circle(61, 174, 3, GATE)); b.append(circle(139, 174, 3, GATE))
    for x, y in [(40, 180), (80, 180), (120, 180), (160, 180), (40, 110), (160, 110), (100, 110)]:
        b.append(tri(x, y))
    for x, y, k in [(90, 240, "wood"), (110, 240, "wood"), (70, 225, "stone"), (130, 225, "stone"), (20, 220, "iron"), (180, 220, "coal"), (60, 100, "wood"), (140, 100, "wood"), (100, 90, "stone"), (100, 40, "silver"), (50, 30, "iron"), (150, 30, "coal"), (100, 10, "wood"), (95, 145, "wood")]:
        b.append(res(x, y, k))
    b.append(label(100, 70, "north field (across the road)", "#c9ced4", 12)); b.append(label(100, 205, "base", "#e6e8eb", 12)); b.append(label(100, 160, "the road", "#f0e6d8", 12))
    return svg("".join(b))


BANDS = [
    ("A", "#7a4bd0", "The horseshoe", map_a,
     "The valley wraps round the base. Each rift feeds one arm, both arms end at a gate.",
     ["You stand on the plateau and look down into both arms, the purest tower defence view.",
      "A night from the left only touches the left gate. Walls and towers on the right rest, so the SHIFT between sides is felt every night.",
      "Resources on the plateau are safe, the far bank beyond the valley is the risky run with silver."],
     "Risk: the two arms are far apart, so a tower built for the left arm never helps on the right. Doubles the tower bill."),
    ("B", "#2fa35a", "Twin valleys with a central ridge", map_b,
     "Two straight valleys fall from the top corners. The ridge between them is ours and reaches both.",
     ["Towers on the ridge shoot into the left valley or the right, so one line of towers serves both nights.",
      "The ridge is the belt land: iron, coal, stone and silver sit on it in a line toward the base, so belts run straight home.",
      "The outer banks are the greedy option: more wood and stone, but a tower there watches only one valley."],
     "Risk: the ridge gets crowded (towers, belts and makers all want it). Fixed by making it 60 tiles wide."),
    ("C", "#d08e12", "The crossroad", map_c,
     "One long road across the map in front of the base, a rift at each end, two ramps up to the gates.",
     ["The simplest to read: monsters always walk the same road, left to right or right to left.",
      "Both gates sit on the same side of the road, so towers between them cover both. The cheapest defence.",
      "The north field across the road is a second economy you must cross the road to reach, with the river ford in the middle."],
     "Risk: both rifts arrive at nearly the same place, so left and right feel the same. The weakest SHIFT of the three."),
]

QUESTIONS = [
    ("Which croquis?", ["A", "B", "C"], 1, "My pick is B: one tower line covers both valleys, belts run straight down the ridge, and left or right nights still feel different because the valley you must watch changes.",
     "A gives the best looking down feel but costs two full defences. C is the cheapest to build and the least different from today."),
    ("Both rifts every night, or one side per night?", ["Both", "One side"], 1, "My pick: one side per night, the side announced at dusk by the rift glowing. Boss nights open both.",
     "Both every night makes the two gates two equal bills every night. One side per night is the SHIFT: you move your hero and units to the glowing side."),
    ("Can we build on the valley floor?", ["Belts only", "Anything", "Nothing"], 0, "My pick: belts and bridges only. Towers and walls stay on the high ground, so the floor is always the monsters' lane.",
     "Anything on the floor turns the valley back into today's flat map. Nothing on the floor blocks belts to the far resources."),
    ("Where does the Hearthfire sit?", ["Bottom middle", "Centre"], 0, "My pick: bottom middle, both gates in front of it, so the base has a back wall nobody can reach.",
     "A centre Hearthfire can be reached from four sides and needs four walls, which is not what you asked for."),
]


def band(letter, colour, name, draw, goal, lines, risk):
    chips = "".join('<span class="chip">%s</span>' % tip(l.split(",")[0].split(".")[0][:34] + "...", l) for l in lines)
    return ('<div class="band" style="border-color:%s"><div class="head" style="background:%s"><span class="big">%s</span><span class="nm">%s</span></div>'
            '<div class="mid"><h2>%s</h2><div class="line"><span class="lab">200 by 260 tiles, 2 rifts, 2 gates, 2 wall lines</span></div><ul class="why">%s</ul>'
            '<p class="risk">%s</p></div><div class="sk">%s</div></div>') % (
        colour, colour, letter, name, goal, "".join("<li>%s</li>" % l for l in lines), risk, draw())


def card(i, q, pills, pick, line, long):
    ps = "".join('<span class="pill %s">%s</span>' % ("on" if j == pick else "", p) for j, p in enumerate(pills))
    return '<label class="q"><span class="qn">%d</span><span class="qt">%s</span><div class="pills">%s</div>%s</label>' % (i, q, ps, tip('<span class="ql">%s</span>' % line, long))


def main():
    css = (pathlib.Path.home() / ".claude/skills/visual-review-page/template.html").read_text().split("<style>")[1].split("</style>")[0]
    css += ".band{grid-template-columns:104px 1fr 360px}.why{margin:6px 0 0 18px;padding:0;font-size:14px}.why li{margin:3px 0}.risk{margin:8px 0 0;font-size:14px;color:#f0b8b4}svg.map{border-radius:8px}@media(max-width:1000px){.band{grid-template-columns:96px 1fr}.sk{grid-column:1/3}}"
    html = ['<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Valley map croquis</title><style>%s</style></head><body><main>' % css,
            "<h1>Valley map croquis</h1>",
            '<p class="sub">Three sketches for the new starting map: twice the size of Mountain hold (200 by 260 tiles), monsters walk a valley, we build above. Nothing built yet, these are proposals. Hover or tap for the why.</p>',
            common_legend()]
    for b in BANDS:
        html.append(band(*b))
    html.append("<h3>Four picks</h3><div class='cards'>")
    for i, q in enumerate(QUESTIONS, 1):
        html.append(card(i, *q))
    html.append("</div>")
    html.append("<details><summary>What stays the same</summary><ul><li>Mountain hold rules: all three rings, four seasons, 12 nights, waves growing 1.06 a night.</li><li>Prebuilt start: two arrow towers at the gates, start pile 40 wood 40 stone, a ford on each river.</li><li>Today's Mountain hold stays in the game as the small map (100 by 130).</li></ul></details>")
    html.append("</main></body></html>")
    OUT.write_text("".join(html))
    print("wrote", OUT)


if __name__ == "__main__":
    main()
