"""Write names on a picture: label_picture.py <in.png> <out.png> <y> <name@x> [<name@x> ...]
Each name is centred on its x (pixels) at height y, dark text on a pale band, so the picture reads without a legend."""
import sys

from PIL import Image, ImageDraw, ImageFont


def main(src, out, y, items):
    im = Image.open(src).convert("RGB")
    d = ImageDraw.Draw(im)
    size = max(14, im.width // 45)
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf", size)
    except OSError:
        font = ImageFont.load_default()
    for item in items:
        name, x = item.rsplit("@", 1)
        x = int(x)
        w = d.textlength(name, font=font)
        d.rectangle((x - w / 2 - 6, y - 4, x + w / 2 + 6, y + size + 6), fill=(236, 232, 220))
        d.text((x - w / 2, y), name, fill=(30, 30, 30), font=font)
    im.save(out)
    print("wrote", out)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]), sys.argv[4:])
