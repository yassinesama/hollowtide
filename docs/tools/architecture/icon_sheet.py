"""One picture of every icon of a group, with its name under it, to look at them all at once.

    python3 docs/tools/architecture/icon_sheet.py Enemies <out.png>      (Units, Buildings, Items)

Needs Pillow. Each icon is drawn three times as big on the dark grey of the game's panels, so a pale or tiny one shows.
"""
import os
import sys

from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ICONS = os.path.join(ROOT, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")


def main():
    group, out = sys.argv[1], sys.argv[2]
    files = sorted(f for f in os.listdir(os.path.join(ICONS, group)) if f.endswith(".png"))
    cell, label, cols = 192, 18, 7
    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell, rows * (cell + label)), (36, 32, 30))
    draw = ImageDraw.Draw(sheet)
    for i, f in enumerate(files):
        im = Image.open(os.path.join(ICONS, group, f)).convert("RGBA").resize((cell, cell), Image.LANCZOS)
        x, y = (i % cols) * cell, (i // cols) * (cell + label)
        sheet.paste(im, (x, y), im)
        draw.text((x + 4, y + cell + 2), f[:-4], fill=(230, 220, 200))
    sheet.save(out)
    print(f"{len(files)} icons of {group} in {out}")


if __name__ == "__main__":
    main()
