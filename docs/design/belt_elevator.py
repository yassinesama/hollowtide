"""Draws the design picture of the belt elevator: docs/design/belt-elevator/elevator.png.

Two views, one idea each: from the side (how a thing rides up the cliff on plates) and from above (one straight line
across the cliff edge). Every number shown is read from docs/design/belt-elevator/proposal.json (the proposed row) and
from content/ (the belt's speed and steps, the height of the abbey's cliffs); none is typed here.

Usage: python3 -I docs/design/belt_elevator.py
"""
import json
import os

from PIL import Image, ImageDraw, ImageFont

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(REPO, "docs", "design", "belt-elevator", "elevator.png")
FONT = "/System/Library/Fonts/Helvetica.ttc"

BG, INK, SOFT = "#14181f", "#f2efe6", "#aab3c2"
LOW, LOW_TOP, HIGH, HIGH_TOP, ROCK, ROCK_DARK = "#2f4a2b", "#4f7a3f", "#3b5c33", "#6a9a4e", "#6b6257", "#4d463e"
BELT, SLAT, FRAME, PLATE, ARROW = "#7a5a30", "#3c2c18", "#b07a34", "#e0a04a", "#ffc533"
ITEMS = ["#c98a3c", "#b9bcc4", "#c98a3c", "#8f6a3a", "#b9bcc4", "#c98a3c"]


def load(path):
    with open(os.path.join(REPO, path), encoding="utf-8") as f:
        return json.load(f)


def font(size, bold=False):
    return ImageFont.truetype(FONT, size, index=1 if bold else 0)


def num(x):
    return str(int(x)) if float(x) == int(x) else f"{x:g}"


def price(cost):
    words = {"wood": "wood", "plank": "planks", "block": "stone blocks", "iron": "iron"}
    return " + ".join(f"{num(v)} {words.get(k, k)}" for k, v in cost.items())


def arrow(d, a, b, colour=ARROW, width=10, head=26):
    d.line([a, b], fill=colour, width=width)
    dx, dy = b[0] - a[0], b[1] - a[1]
    n = (dx * dx + dy * dy) ** 0.5 or 1
    ux, uy = dx / n, dy / n
    left = (b[0] - ux * head - uy * head * 0.6, b[1] - uy * head + ux * head * 0.6)
    right = (b[0] - ux * head + uy * head * 0.6, b[1] - uy * head - ux * head * 0.6)
    tip = (b[0] + ux * head * 0.5, b[1] + uy * head * 0.5)
    d.polygon([tip, left, right], fill=colour)


def belt_side(d, x0, x1, y):
    d.rectangle([x0, y - 20, x1, y], fill=BELT)
    for x in range(int(x0) + 14, int(x1) - 4, 28):
        d.line([(x, y - 20), (x, y)], fill=SLAT, width=4)


def thing(d, cx, base, colour, size=36):
    d.rectangle([cx - size / 2, base - size, cx + size / 2, base], fill=colour, outline="#1b1b1b", width=3)


