#!/usr/bin/env python3
"""Build the how to play card: one screen, pictures first.

Writes docs/how-to-play.html (one file, pictures inside it) and docs/art/how-to-play.png (the same card at 1600 by 900,
for the itch page or a menu screen). Pictures come from the Blender renders in docs/art/oak and today's game shots.

Usage: python3 -I docs/art/how_to_play.py
"""
import base64
import io
import os
import subprocess
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DOCS = os.path.dirname(HERE)
OAK = os.path.join(HERE, "oak")
SHOTS = os.path.join(HERE, "how-to-play")  # the 8 Nov game shots
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def pic(path, box=None, width=420):
    """Crop, shrink and return a jpeg data address."""
    img = Image.open(path).convert("RGB")
    if box:
        img = img.crop(box)
    if img.width > width:
        img = img.resize((width, round(img.height * width / img.width)), Image.LANCZOS)
    buf = io.BytesIO()
    img.save(buf, "JPEG", quality=82)
    return "data:image/jpeg;base64," + base64.b64encode(buf.getvalue()).decode()


DAY = [
    ("Gather", "Lumber camps cut wood, mines dig stone.", pic(os.path.join(OAK, "oak_makers.png"), (190, 460, 680, 680))),
    ("Belts", "Belts carry the items. Drag to lay one.", pic(os.path.join(OAK, "oak_family.png"), (370, 380, 980, 670))),
    ("Makers", "A maker turns wood into planks, stone into blocks.", pic(os.path.join(OAK, "axis_saw_table.png"), (300, 330, 1500, 830))),
    ("Storehouse", "Keeps what the belts bring. Planks pay for anything that costs wood.", pic(os.path.join(OAK, "stone_makers.png"), (1160, 400, 1500, 700))),
]
NIGHT = [
    ("Towers", "A tower shoots what the belt feeds it.", pic(os.path.join(SHOTS, "towers", "towers.png"), (520, 150, 1100, 500))),
    ("Walls", "Walls and gates slow them down.", pic(os.path.join(SHOTS, "walls", "walls.png"), (220, 320, 1400, 560))),
]
HEARTH = """<svg viewBox="0 0 120 90" role="img" aria-label="Hearthfire"><rect width="120" height="90" fill="#16233a"/>
<circle cx="60" cy="44" r="34" fill="#7fe3ff" opacity="0.18"/><rect x="38" y="62" width="44" height="14" rx="3" fill="#6b7480"/>
<polygon points="60,12 74,40 60,66 46,40" fill="#7fe3ff" stroke="#e6faff" stroke-width="2"/></svg>"""
RIFT = pic(os.path.join(SHOTS, "walls", "walls.png"), (560, 78, 1040, 146))

ARROWS = """<svg viewBox="0 0 120 90" role="img" aria-label="In and out arrows"><rect width="120" height="90" fill="#2b4a2a"/>
<rect x="45" y="0" width="30" height="90" fill="#c98a4b"/><rect x="32" y="28" width="56" height="34" rx="4" fill="#e0a868"/>
<polygon points="60,24 50,10 70,10" fill="#e5484d" stroke="#fff" stroke-width="1.5"/>
<polygon points="60,82 50,68 70,68" fill="#3b82f6" stroke="#fff" stroke-width="1.5"/></svg>"""


def step(n, name, line, src):
    return (f'<div class="step"><div class="pic"><img src="{src}" alt="{name}"></div>'
            f'<div class="cap"><b><i>{n}</i>{name}</b><span>{line}</span></div></div>')


def arrow():
    return '<div class="arr">&#10140;</div>'


day = arrow().join(step(i + 1, *s) for i, s in enumerate(DAY))
night = (step(1, "Rift", "At dusk the Hollow walk out of the rift.", RIFT) + arrow()
         + arrow().join(step(i + 2, *s) for i, s in enumerate(NIGHT)) + arrow()
         + '<div class="step"><div class="pic" style="background:#16233a">' + HEARTH + '</div><div class="cap"><b><i>4</i>Hearthfire</b>'
         + '<span>Keep it burning till dawn. Dawn burns them away.</span></div></div>')

KEYS = [
    ("R", "turns a building before you place it"),
    ("Space", "pauses, press again to go on"),
    ("Left drag", "lays a belt or a wall"),
    ("Right click", "sends the hero to chop, dig or carry"),
]
keys = "".join(f'<div class="key"><kbd>{k}</kbd><span>{t}</span></div>' for k, t in KEYS)

