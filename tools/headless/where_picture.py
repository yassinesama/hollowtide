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
pts = [d["fire"]] + d["trees"] + d["road"] + [s["at"] for s in d["spots"]]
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
for i, s in enumerate(d["spots"], 1):
    x, y = at(s["at"])
    for t in s["trees"]:
        tx, ty = at(t)
        g.line([x, y, tx, ty], fill=(90, 170, 220), width=1)
for i, s in enumerate(d["spots"], 1):
    x, y = at(s["at"])
    g.rectangle([x - 11, y - 11, x + 11, y + 11], fill=(30, 90, 160), outline=(140, 200, 255), width=2)
    g.text((x, y), str(i), fill=(255, 255, 255), font=small, anchor="mm")
fx, fy = at(d["fire"])
g.ellipse([fx - 12, fy - 12, fx + 12, fy + 12], fill=(240, 140, 40))
n = len(d["spots"])
g.text((14, 12), f"{d['need']} on {d['map']}: {n} more camps (numbered in the order the script takes them), then it says no: {n + len(d['camps'])} in all", fill=(235, 235, 235), font=font)
g.text((14, 40), f"each with {d['treesPerCamp']:.0f} trees of its own; red: the archers' reach of the monsters' road ({d['archerReach']:.0f} m); grey: camps standing; orange: the fire", fill=(170, 175, 185), font=small)
img.save(sys.argv[2])
print(sys.argv[2])
