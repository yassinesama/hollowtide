#!/usr/bin/env python3
"""Tile several screenshots into one picture, numbered, to pick the best frame at a glance.

Usage: contact_sheet.py <out.png> <in1.png> <in2.png> ...
"""
import sys

from PIL import Image, ImageDraw


def main() -> None:
    out, paths = sys.argv[1], sys.argv[2:]
    images = [Image.open(p).convert("RGB") for p in paths]
    w, h = images[0].width // 2, images[0].height // 2
    cols = 2
    rows = (len(images) + cols - 1) // cols
    sheet = Image.new("RGB", (w * cols, h * rows), "black")
    for i, img in enumerate(images):
        tile = img.resize((w, h))
        ImageDraw.Draw(tile).text((10, 10), str(i + 1), fill="red")
        sheet.paste(tile, ((i % cols) * w, (i // cols) * h))
    sheet.save(out)
    print("contact sheet saved:", out)


if __name__ == "__main__":
    main()
