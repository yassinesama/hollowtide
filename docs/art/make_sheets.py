"""Tile the preview pictures into one labelled sheet per group, for the art pick review.

Usage: python3 -I make_sheets.py <candidates.txt> <preview folder> <out folder>

Reads candidates.txt (group | CODE label | path), finds <preview folder>/<CODE>.png for each line,
and writes <out folder>/<group>.png: a grid of tiles on a light background, each tile captioned with
its code and label, so Yassine can answer "T3 for the flame tower" without opening any model.
"""

import os
import sys
from collections import OrderedDict

from PIL import Image, ImageDraw, ImageFont

TILE = 240
CAPTION = 34
COLS = 6


def font(size):
    for path in ("/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def main():
    cand, prev_dir, out_dir = sys.argv[1:4]
    groups = OrderedDict()
    with open(cand) as f:
        for line in f:
            if not line.strip() or line.startswith("#"):
                continue
            group, label, _ = [p.strip() for p in line.split("|")]
            groups.setdefault(group, []).append(label)
    os.makedirs(out_dir, exist_ok=True)
    big = font(18)
    for group, labels in groups.items():
        rows = (len(labels) + COLS - 1) // COLS
        sheet = Image.new("RGB", (COLS * TILE, rows * (TILE + CAPTION)), (236, 232, 222))
        draw = ImageDraw.Draw(sheet)
        for i, label in enumerate(labels):
            code = label.split()[0]
            x = (i % COLS) * TILE
            y = (i // COLS) * (TILE + CAPTION)
            draw.rectangle([x + 4, y + 4, x + TILE - 4, y + TILE + CAPTION - 4], fill=(250, 248, 242), outline=(190, 184, 170))
            path = os.path.join(prev_dir, code + ".png")
            if os.path.exists(path):
                pic = Image.open(path).convert("RGBA").resize((TILE - 16, TILE - 16))
                sheet.paste(pic, (x + 8, y + 8), pic)
            else:
                draw.text((x + 20, y + TILE // 2), "no preview", fill=(160, 40, 40), font=big)
            draw.text((x + 10, y + TILE - 2), label, fill=(20, 20, 20), font=big)
        out = os.path.join(out_dir, group + ".png")
        sheet.save(out)
        print(f"wrote {out} ({len(labels)} tiles)")


if __name__ == "__main__":
    main()
