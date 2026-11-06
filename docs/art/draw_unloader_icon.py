"""The unloader's bar icon, drawn by hand because the building has no model for "make icons" to render yet: a small shed with
an open chute, and the storehouse's wood on its sign. Same size and tilted view as the rendered icons.

Usage: python3 -I -B draw_unloader_icon.py <wood icon png> <out png>
"""
import sys

from PIL import Image, ImageDraw

SCALE = 4
SIZE = 128 * SCALE
LINE = (28, 22, 20, 255)
WALL_LIT, WALL_DARK = (196, 120, 84, 255), (150, 84, 58, 255)
ROOF_LIT, ROOF_DARK = (58, 126, 196, 255), (38, 92, 150, 255)
PLANK, CHUTE, INSIDE = (214, 170, 116, 255), (120, 124, 132, 255), (52, 40, 36, 255)


def iso(x, y, z):
    """A point of the little building in icon pixels: x runs down right, y down left, z up."""
    return ((66 + (x - y) * 0.85) * SCALE, (72 + (x + y) * 0.42 - z * 0.85) * SCALE)


def face(d, pts, fill):
    d.polygon([iso(*p) for p in pts], fill=fill)
    corners = [iso(*p) for p in pts]
    d.line(corners + corners[:1], fill=LINE, width=int(1.4 * SCALE), joint="curve")


def main():
    wood_path, out = sys.argv[1:3]
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    w, h = 26, 34
    # The two walls we see.
    face(d, [(-w, w, 0), (w, w, 0), (w, w, h), (-w, w, h)], WALL_DARK)
    face(d, [(w, w, 0), (w, -w, 0), (w, -w, h), (w, w, h)], WALL_LIT)
    # Planks on the lit wall.
    for k in (10, 20):
        d.line([iso(w, w, k * 1.2), iso(w, -w, k * 1.2)], fill=LINE, width=int(0.8 * SCALE))
    # The roof, leaning to the ridge.
    ridge = h + 20
    face(d, [(w + 5, w + 5, h - 2), (w + 5, -w - 5, h - 2), (0, -w - 5, ridge), (0, w + 5, ridge)], ROOF_LIT)
    face(d, [(w + 5, w + 5, h - 2), (-w - 5, w + 5, h - 2), (-w - 5, 0, ridge - 8), (0, w + 5, ridge)], ROOF_DARK)
    # The open mouth in the dark wall, and the chute sloping out of it.
    face(d, [(-12, w, 8), (10, w, 8), (10, w, 24), (-12, w, 24)], INSIDE)
    face(d, [(-12, w, 12), (10, w, 12), (10, w + 24, 0), (-12, w + 24, 0)], CHUTE)
    face(d, [(-12, w, 12), (-12, w + 24, 0), (-12, w + 24, 6), (-12, w, 18)], PLANK)
    # The sign on the lit wall, with the pile item on it.
    sign = [(w, 20, 12), (w, -16, 12), (w, -16, 32), (w, 20, 32)]
    face(d, sign, PLANK)
    wood = Image.open(wood_path).convert("RGBA").resize((40 * SCALE, 40 * SCALE), Image.LANCZOS)
    cx, cy = iso(w, 2, 22)
    im.alpha_composite(wood, (int(cx - wood.width / 2), int(cy - wood.height / 2)))
    im.resize((128, 128), Image.LANCZOS).save(out)


if __name__ == "__main__":
    main()
