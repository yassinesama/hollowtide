"""Each gate of a drawn map, old and new, one above the other (26 Nov, card two-gates-room: proof that the rift now stands further from the
choke point). Uses the map sheet's own picture (content/map_sheet.py picture): rock, grass, high ground, the monsters' road in yellow,
the walls that close it in white, each rift in purple, then cuts out the west and the east end of the map.
Usage: python3 -I content/gate_pictures.py <old design file or <commit>:<path>> <new design file> <out folder>
Writes <name>-west-gate.png and <name>-east-gate.png into the out folder (made if missing)."""
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import map_sheet  # noqa: E402
from PIL import Image  # noqa: E402

S = 6   # map_sheet.picture's square size in pixels


def load(ref):
    if ":" in ref and not os.path.exists(ref):
        root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        return json.loads(subprocess.run(["git", "-C", root, "show", ref], capture_output=True, text=True, check=True).stdout)
    with open(ref) as f:
        return json.load(f)


def whole(design, path):
    got = map_sheet.measure(design)
    map_sheet.picture(design, got["_paths"], got["_walls"], path)
    return Image.open(path).convert("RGB")


def main():
    old, new, out = load(sys.argv[1]), load(sys.argv[2]), sys.argv[3]
    os.makedirs(out, exist_ok=True)
    a, b = whole(old, os.path.join(out, "old-whole.png")), whole(new, os.path.join(out, "new-whole.png"))
    # 60 tiles wide at each end, measured from the canvas edge, whole height; the new canvas is wider, so each end is cut from its own edge
    cut = 60 * S
    for side in ("west", "east"):
        ends = []
        for im in (a, b):
            box = (0, 0, cut, im.height) if side == "west" else (im.width - cut, 0, im.width, im.height)
            ends.append(im.crop(box))
        both = Image.new("RGB", (cut, ends[0].height + ends[1].height + 8), (20, 20, 24))
        both.paste(ends[0], (0, 0))
        both.paste(ends[1], (0, ends[0].height + 8))
        path = os.path.join(out, f"{new['name']}-{side}-gate.png")
        both.save(path)
        print(path)


if __name__ == "__main__":
    main()
