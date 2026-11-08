#!/usr/bin/env python3
"""Put the 8 Nov pictures into the itch page draft, docs/itch-page.html.

Adds the SHIFT theme line, today's game shots in the side column, and four new sections (how to play, stone looks,
banners, bosses). Every block sits between <!-- x:name --> markers, so a second run replaces it instead of adding it
twice. Run docs/art/how_to_play.py first: the card picture comes from it.

Usage: python3 -I docs/art/itch_page_extras.py
"""
import base64
import html
import io
import os
import re

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DOCS = os.path.dirname(HERE)
PAGE = os.path.join(DOCS, "itch-page.html")
OAK = os.path.join(HERE, "oak")
SHOTS = os.path.join(DOCS, "playtest", "2026-11-08-stone")


def pic(path, box=None, width=640):
    img = Image.open(path).convert("RGB")
    if box:
        img = img.crop(box)
    if img.width > width:
        img = img.resize((width, round(img.height * width / img.width)), Image.LANCZOS)
    buf = io.BytesIO()
    img.save(buf, "JPEG", quality=80)
    return "data:image/jpeg;base64," + base64.b64encode(buf.getvalue()).decode()


def tip(inner, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{inner}<span class="pop">{html.escape(pop)}</span></span>'


def shot(src, alt):
    return f'<div class="shot real"><img src="{src}" alt="{html.escape(alt)}"></div>'


def figure(src, name, line, pop, cls=""):
    return tip(f'<span class="fig"><img src="{src}" alt="{html.escape(name)}"><b>{html.escape(name)}</b>'
               f'<span>{html.escape(line)}</span></span>', pop, cls)


STYLE = """.shot.real { padding:0; } .shot.real img { width:100%; height:100%; object-fit:cover; display:block; }
.theme { font-size:15px; color:#e6e8eb; background:#2a2f4a; border-left:4px solid #b9b6ff; border-radius:6px; padding:7px 10px; margin:0 0 12px; }
.theme b { color:#b9b6ff; letter-spacing:1px; }
.figs { display:grid; grid-template-columns:repeat(4,1fr); gap:10px; } .figs.three { grid-template-columns:repeat(3,1fr); } .figs.three .fig img { aspect-ratio:5 / 2; }
.figs > .tip { display:block; }
.fig { display:flex; flex-direction:column; background:#1c2128; border:1px solid #39414c; border-radius:10px; overflow:hidden; height:100%; }
.fig img { width:100%; aspect-ratio:4 / 3; object-fit:cover; display:block; background:#0b0d11; } .fig b { padding:6px 10px 0; font-size:16px; } .fig span { padding:2px 10px 9px; font-size:14px; color:#cfd3d8; }
.howto img { width:100%; display:block; border-radius:10px; border:1px solid #39414c; }
.flags { display:flex; gap:8px; flex-wrap:wrap; margin-top:8px; } .flag { border-radius:12px; padding:3px 10px; font-size:13px; font-weight:700; color:#14171c; }
@media (max-width:1000px) { .figs, .figs.three { grid-template-columns:1fr 1fr; } }
"""

THEME = ('<p class="theme"><b>SHIFT</b> three ways: day shifts to night, summer shifts to winter, and what the belt '
         'carries shifts what your towers shoot.</p>')


def side():
    walls = pic(os.path.join(SHOTS, "walls", "walls.png"), (120, 40, 1480, 805))
    saw = pic(os.path.join(SHOTS, "saw", "late.png"), (300, 40, 1300, 600))
    towers = pic(os.path.join(SHOTS, "towers", "towers.png"), (360, 80, 1240, 575))
    return "".join([
        tip(shot(walls, "Walls"), "Game shot, 8 Nov: the three wall looks side by side on the road, wood, plank and "
            "stone, with the rift at the top where the Hollow come out.", "right"),
        tip(shot(saw, "Saw table"), "Game shot, 8 Nov: a log rolls down the belt into the saw table on its stone "
            "floor and comes out the other side as planks.", "right"),
        tip(shot(towers, "Towers"), "Game shot, 8 Nov: the same arrow tower in wood (left) and reinforced with stone "
            "(right). The tall banner on each says it is working.", "right"),
    ])


def howto():
    card = pic(os.path.join(HERE, "how-to-play.png"), (0, 0, 1600, 805), 1200)
    return ('<div class="howto" style="margin-top:30px">'
            + tip(f'<img src="{card}" alt="How to play card">', "The card the game shows before the first night. "
                  "Day: gather, belts, makers, storehouse. Night: the rift, towers, walls, the Hearthfire. "
                  "Built by docs/art/how_to_play.py, also as docs/how-to-play.html.")
            + '</div>')


def stone():
    towers = pic(os.path.join(OAK, "stone_towers.png"), (0, 420, 740, 716))
    makers = pic(os.path.join(OAK, "stone_towers.png"), (380, 770, 1080, 1050))
    walls = pic(os.path.join(SHOTS, "walls", "walls.png"), (380, 300, 1420, 716))
    return ('<h3>Wood, then stone</h3><div class="figs three">'
            + figure(towers, "Towers", "Wood first, stone when you reinforce.",
                     "Every building is built in wood. Reinforce it from its panel for a stone cost: double the health "
                     "and a stone base, so from above you tell a stone tower from a wooden one at a glance.")
            + figure(makers, "Makers", "Stone floor, the machine stays oak.",
                     "Saw table, mason, forge, kiln, combiner, storehouse, lumber camp, mine. The stone look keeps the "
                     "wood where wood makes sense, the machine itself and the roof.")
            + figure(walls, "Walls", "Wood, plank, stone.",
                     "A wall goes wood, then plank, then stone, each step tougher. The gate swings open for your hero "
                     "and shuts on the Hollow.", "right")
            + '</div>')


def banners():
    shot_ = pic(os.path.join(SHOTS, "banners", "banners.png"), (560, 300, 1060, 490))
    flags = ('<div class="flags">'
             + tip('<b class="flag" style="background:#3ccf6e">Green: full pace</b>', "The building has what it "
                   "needs and works at full speed.")
             + tip('<b class="flag" style="background:#ffc93c">Amber: slow</b>', "It works, but under half pace or "
                   "about to run out, for example a storehouse with no belt.")
             + tip('<b class="flag" style="background:#ff5a4a">Red: stopped</b>', "Stopped for 3 seconds, nothing "
                   "coming in or nowhere to put it. It blinks, and a red count on the top bar jumps you to it.")
             + '</div>')
    return ('<h3>Banners</h3><div class="two"><div class="box">'
            + tip(f'<img src="{shot_}" alt="Banners" style="width:100%;border-radius:8px;display:block">',
                  "Game shot, 8 Nov: three buildings flying red, green and amber banners.")
            + '</div><div class="box"><h4>Every working building flies a banner</h4><p class="para">A tall pole at its '
            'corner, one colour for how it is doing. Read the whole base from the normal camera height.</p>'
            + flags + '</div></div>')


BOSSES = [
    ("bone_hound_run.png", "Bone hound", "A giant skeleton wolf. Leaps wooden walls.",
     "Fast, 1200 health (40 runners). Hunts your hero and units before buildings and jumps a wooden wall."),
    ("rift_ox_walk.png", "Rift ox", "Backs off, then charges your gate.",
     "Slow, 2000 health. Headbutts with its horns; its charge runs up from four tiles back and hits a wall hard. "
     "When it dies its cart of skulls drops five runners."),
    ("bone_dragon_attack.png", "Bone dragon", "Four legs, no wings, a fire breath.",
     "2400 health. Every 12 seconds a cone of fire 8 tiles long sets wood burning; stone barely burns. Frost hurts "
     "it three times as much."),
    ("skull_colossus_side.png", "Skull colossus", "A tower of skulls on bone legs.",
     "3600 health, six tiles wide. Every 8 seconds it stomps a building flat. Only towers can hurt it, and it "
     "treads trees down on its way."),
]


def bosses():
    cards = "".join(figure(pic(os.path.join(OAK, f), (100, 80, 860, 650), 520), n, l, p, "right" if i == 3 else "")
                    for i, (f, n, l, p) in enumerate(BOSSES))
    return ('<h3>Four bosses</h3><div class="figs">' + cards + '</div><p class="sub" style="margin-top:8px">Each one '
            'breaks a wooden base its own way. Stone walls and better towers hold them.</p>')


def put(page, name, block, anchor, before=True):
    """Replace the marked block, or insert it next to the anchor the first time."""
    start, end = f"<!-- x:{name} -->", f"<!-- /x:{name} -->"
    wrapped = start + block + end
    if start in page:
        return re.sub(re.escape(start) + ".*?" + re.escape(end), lambda m: wrapped, page, count=1, flags=re.S)
    assert page.count(anchor) == 1, f"anchor for {name} not found once"
    return page.replace(anchor, wrapped + anchor if before else anchor + wrapped)


def main():
    page = open(PAGE).read()
    page = put(page, "style", STYLE, "</style>")
    page = put(page, "theme", THEME, '<p class="para">Hollowtide is a small', before=True)
    if "<!-- x:side -->" not in page:
        # first run: the three sketched shots after the cover make way for real ones
        m = re.search(r'(A sketch, not a shot\.</span></span>\n)(.*?)(</div>\n</section>)', page, flags=re.S)
        page = page[:m.start(2)] + "<!-- x:side --><!-- /x:side -->" + page[m.end(2):]
    page = put(page, "side", side(), "", before=True)
    for name, fn in (("howto", howto), ("stone", stone), ("banners", banners), ("bosses", bosses)):
        page = put(page, name, fn(), "<h3>Controls</h3>")
    page = page.replace(
        "Every bar button shows its letter: Belt B, Fork F, Merge M, Lumber camp L, Mine I, Arrow tower 1, Wooden wall V, Gate G, Storehouse T.",
        "The bar has seven groups on keys 1 to 7: Belts, Gather, Refine, Store, Towers, Walls, Tools. Letters pick one "
        "thing: Belt B, Junction F, Lumber camp L, Mine I, Storehouse T, Gate G, Take down X.")
    src = "<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-08-stone holds the 8 Nov game shots; docs/art/oak the Blender renders.</li>"
    if src not in page:
        page = page.replace("</ul></details>", src + "\n</ul></details>")
    for bad in ("\u2014", "\u2013"):
        assert bad not in page, "dash found"
    open(PAGE, "w").write(page)
    print("wrote", PAGE, len(page) // 1024, "KB")


if __name__ == "__main__":
    main()
