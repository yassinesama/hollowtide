"""Where a need's script would build, in order, drawn over the map (23 Nov, his "show me on the map where the lumber jack are going to be built").

    python3 -I tools/headless/where_picture.py <where.json> <picture.png>
The json is what headless "where" writes (make bots-where). Dark ground; red: the archers' reach of the monsters' road (no camp there);
the road; trees; the fire; camps already standing (grey); the spots in the order the script takes them (1 first), each with lines to
the trees in its reach.
"""
import json
import sys
from PIL import Image, ImageDraw, ImageFont

d = json.load(open(sys.argv[1]))
S = 9  # pixels a metre
towers = d["need"] == "need:towers"
pts = [d["fire"]] + d["road"] + [s["at"] for s in d["spots"]] + d.get("belts", []) + ([] if towers else d["trees"])
x0 = min(p[0] for p in pts) - 15; x1 = max(p[0] for p in pts) + 15
y0 = min(p[1] for p in pts) - 15; y1 = max(p[1] for p in pts) + 15
W, H = int((x1 - x0) * S), int((y1 - y0) * S) + 70
img = Image.new("RGB", (W, H), (20, 23, 28))
reach = Image.new("RGBA", (W, H), (0, 0, 0, 0))
rd = ImageDraw.Draw(reach)


def at(p):
    return ((p[0] - x0) * S, (y1 - p[1]) * S + 70)


r = d["archerReach"] * S
for q in d["road"][::2]:
    x, y = at(q)
    rd.ellipse([x - r, y - r, x + r, y + r], fill=(190, 50, 50, 40))
img.paste(reach, (0, 0), reach)
g = ImageDraw.Draw(img)
try:
    font = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf", 18)
    small = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf", 13)
except OSError:
    font = small = ImageFont.load_default()
for q in d["road"]:
    x, y = at(q)
    g.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(200, 90, 70))
for t in d["trees"]:
    x, y = at(t)
    g.ellipse([x - 4, y - 4, x + 4, y + 4], fill=(60, 150, 70))
for c in d["camps"]:
    x, y = at(c)
    g.rectangle([x - 9, y - 9, x + 9, y + 9], outline=(150, 150, 150), width=3)
if towers:
    ring = Image.new("RGBA", (W, H), (0, 0, 0, 0)); rg = ImageDraw.Draw(ring)
    for s in d["spots"]:
        x, y = at(s["at"]); rr = s["reach"] * S
        rg.ellipse([x - rr, y - rr, x + rr, y + rr], outline=(120, 190, 255, 120), width=2)
    img.paste(ring, (0, 0), ring)
    for b in d.get("belts", []):
        x, y = at(b)
        g.rectangle([x - S / 2 + 1, y - S / 2 + 1, x + S / 2 - 1, y + S / 2 - 1], fill=(170, 140, 90))
    for j in d.get("junctions", []):
        x, y = at(j)
        g.rectangle([x - 5, y - 5, x + 5, y + 5], fill=(240, 210, 60))
    for t in d.get("towersStanding", []):
        if not any(abs(t[0] - s["at"][0]) < 0.6 and abs(t[1] - s["at"][1]) < 0.6 for s in d["spots"]):
            x, y = at(t)
            g.rectangle([x - 9, y - 9, x + 9, y + 9], outline=(150, 150, 150), width=3)
else:
    for i, s in enumerate(d["spots"], 1):
        x, y = at(s["at"])
        for t in s["trees"]:
            tx, ty = at(t)
            g.line([x, y, tx, ty], fill=(90, 170, 220), width=1)
for i, s in enumerate(d["spots"], 1):
    x, y = at(s["at"])
    hi = s.get("high", False)
    g.rectangle([x - 11, y - 11, x + 11, y + 11], fill=(30, 90, 160) if not hi else (130, 60, 170), outline=(140, 200, 255), width=2)
    g.text((x, y), str(i), fill=(255, 255, 255), font=small, anchor="mm")
fx, fy = at(d["fire"])
g.ellipse([fx - 12, fy - 12, fx + 12, fy + 12], fill=(240, 140, 40))
n = len(d["spots"])
if towers:
    said = "then it says no" if d.get("saysNo") else "the day ended first"
    g.text((14, 12), f"{d['need']} on {d['map']}: {n} arrow towers in the order the script puts them up, {said}", fill=(235, 235, 235), font=font)
    g.text((14, 40), f"blue rings: each tower's reach; brown: the supply belts; yellow: junctions; purple square: high ground; grey: camps and the map's tower; red dots: the monsters' road. {d.get('why', '')}"[:170], fill=(170, 175, 185), font=small)
else:
    g.text((14, 12), f"{d['need']} on {d['map']}: {n} more camps (numbered in the order the script takes them), then it says no: {n + len(d['camps'])} in all", fill=(235, 235, 235), font=font)
    g.text((14, 40), f"each with {d['treesPerCamp']:.0f} trees of its own, within 20 m of a belt it joins; red: the archers' reach of the monsters' road ({d['archerReach']:.0f} m); grey: camps standing; orange: the fire", fill=(170, 175, 185), font=small)
img.save(sys.argv[2])
print(sys.argv[2])