HTML = f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>How to play</title>
<style>
body {{ margin:0; background:#14171c; color:#e6e8eb; font:16px/1.35 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }}
.card {{ max-width:1600px; margin:0 auto; padding:18px 16px; box-sizing:border-box; }}
h1 {{ margin:0; font-size:30px; }} .sub {{ color:#ffd27a; margin:2px 0 12px; font-size:17px; }}
.loop {{ border:3px solid; border-radius:14px; padding:10px 12px 12px; margin-bottom:12px; background:#1c2128; }}
.loop h2 {{ margin:0 0 8px; font-size:22px; display:flex; gap:10px; align-items:baseline; }} .loop h2 small {{ font-size:15px; color:#cfd3d8; font-weight:400; }}
.day {{ border-color:#d9a441; }} .day h2 {{ color:#ffd27a; }} .night {{ border-color:#6d6ad9; background:#181a2c; }} .night h2 {{ color:#b9b6ff; }}
.row {{ display:flex; align-items:stretch; gap:4px; }}
.step {{ flex:1; min-width:0; display:flex; flex-direction:column; background:#0b0d11; border-radius:10px; overflow:hidden; }}
.pic {{ height:150px; display:flex; align-items:center; justify-content:center; background:#0b0d11; }}
.pic img, .pic svg {{ width:100%; height:100%; object-fit:cover; display:block; }}
.cap {{ padding:7px 9px 9px; }} .cap b {{ display:block; font-size:18px; }} .cap span {{ font-size:14px; color:#cfd3d8; }}
.cap i {{ font-style:normal; display:inline-block; width:22px; height:22px; line-height:22px; text-align:center; border-radius:50%; margin-right:6px; font-size:13px; }}
.day .cap i {{ background:#d9a441; color:#14171c; }} .night .cap i {{ background:#6d6ad9; color:#fff; }}
.arr {{ align-self:center; font-size:26px; color:#6b7480; flex:0 0 auto; }}
.keys {{ display:grid; grid-template-columns:120px 1.3fr repeat(4,1fr); gap:10px; align-items:center; background:#1c2128; border:3px solid #39414c; border-radius:14px; padding:10px 12px; }}
.keys .io {{ grid-row:span 1; }} .io svg {{ width:120px; height:90px; display:block; border-radius:8px; }}
.key {{ display:flex; align-items:center; gap:8px; font-size:14px; }}
kbd {{ background:#e6e8eb; color:#14171c; border-radius:6px; padding:5px 9px; font:700 15px Helvetica,Arial,sans-serif; box-shadow:0 3px 0 #8a929c; white-space:nowrap; }}
.inout {{ font-size:15px; }} .red {{ color:#ff6b6f; font-weight:700; }} .blue {{ color:#6aa8ff; font-weight:700; }}
@media (max-width:900px) {{
  .row {{ flex-direction:column; }} .arr {{ transform:rotate(90deg); font-size:20px; }} .pic {{ height:170px; }}
  .keys {{ grid-template-columns:1fr; }}
}}
</style></head><body><div class="card">
<h1>How to play</h1>
<p class="sub">By day you build a factory. By night it keeps you alive.</p>
<section class="loop day"><h2>Day <small>build while the sun is up</small></h2><div class="row">{day}</div></section>
<section class="loop night"><h2>Night <small>hold until dawn</small></h2><div class="row">{night}</div></section>
<section class="keys"><div class="io">{ARROWS}</div><div class="inout">Items go in at the <span class="red">red arrow</span> and come out at the <span class="blue">blue arrow</span>.</div>{keys}</section>
</div></body></html>
"""


def main():
    out_html = os.path.join(DOCS, "how-to-play.html")
    with open(out_html, "w") as f:
        f.write(HTML)
    print("wrote", out_html, len(HTML) // 1024, "KB")
    if os.path.exists(CHROME):
        out_png = os.path.join(HERE, "how-to-play.png")
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--window-size=1600,900",
                        f"--screenshot={out_png}", "file://" + out_html], capture_output=True, check=False)
        print("wrote", out_png)
    else:
        print("no Chrome, skipped the picture", file=sys.stderr)


if __name__ == "__main__":
    main()