def side_view(d, facts):
    s, rise = 110, facts["rise"]
    low, cliff = 1060, 820
    high = low - rise * s
    d.text((80, 150), "From the side", font=font(46, True), fill=INK)
    # the ground: low on the left, the cliff, high on the right
    d.rectangle([80, low, cliff, 1260], fill=LOW)
    d.rectangle([80, low, cliff, low + 16], fill=LOW_TOP)
    d.rectangle([cliff, high, 1480, 1260], fill=ROCK)
    d.rectangle([cliff, high, 1480, high + 16], fill=HIGH_TOP)
    for i in range(1, 9):
        y = high + 16 + i * (1260 - high - 16) / 9
        d.line([(cliff, y), (cliff + 60 + (i * 37) % 90, y)], fill=ROCK_DARK, width=5)
    d.text((cliff + 250, (high + low) / 2 - 30), f"cliff: {num(rise)} tiles tall", font=font(40), fill=INK)
    # the belts on both floors, a tile away from the cliff edge
    belt_side(d, 110, cliff - s, low)
    belt_side(d, cliff + s, 1450, high)
    for x in (190, 360, 530):
        thing(d, x, low - 20, ITEMS[(x // 10) % len(ITEMS)])
    for x in (cliff + s + 90, cliff + s + 300):
        thing(d, x, high - 20, ITEMS[(x // 10) % len(ITEMS)])
    arrow(d, (230, low - 120), (470, low - 120))
    arrow(d, (cliff + s + 60, high - 120), (cliff + s + 300, high - 120))
    # the elevator: a leaning frame at the foot, plates that never stop, a deck on top
    foot = (cliff - s * 0.78, low)
    head = (cliff - s * 0.12, high - 70)
    for off in (-26, 26):
        d.line([(foot[0] + off, foot[1]), (head[0] + off, head[1])], fill=FRAME, width=12)
    d.rectangle([cliff - s, low - 20, cliff, low], fill=FRAME)
    d.rectangle([cliff - 30, high - 20, cliff + s, high], fill=FRAME)
    plates = 6
    for i in range(plates):
        t = (i + 0.5) / plates
        cx = foot[0] + (head[0] - foot[0]) * t
        cy = foot[1] - 40 + (head[1] + 60 - foot[1] + 40) * t
        d.rectangle([cx - 44, cy - 8, cx + 44, cy + 4], fill=PLATE, outline="#1b1b1b", width=2)
        thing(d, cx, cy - 8, ITEMS[i % len(ITEMS)], 34)
    arrow(d, (foot[0] - 120, low - 90), (head[0] - 120, high + 40))
    d.text((90, high - 40), "plates never stop,", font=font(40), fill=INK)
    d.text((90, high + 10), "one thing on each plate", font=font(40), fill=INK)
    # the two tiles it stands on
    d.line([(cliff - s, low + 40), (cliff, low + 40)], fill=ARROW, width=6)
    d.text((cliff - s - 150, low + 56), "its tile at the foot", font=font(34), fill=ARROW)
    d.line([(cliff, high - 150), (cliff + s, high - 150)], fill=ARROW, width=6)
    d.text((cliff - 30, high - 205), "its tile on top", font=font(34), fill=ARROW)
    return rise


def top_view(d, facts):
    t, ox, oy = 120, 1600, 330
    cols, rows, edge, row = 6, 3, 3, 1
    d.text((ox, 150), "From above: one straight line", font=font(46, True), fill=INK)
    d.text((ox, oy - 60), "low ground", font=font(34), fill=SOFT)
    d.text((ox + edge * t + 30, oy - 60), "high ground", font=font(34), fill=SOFT)
    for c in range(cols):
        for r in range(rows):
            x, y = ox + c * t, oy + r * t
            d.rectangle([x, y, x + t, y + t], fill=LOW if c < edge else HIGH, outline=BG, width=3)
    d.rectangle([ox + edge * t - 9, oy - 10, ox + edge * t + 9, oy + rows * t + 10], fill=ROCK)
    d.text((ox + edge * t - 80, oy + rows * t + 20), "cliff edge", font=font(34), fill=SOFT)
    y0, y1 = oy + row * t + 22, oy + (row + 1) * t - 22
    for c in range(cols):
        x = ox + c * t
        lift = c in (edge - 1, edge)
        d.rectangle([x + (0 if c else 8), y0, x + t - (0 if c < cols - 1 else 8), y1], fill=FRAME if lift else BELT)
        for k in range(1, 4):
            xx = x + k * t / 4
            d.line([(xx, y0), (xx, y1)], fill=PLATE if lift else SLAT, width=6 if lift else 4)
    d.rectangle([ox + (edge - 1) * t, y0 - 8, ox + (edge + 1) * t, y1 + 8], outline=ARROW, width=6)
    arrow(d, (ox + 40, oy + row * t + t / 2), (ox + cols * t - 60, oy + row * t + t / 2), width=8)
    d.text((ox + (edge - 1) * t - 40, y1 + 20), "in", font=font(34, True), fill=ARROW)
    d.text((ox + (edge + 1) * t + 6, y1 + 20), "out", font=font(34, True), fill=ARROW)
    d.text((ox + (edge - 1) * t + 8, y0 - 60), "the elevator", font=font(34, True), fill=ARROW)
    return oy + rows * t + 90


def lines(d, x, y, rows):
    for head, text in rows:
        d.text((x, y), head, font=font(36, True), fill=ARROW)
        y += 46
        for line in text:
            d.text((x, y), line, font=font(36), fill=INK)
            y += 46
        y += 22
    return y


def main():
    row = load("docs/design/belt-elevator/proposal.json")["belt_elevator"]
    belt = load("content/buildings.json")["belt"]
    abbey = load("content/maps/abbey.json")
    rise = max(p["height"] for p in abbey["plateaus"] if p.get("height"))
    per_second = belt["speed"] / belt["spacing"]
    ride = rise / belt["speed"]
    iron = next(s for s in belt["tiers"] if s["name"] == "Iron")
    steps = ", ".join(s["name"] for s in belt["tiers"])
    step_price = lambda s: price({k: v * row["countsAsBeltTiles"] for k, v in s["price"].items()})

    img = Image.new("RGB", (2400, 1400), BG)
    d = ImageDraw.Draw(img)
    d.text((80, 50), "Belt elevator: a belt goes up or down a cliff", font=font(64, True), fill=INK)
    side_view(d, {"rise": rise})
    y = top_view(d, {})
    lines(d, 1600, y, [
        ("How you build it", ["Drag a belt across a cliff edge:", "the elevator is laid by itself.", "Drag from the top and it goes down."]),
        ("How much it carries", [f"The same as the belt: about {per_second:.0f} things a second.", f"The ride up {num(rise)} tiles adds about {ride:.0f} second."]),
        ("Price, a first guess", [f"{price(row['cost'])}, from fire level {row['level']}."]),
        ("Steps: the belt's own", [f"{steps}. It steps up with its belt.", f"Iron runs {num(iron['rateScale'])} times faster; a step costs {step_price(iron)}."]),
    ])
    d.text((80, 1310), "Nobody rides it: not the hero, not a monster. The cliff stays a cliff for walking.", font=font(36), fill=SOFT)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
