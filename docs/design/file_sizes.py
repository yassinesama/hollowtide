"""Draws the picture of card file-size-max: the files the sessions queue on, their size against the proposed max, and what
the split scheme (docs/design/file-split-scheme.md) does with each.

Sizes and commit counts are read from the repo when it runs; only the verdict words are written here.
Run: python3 docs/design/file_sizes.py   (writes docs/design/file-split/sizes.png)
"""
import os
import subprocess

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(HERE, "file-split", "sizes.png")
FONT = "/System/Library/Fonts/Helvetica.ttc"

BG, INK, SOFT, LINE = (24, 26, 32), (236, 238, 242), (150, 156, 168), (255, 255, 255)
CUT, KEEP, TOOL = (214, 84, 60), (62, 142, 208), (128, 134, 148)
MAX_KB = 40

# file, verdict colour, what happens to it (plain words)
ROWS = [
    ("tools/headless/BotTests.Fight.cs", CUT, "cut now: one file per family of tests"),
    ("tools/headless/BotTests.Economy.cs", CUT, "cut now: one file per family of tests"),
    ("sim/Game/Content.cs", CUT, "cut now: one reader file per content table"),
    ("content/maps/abbey.json", TOOL, "stays whole: a tool writes it, nobody by hand"),
    ("sim/Core/World.Structures.cs", CUT, "cut now: one file per topic, then removed"),
    ("unity/Assets/Hollowtide/World/Feel/MakerPass.cs", CUT, "cut now: one file per kind of motion"),
    ("unity/Assets/Hollowtide/World/Resources/World/Looks.json", KEEP, "under the max, one writer: cut last, if at all"),
    ("content/buildings.json", KEEP, "under the max, one writer: stays whole"),
    ("content/enemies.json", KEEP, "under the max, one writer: stays whole"),
]


def font(size, bold=False):
    return ImageFont.truetype(FONT, size, index=1 if bold else 0)


def commits(path):
    out = subprocess.run(["git", "-C", ROOT, "log", "--since=4 days ago", "--format=%h", "--", path], capture_output=True, text=True, check=True)
    return len(out.stdout.split())


def main():
    facts = [(p, os.path.getsize(os.path.join(ROOT, p)) / 1000.0, commits(p), c, w) for p, c, w in ROWS]
    facts.sort(key=lambda f: -f[1])
    width, row, top, left, bar_left = 2400, 104, 250, 60, 720
    scale = (width - bar_left - 80) / max(f[1] for f in facts)
    img = Image.new("RGB", (width, top + row * len(facts) + 170), BG)
    d = ImageDraw.Draw(img)
    d.text((left, 40), "The files the sessions queue on", font=font(60, True), fill=INK)
    d.text((left, 122), "Bar: how big the file is. White line: the proposed max (%d KB, about 500 lines of code)." % MAX_KB, font=font(34), fill=SOFT)
    max_x = bar_left + MAX_KB * scale
    d.line([max_x, top - 34, max_x, top + row * len(facts) - 10], fill=LINE, width=5)
    for i, (path, kb, n, colour, words) in enumerate(facts):
        y = top + i * row
        d.text((left, y + 2), os.path.basename(path), font=font(38, True), fill=INK)
        d.text((left, y + 50), "%d KB, changed %d times in 4 days" % (round(kb), n), font=font(28), fill=SOFT)
        d.rectangle([bar_left, y + 6, bar_left + kb * scale, y + 46], fill=colour)
        d.rectangle([bar_left - 4, y + 50, bar_left + d.textlength(words, font=font(30)) + 12, y + 92], fill=BG)   # the words stay readable where the max line passes
        d.text((bar_left, y + 54), words, font=font(30), fill=colour if colour != TOOL else SOFT)
    d.text((max_x + 14, top - 44), "max", font=font(32, True), fill=LINE)
    y = top + row * len(facts) + 30
    for x, colour, words in ((left, CUT, "cut into small files now"), (left + 620, KEEP, "stays whole for now"), (left + 1160, TOOL, "written by a tool: no max")):
        d.rectangle([x, y, x + 44, y + 44], fill=colour)
        d.text((x + 60, y + 2), words, font=font(34), fill=INK)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
