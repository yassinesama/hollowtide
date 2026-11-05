"""Draw the three rule diagrams for research/blueprints/LEARNINGS.md.

Usage: python3 blueprint_diagrams.py <out dir>
Writes diagram-select-crop.png, diagram-partial-placement.png and diagram-phone-flow.png.
Pure Pillow, no game assets. Tiles are drawn as squares so the pictures read on a phone.
"""
import sys

from PIL import Image, ImageDraw, ImageFont

BG = (245, 240, 228)
INK = (40, 36, 32)
GRID = (205, 198, 184)
BUILT = (96, 120, 150)
GHOST_OK = (90, 170, 100)
GHOST_BAD = (205, 80, 70)
ROCK = (120, 110, 100)
SELECT = (230, 150, 40)
BELT = (190, 160, 90)


def font(size):
    for name in ("/System/Library/Fonts/Helvetica.ttc", "/System/Library/Fonts/Supplemental/Arial.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


F = font(22)
FS = font(18)
FB = font(26)


def grid(d, x0, y0, cols, rows, cell):
    for c in range(cols + 1):
        d.line([(x0 + c * cell, y0), (x0 + c * cell, y0 + rows * cell)], fill=GRID, width=1)
    for r in range(rows + 1):
        d.line([(x0, y0 + r * cell), (x0 + cols * cell, y0 + r * cell)], fill=GRID, width=1)


def tile(d, x0, y0, c, r, cell, colour, label=None, outline=None):
    x, y = x0 + c * cell, y0 + r * cell
    d.rectangle([x + 3, y + 3, x + cell - 3, y + cell - 3], fill=colour, outline=outline or colour, width=3)
    if label:
        d.text((x + cell / 2, y + cell / 2), label, fill=(255, 255, 255), font=FS, anchor="mm")


def arrow(d, x1, y1, x2, y2, colour=INK, width=4):
    d.line([(x1, y1), (x2, y2)], fill=colour, width=width)
    import math
    ang = math.atan2(y2 - y1, x2 - x1)
    for s in (1, -1):
        d.line([(x2, y2), (x2 - 14 * math.cos(ang - s * 0.5), y2 - 14 * math.sin(ang - s * 0.5))], fill=colour, width=width)


def caption(d, x, y, lines, f=F):
    for i, line in enumerate(lines):
        d.text((x, y + i * 30), line, fill=INK, font=f)


def select_crop(out):
    im = Image.new("RGB", (1200, 560), BG)
    d = ImageDraw.Draw(im)
    d.text((30, 20), "Mindustry rule: the box you drag is cropped to the things inside it", fill=INK, font=FB)
    cell = 44
    # left: what the player drags
    x0, y0 = 40, 90
    grid(d, x0, y0, 11, 8, cell)
    for c, r in [(4, 2), (5, 2), (6, 2), (4, 3), (6, 3), (4, 4), (5, 4), (6, 4)]:
        tile(d, x0, y0, c, r, cell, BUILT)
    tile(d, x0, y0, 5, 3, cell, BELT, "F")
    d.rectangle([x0 + 1 * cell + 8, y0 + 0 * cell + 8, x0 + 10 * cell - 8, y0 + 7 * cell - 8], outline=SELECT, width=4)
    caption(d, x0, y0 + 8 * cell + 14, ["1. The player drags a big sloppy box.", "Empty tiles come along inside it."])
    # arrow
    arrow(d, 560, 270, 640, 270)
    # right: the stamp that results
    x1, y1 = 680, 90
    grid(d, x1, y1, 11, 8, cell)
    for c, r in [(4, 2), (5, 2), (6, 2), (4, 3), (6, 3), (4, 4), (5, 4), (6, 4)]:
        tile(d, x1, y1, c, r, cell, BUILT)
    tile(d, x1, y1, 5, 3, cell, BELT, "F")
    d.rectangle([x1 + 4 * cell + 2, y1 + 2 * cell + 2, x1 + 7 * cell - 2, y1 + 5 * cell - 2], outline=SELECT, width=4)
    d.ellipse([x1 + 5 * cell + 12, y1 + 3 * cell + 12, x1 + 6 * cell - 12, y1 + 4 * cell - 12], outline=INK, width=3)
    caption(d, x1, y1 + 8 * cell + 14, ["2. The stamp keeps only the built tiles, 3 by 3 here.", "The circle is its centre: the stamp hangs there."])
    im.save(out)


def partial_placement(out):
    im = Image.new("RGB", (1200, 700), BG)
    d = ImageDraw.Draw(im)
    d.text((30, 20), "What happens when one tile of the stamp is blocked", fill=INK, font=FB)
    cell = 40
    cols = [("Satisfactory", "all or nothing"), ("Factorio", "refuse, Shift places what fits"), ("Mindustry", "place what fits, always")]
    for i, (name, rule) in enumerate(cols):
        x0 = 40 + i * 390
        y0 = 110
        d.text((x0, 70), name, fill=INK, font=F)
        grid(d, x0, y0, 8, 7, cell)
        tile(d, x0, y0, 5, 3, cell, ROCK)
        for c, r in [(3, 2), (4, 2), (5, 2), (3, 3), (4, 3), (5, 3), (3, 4), (4, 4), (5, 4)]:
            blocked = (c, r) == (5, 3)
            if i == 0:
                colour = GHOST_BAD
            elif i == 1:
                colour = GHOST_BAD if blocked else GHOST_OK
            else:
                colour = GHOST_BAD if blocked else GHOST_OK
            if blocked:
                d.rectangle([x0 + c * cell + 6, y0 + r * cell + 6, x0 + (c + 1) * cell - 6, y0 + (r + 1) * cell - 6], outline=colour, width=4)
            else:
                tile(d, x0, y0, c, r, cell, colour)
        y = y0 + 7 * cell + 16
        if i == 0:
            lines = ["Whole hologram turns red.", "Click does nothing.", "Player must move or nudge it."]
        elif i == 1:
            lines = ["Normal click: refused, nothing placed.", "Shift click: the 8 green tiles are", "placed, the red one is skipped."]
        else:
            lines = ["Click: the 8 green tiles are placed,", "the red one is skipped, no question", "asked. Same on phone (tick button)."]
        caption(d, x0, y, lines, FS)
    d.text((40, 560), "Grey = a rock already there. Green = will be placed. Red outline = blocked, skipped. Red fill = the whole stamp is refused.", fill=INK, font=FS)
    d.text((40, 590), "Hollowtide already skips refused spots on a drag row (DESIGN.md, 5 Nov), so the Mindustry rule is the one that matches.", fill=INK, font=FS)
    im.save(out)


def phone_flow(out):
    im = Image.new("RGB", (1200, 640), BG)
    d = ImageDraw.Draw(im)
    d.text((30, 20), "Mindustry on a phone: the stamp sits in the middle of the screen, the map moves under it", fill=INK, font=FB)
    cell = 34
    steps = [
        ("1. Tap copy,\ndrag a box", True, False),
        ("2. Stamp appears\nat screen centre", False, True),
        ("3. Pan the map,\nstamp stays put", False, True),
        ("4. Rotate with a button,\ntap the tick", False, True),
    ]
    for i, (title, selecting, stamp) in enumerate(steps):
        x0 = 30 + i * 292
        y0 = 90
        # phone frame
        d.rounded_rectangle([x0, y0, x0 + 260, y0 + 440], radius=22, outline=INK, width=4, fill=(255, 253, 248))
        gx, gy = x0 + 10, y0 + 60
        grid(d, gx, gy, 7, 9, cell)
        shift = 1 if i >= 2 else 0
        for c, r in [(1 + shift, 6), (2 + shift, 6), (1 + shift, 7)]:
            tile(d, gx, gy, c, r, cell, BUILT)
        if selecting:
            for c, r in [(1, 1), (2, 1), (1, 2)]:
                tile(d, gx, gy, c, r, cell, BUILT)
            d.rectangle([gx + 0 * cell + 6, gy + 0 * cell + 6, gx + 4 * cell - 6, gy + 3 * cell - 6], outline=SELECT, width=4)
        if stamp:
            cc, cr = 3, 4
            rot = i == 3
            cells = [(-1, -1), (0, -1), (-1, 0)] if not rot else [(0, -1), (0, 0), (-1, -1)]
            for dc, dr in cells:
                tile(d, gx, gy, cc + dc, cr + dr, cell, GHOST_OK)
            d.ellipse([gx + cc * cell - 6, gy + cr * cell - 6, gx + cc * cell + 6, gy + cr * cell + 6], fill=INK)
        if i == 2:
            arrow(d, gx + 2.5 * cell, gy + 8.6 * cell, gx + 4.5 * cell, gy + 8.6 * cell, SELECT)
            d.text((gx + 3.5 * cell, gy + 8.0 * cell), "finger drags the map", fill=SELECT, font=FS, anchor="mm")
        # bottom buttons
        by = y0 + 390
        labels = ["copy", "tick"] if selecting else ["save", "x", "flip", "rot", "tick"]
        for j, lab in enumerate(labels):
            bx = x0 + 14 + j * 48
            d.rounded_rectangle([bx, by, bx + 42, by + 42], radius=8, outline=INK, width=2)
            d.text((bx + 21, by + 21), lab, fill=INK, font=FS, anchor="mm")
        d.multiline_text((x0 + 130, y0 + 30), title, fill=INK, font=FS, anchor="mm", align="center")
    caption(d, 30, 560, ["Why it works with one finger: the finger never has to hold the stamp AND move the map. The stamp is pinned to the screen,", "the map slides under it, and one tap on the tick places everything that fits (blocked tiles are skipped)."], FS)
    im.save(out)


def main():
    out = sys.argv[1]
    select_crop(f"{out}/diagram-select-crop.png")
    partial_placement(f"{out}/diagram-partial-placement.png")
    phone_flow(f"{out}/diagram-phone-flow.png")
    print("wrote 3 diagrams to", out)


main()
