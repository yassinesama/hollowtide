"""A picture of the bare grey rock floor of a map, before and after a change (26 Nov, card no-grey-floor), to look at and not to count.
Two panels side by side, one square per cell: dark grey is rock under a peak, red is bare grey floor (rock no peak stands on), green is
open ground, yellow is open ground that was rock in the first map, blue is rock the second map added.
Usage: python3 -I content/bare_rock_picture.py <before map file or <commit>:<path>> <after map file> <out.png> [x0 x1 y0 y1 [scale]]
The window is in metres, north up; with no window the whole map is drawn. The out folder is made if it is missing."""
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bare_rock  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

OPEN, ROCK, BARE, OPENED, ADDED = (86, 140, 72), (70, 70, 78), (214, 48, 48), (240, 200, 60), (70, 130, 220)


def load(ref):
    if ":" in ref and not os.path.exists(ref):
        root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        return json.loads(subprocess.run(["git", "-C", root, "show", ref], capture_output=True, text=True, check=True).stdout)
    with open(ref) as f:
        return json.load(f)


def panel(m, other, window, scale, title):
    rock, w, h = bare_rock.map_rock(m)
    bare = bare_rock.bare(rock, w, h)
    old_rock = bare_rock.map_rock(other)[0] if other else set()
    x0, x1, y0, y1 = window
    img = Image.new("RGB", ((x1 - x0) * scale, (y1 - y0) * scale + 18), (20, 20, 24))
    draw = ImageDraw.Draw(img)
    for y in range(y0, y1):
        for x in range(x0, x1):
            c = (int(x + w / 2), int(y + h / 2))
            if not (0 <= c[0] < w and 0 <= c[1] < h):
                continue
            col = BARE if c in bare else ROCK if c in rock else OPENED if c in old_rock else OPEN
            if other and c in rock and c not in old_rock:
                col = ADDED
            px, py = (x - x0) * scale, (y1 - 1 - y) * scale + 18
            draw.rectangle([px, py, px + scale - 1, py + scale - 1], fill=col)
    draw.text((4, 3), f"{title}: {len(bare)} bare cells", fill=(240, 240, 240))
    return img


def main():
    before, after, out = load(sys.argv[1]), load(sys.argv[2]), sys.argv[3]
    w, h = int(after["width"] * after.get("tileMetres", 1)), int(after["height"] * after.get("tileMetres", 1))
    window = tuple(map(int, sys.argv[4:8])) if len(sys.argv) >= 8 else (-w // 2, w // 2, -h // 2, h // 2)
    scale = int(sys.argv[8]) if len(sys.argv) > 8 else max(2, 700 // max(window[1] - window[0], 1))
    a = panel(before, None, window, scale, "before")
    b = panel(after, before, window, scale, "after")
    img = Image.new("RGB", (a.width + b.width + 8, a.height), (20, 20, 24))
    img.paste(a, (0, 0))
    img.paste(b, (a.width + 8, 0))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    img.save(out)
    print(out)


if __name__ == "__main__":
    main()
