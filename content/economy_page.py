"""Builds docs/economy.html: the economy chains, level by level. The words and prices here are written by hand, so change them with the content.

Usage: python3 -I -B content/economy_page.py [repo folder]
"""
import base64, html, os, subprocess, sys, tempfile

REPO = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRATCH = tempfile.mkdtemp()
ICONS = os.path.join(REPO, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
OUT = os.path.join(REPO, "docs", "economy.html")
LEVELS = [(1, "Wood", "#8a5a2b", "#fff"), (2, "Stone", "#7c838c", "#fff"), (3, "Coal and iron", "#8f2f2f", "#fff"),
          (4, "Crystal and copper", "#2f6fb5", "#fff"), (5, "Silver", "#d9dde3", "#14171c")]


def icon(name):
    small = os.path.join(SCRATCH, name.replace("/", "-") + ".png")
    if not os.path.exists(small):
        subprocess.run(["sips", "-Z", "48", os.path.join(ICONS, name + ".png"), "--out", small], check=True, capture_output=True)
    with open(small, "rb") as f:
        return '<img src="data:image/png;base64,' + base64.b64encode(f.read()).decode() + '" alt="">'


PLANK = '<svg viewBox="0 0 32 32"><rect x="3" y="7" width="26" height="7" rx="1" fill="#c9975a"/><rect x="3" y="18" width="26" height="7" rx="1" fill="#a8743a"/></svg>'
BLOCK = '<svg viewBox="0 0 32 32"><rect x="4" y="8" width="24" height="17" rx="2" fill="#aeb4bb"/><path d="M4 16h24M16 8v8M10 16v9M22 16v9" stroke="#5c636b" stroke-width="2"/></svg>'
SAW = '<svg viewBox="0 0 32 32"><circle cx="16" cy="16" r="11" fill="#c8ccd2"/><circle cx="16" cy="16" r="3" fill="#5c636b"/><path d="M16 2l3 5h-6zM16 30l3-5h-6zM2 16l5-3v6zM30 16l-5-3v6z" fill="#c8ccd2"/></svg>'
MASON = '<svg viewBox="0 0 32 32"><rect x="13" y="4" width="6" height="16" fill="#a8743a" transform="rotate(35 16 12)"/><rect x="5" y="20" width="22" height="8" fill="#aeb4bb"/></svg>'
FAST = '<svg viewBox="0 0 32 32"><rect x="3" y="11" width="26" height="10" fill="#a8743a"/><path d="M8 13l4 3-4 3M15 13l4 3-4 3M22 13l4 3-4 3" stroke="#fff" stroke-width="2" fill="none"/></svg>'
WALL = '<svg viewBox="0 0 32 32"><path d="M4 26V10M12 26V10M20 26V10M28 26V10" stroke="#c9975a" stroke-width="6"/></svg>'


def node(label, pic, state, tip, right=False, cls="n"):
    r = " right" if right else ""
    return f'<span class="tip {cls} {state}{r}" tabindex="0"><span class="pic">{pic}</span><span class="tx">{html.escape(label)}</span><span class="pop">{html.escape(tip)}</span></span>'


RAW = {
    0: [("wood", "Items/wood", "T", "Today. A lumber camp on a grove makes 30 wood a minute. Trees grow back.")],
    1: [("stone", "Items/stone", "T", "Today. A mine on a rock group makes 10 stone a minute.")],
    2: [("iron ore", "Items/iron_ore", "T", "Today. A mine makes 10 a minute."), ("coal", "Items/coal", "T", "Today. A mine makes 10 a minute. The forge, the kiln and the pot maker all eat it, so coal is the item that ties levels 3 to 5 together.")],
    3: [("copper", "Items/copper", "T", "Today. A mine makes 10 a minute. No refiner: it goes straight into the lightning tower."), ("lapis", "Items/lapis", "T", "Today. A mine makes 10 a minute.")],
    4: [("silver", "Items/silver", "T", "Today. A mine makes 10 a minute. No refiner: it goes straight into the light tower and the lightning tower.")],
}
REFINER = [
    ("Sawmill", SAW, "N", "New. Costs 20 wood. 2 wood in, 1 plank out, every 2 seconds. Flat out it eats 60 wood a minute, so two camps; one camp alone gives 15 planks a minute. Why: it is the first step of a chain, a choice between burning wood now and building better later."),
    ("Mason", MASON, "N", "New. Costs 10 planks. 2 stone in, 1 block out, every 2 seconds. One mine gives 10 stone a minute, so 5 blocks a minute. Why: stone is slow, so a block is a real saving decision."),
    ("Forge", "Buildings/forge", "C", "Exists, one change. Your note calls it a smelter and its output ingots; I kept the game's words, forge and iron. Costs 8 blocks (today 15 stone). 1 iron ore plus 1 coal in, 1 iron out, every 2 seconds. Today it needs no coal. Why coal: iron then needs two mines side by side, the first time two raw lines must meet."),
    ("Kiln", "Buildings/kiln", "C", "Exists, recipe unchanged. Costs 10 blocks and 5 iron (today 20 stone and 5 iron). 1 lapis plus 1 coal in, 1 frost crystal out, every 2 seconds."),
    ("Pot maker", "Buildings/pot_maker", "C", "Exists, recipes unchanged. Costs 5 planks and 10 blocks (today 10 wood and 20 stone). 1 stone plus 1 coal gives a fire pot, 1 stone plus 1 lapis gives an ice pot, 2 seconds each."),
]
REFINED = {
    0: [("plank", PLANK, "N", "New item. Worth 2 wood. Pays for level 2 things, the core's bills, and later belts and walls.")],
    1: [("block", BLOCK, "N", "New item. Worth 2 stone. Pays for level 3 things and the core's bills.")],
    2: [("iron", "Items/iron", "T", "Today's item. Your note calls it an ingot. Pays for level 4 things and iron arrows.")],
    3: [("frost crystal", "Items/frost_crystal", "T", "Today. Feeds the frost tower. New job: 3 crystals are part of the light tower's price.")],
    4: [("fire pot", "Items/fire_pot", "T", "Today. Ammo for the flame tower and catapult."), ("ice pot", "Items/ice_pot", "T", "Today. Ammo for the catapult.")],
}
PAYS = [
    ("Wood pays for", [
        ("Lumber camp", "Buildings/lumber_camp", "T", "15 wood, as today. Always wood, so a player is never stuck."),
        ("Arrow tower", "Buildings/arrow_tower", "T", "10 wood, as today."),
        ("Storehouse", "Buildings/storehouse", "T", "20 wood, as today."),
        ("Belt, fork, merge", "Buildings/belt", "T", "Belt 0.5 wood a tile, fork 1, merge 1, as today."),
        ("Wooden wall", "Buildings/palisade", "T", "4 wood a tile, 300 health an edge. The tutorial teaches this one."),
        ("Sawmill", SAW, "N", "20 wood. Must cost wood: it is what makes the first plank."),
    ]),
    ("Planks pay for", [
        ("Mine", "Buildings/mine", "T", "8 planks since 8 Nov (was 15 wood): raw wood builds only level 1 things, and the mine is level 2."),
        ("Mason", MASON, "N", "10 planks."),
        ("Combiner", "Buildings/combiner", "C", "10 planks (today 15 stone). The first stone then goes to arrows, not to the building. Makes stone arrows."),
        ("Plank wall", WALL, "N", "2 planks a tile, the same wood as a wooden wall. 600 health an edge, double the wooden wall, half the stone wall. Burns. Mended with planks."),
        ("Catapult", "Buildings/catapult", "C", "5 planks and 15 stone (today 10 wood and 15 stone). Same raw worth."),
        ("Gate", "Buildings/gate", "C", "5 planks. Same raw worth as the old 10 wood. Stays at level 1, so a wall can still cross a belt early, once a sawmill runs."),
    ]),
    ("Blocks pay for", [
        ("Stone wall", "Buildings/stone", "C", "3 blocks a tile, same raw worth as 6 stone, 1200 health an edge. Stays at level 2, so it is on the Play map; drawn here because blocks pay for it."),
        ("Reinforce", "Buildings/arrow_tower", "C", "5 blocks for an arrow tower, every Reinforce price halved into blocks. Turns a wooden building to stone, double health. Moves from level 2 to level 3."),
        ("Forge", "Buildings/forge", "C", "8 blocks (today 15 stone)."),
        ("Flame tower", "Buildings/flame_tower", "C", "3 blocks and 5 iron (today 5 stone and 5 iron)."),
        ("Barracks", "Buildings/barracks", "C", "15 planks and 10 blocks (today 30 wood and 20 stone). Same raw worth."),
        ("Fast belt", FAST, "S", "1 plank a tile. Carries 240 items a minute, double today's belt. Needs the sim: today every belt moves at one speed."),
    ]),
    ("Iron pays for", [
        ("Kiln", "Buildings/kiln", "C", "10 blocks and 5 iron (today 20 stone and 5 iron)."),
        ("Frost tower", "Buildings/frost_tower", "C", "3 blocks and 5 lapis (today 5 stone and 5 lapis)."),
        ("Lightning tower", "Buildings/tesla_tower", "C", "3 blocks, 5 iron and 5 copper (today 8 stone and 5 copper). Iron is added, as you asked."),
    ]),
    ("Crystal pays for", [
        ("Pot maker", "Buildings/pot_maker", "C", "5 planks and 10 blocks (today 10 wood and 20 stone). No crystal: it is the level's refiner."),
        ("Light tower", "Buildings/holy_tower", "C", "4 blocks, 5 silver and 3 frost crystals (today 8 stone and 5 silver). Crystal is added, so level 4's item has a job at level 5."),
        ("Outpost", "Buildings/outpost", "C", "15 planks and 10 blocks (today 30 wood and 20 stone). Same raw worth."),
    ]),
]
AMMO = [
    [("1 wood", "Items/wood", "Arrow tower", "T", "Today. 1 wood is 10 shots of 4 damage.")],
    [("3 wood + 1 stone", "Items/stone_arrow", "Stone arrow", "T", "Decided, today. Combiner, 2 seconds. 30 shots of 16 damage. Four times the damage, three times the shots.")],
    [("1 wood + 1 iron", "Items/iron_arrow", "2 iron arrows", "T", "Today. Combiner, 2 seconds. 14 damage, goes through targets. Today only 1 shot an item: the balance page shows one line feeds 0.17 of a tower."),
     ("1 wood + 1 coal", "Items/fire_arrow", "Fire arrow", "T", "Today. Combiner, 1 second. Burns. Today only 1 shot an item: one line feeds 0.08 of a tower.")],
    [("lapis or crystal", "Items/frost_crystal", "Frost tower", "T", "Today. Lapis slows, crystal freezes."),
     ("copper", "Items/copper", "Lightning tower", "T", "Today. Copper chains to 3 targets.")],
    [("silver", "Items/silver", "Light tower", "T", "Today. Silver is the only thing it eats."),
     ("fire or ice pot", "Items/fire_pot", "Catapult", "T", "Today. Pots from the pot maker.")],
]
BILLS = [
    ("30 wood", "30 wood", "No change: the first minute stays simple."),
    ("100 wood, 30 stone", "50 planks, 15 blocks", "Same raw: 100 wood and 30 stone."),
    ("300 wood, 100 stone, 30 iron", "150 planks, 50 blocks, 30 iron", "Same raw: 300 wood and 100 stone, plus 30 coal now that iron eats coal."),
    ("1000 wood, 300 stone, 100 iron, 30 crystal", "500 planks, 150 blocks, 100 iron, 30 crystal", "Same raw: 1000 wood and 300 stone, plus 100 coal."),
]
LOAD = [(7, 9, "Plus sawmill and plank."), (8, 10, "Plus mason, block and plank wall. Minus Reinforce, which moves to level 3."),
        (5, 6, "Plus Reinforce and fast belt. Minus the fletcher."), (6, 6, "No change."), (4, 4, "No change.")]
CARDS = [
    ("What should planks replace?", ["Level 2 up", "All wood", "Nothing"], "Wood stays for level 1, planks pay from level 2.",
     "What it is: which prices move to planks. Level 2 up (my pick): everything new from level 2 costs planks, and level 1 and the tutorial stay as they are. All wood: even the first tower needs a sawmill, which breaks the first minute. Nothing: planks only buy new things, so the old list never feels the change."),
    ("Does raw wood still build after level 2?", ["Yes", "No"], "Camp, mine, belt, arrow tower, wooden wall stay wood.",
     "What it is: a safety net. Yes (my pick): a player who loses their sawmill at night can still rebuild everything needed to recover. No: cleaner rule, but one burnt sawmill can end a run with no way back."),
    ("Exactly one refiner per level?", ["Yes", "No"], "Sawmill, mason, forge, kiln, pot maker. Levels 3 to 5 already fit.",
     "What it is: a rule for adding things later. Yes (my pick): easy to learn, and the sawmill sits at level 1 where planks start. The cost: new things at level 1 go from 7 to 9. No: move the sawmill and mason later, and levels 1 and 2 stay lighter but level 3 takes three refiners at once."),
    ("Should the combiner make ammo only?", ["Yes", "No"], "Refiners make materials, the combiner makes arrows. The fletcher goes.",
     "What it is: today the combiner holds every recipe, so from level 2 it can replace all the refiners, and the refiner rule means nothing. Yes (my pick): it keeps stone, iron and fire arrows, and loses forge, kiln and pot recipes. The fletcher then has no job and is removed, one building fewer. No: keep the all in one box, and the refiners are only a cheaper option."),
    ("Should core bills ask for refined items?", ["Yes", "No"], "Same raw total, but the sawmill and mason become a must.",
     "What it is: the bills to reach levels 3, 4 and 5. Yes (my pick): 100 wood becomes 50 planks, same wood, so nobody can skip the chain and the balance page numbers hold. No: bills stay raw, and a player can ignore refiners and still reach level 5."),
]
Y_RAW, Y_REFINER, Y_REFINED, Y_BOX = 56, 164, 234, 338
H_NODE, H_REF, GAP, H_LINE = 38, 44, 42, 31
H_BOARD = Y_BOX + 28 + 6 * H_LINE + 8


def pic(p):
    return icon(p) if not p.startswith("<") else p


def place(c, y, inner, h=H_NODE):
    return f'<div class="slot" style="left:{c * 20}%;top:{y}px;height:{h}px">{inner}</div>'


def report_crossings(lines):
    """Prints any straight run that goes over a box it does not start or end on."""
    boxes = []
    for c in range(5):
        l, r = c * 200 + 4, c * 200 + 196
        boxes += [(RAW[c][k][0], l, Y_RAW + k * GAP, r, Y_RAW + k * GAP + H_NODE) for k in range(len(RAW[c]))]
        boxes.append((REFINER[c][0], l, Y_REFINER, r, Y_REFINER + H_REF))
        boxes += [(REFINED[c][k][0], l, Y_REFINED + k * GAP, r, Y_REFINED + k * GAP + H_NODE) for k in range(len(REFINED[c]))]
        boxes.append((PAYS[c][0], l, Y_BOX, r, H_BOARD))
    hits = 0
    for points in lines:
        for (x1, y1), (x2, y2) in zip(points, points[1:]):
            lo_x, hi_x, lo_y, hi_y = min(x1, x2), max(x1, x2), min(y1, y2), max(y1, y2)
            for name, l, t, r, b in boxes:
                if lo_x < r and hi_x > l and lo_y < b and hi_y > t:
                    hits += 1
                    print("CROSSES", name, (x1, y1), (x2, y2))
    print("crossings", hits, "of", len(lines), "lines")


def board():
    out = []
    for i, (lv, name, bg, fg) in enumerate(LEVELS):
        out.append(f'<div class="slot hd" style="left:{i * 20}%;top:0;height:34px;background:{bg};color:{fg}"><b>{lv}</b><span>{name}</span></div>')
    for y, t in ((Y_RAW - 16, "From the ground"), (Y_REFINER - 16, "Refiner"), (Y_REFINED - 16, "Refined"), (Y_BOX - 16, "What it pays for")):
        out.append(f'<div class="rl" style="top:{y}px">{t}</div>')
    for c in range(5):
        right = c >= 3
        for k, (l, p, s, t) in enumerate(RAW[c]):
            out.append(place(c, Y_RAW + k * GAP, node(l, pic(p), s, t, right)))
        l, p, s, t = REFINER[c]
        out.append(place(c, Y_REFINER, node(l, pic(p), s, t, right), H_REF))
        for k, (l, p, s, t) in enumerate(REFINED[c]):
            out.append(place(c, Y_REFINED + k * GAP, node(l, pic(p), s, t, right)))
        title, rows = PAYS[c]
        lines = "".join(node(l, pic(p), s, t, right, "ln") for l, p, s, t in rows)
        out.append(f'<div class="slot box" style="left:{c * 20}%;top:{Y_BOX}px;border-color:{LEVELS[c][2]}"><div class="bt">{title}</div>{lines}</div>')
    e = []
    drawn = []

    def elbow(points, cls="e"):
        """Straight runs only, so a line goes round a box and never over one."""
        drawn.append(points)
        d = f"M{points[0][0]} {points[0][1]}" + "".join(f" L{x} {y}" for x, y in points[1:])
        e.append(f'<path class="{cls}" d="{d}"/>')

    bottom = Y_RAW + H_NODE
    lane, lane2, pay_lane = Y_REFINER - 14, Y_REFINER - 21, Y_BOX - 12
    for c in (0, 1):
        x = 100 + c * 200
        elbow([(x, bottom), (x, Y_REFINER)])
    elbow([(500, bottom + GAP), (500, Y_REFINER)])                                  # coal into the forge
    elbow([(404, Y_RAW + H_NODE / 2), (400, Y_RAW + H_NODE / 2), (400, lane), (460, lane), (460, Y_REFINER)])  # iron ore, round the coal
    elbow([(700, bottom + GAP), (700, Y_REFINER)])                                  # lapis into the kiln
    for c in range(5):
        x = 100 + c * 200
        elbow([(x, Y_REFINER + H_REF), (x, Y_REFINED)])
    # What each refined item pays for: down out of it, along under the row, into the next level's box.
    for c in range(4):
        x = 100 + c * 200
        elbow([(x + 50, Y_REFINED + H_NODE), (x + 50, pay_lane), (x + 150, pay_lane), (x + 150, Y_BOX)], "e pay")
    # Shared inputs, dashed: coal into the kiln and the pot maker, lapis into the pot maker.
    elbow([(580, bottom + GAP), (580, lane), (840, lane), (840, Y_REFINER)], "s")
    elbow([(640, lane), (640, Y_REFINER)], "s")
    elbow([(780, bottom + GAP), (780, lane2), (860, lane2), (860, Y_REFINER)], "s")
    report_crossings(drawn)
    svg = f'<svg class="edges" viewBox="0 0 1000 {H_BOARD}" preserveAspectRatio="none" aria-hidden="true">{"".join(e)}</svg>'
    return f'<div class="board" style="height:{H_BOARD}px">{svg}{"".join(out)}</div>'


def strip_cell(i, rows, lines):
    bg, fg = LEVELS[i][2], LEVELS[i][3]
    return f'<div class="cell" style="border-color:{bg}"><div class="ch" style="background:{bg};color:{fg}">Level {i + 1}</div>{lines}</div>'


def ammo():
    cells = []
    for i, rows in enumerate(AMMO):
        lines = "".join(
            f'<span class="tip am{" right" if i >= 3 else ""}" tabindex="0"><span class="lab">{html.escape(a)}</span><span class="to"><span class="pic">{pic(p)}</span><b>{html.escape(l)}</b></span><span class="pop">{html.escape(t)}</span></span>'
            for a, p, l, s, t in rows)
        cells.append(strip_cell(i, rows, lines))
    return '<div class="strip">' + "".join(cells) + "</div>"


def bills():
    cells = []
    for i, (old, new, why) in enumerate(BILLS):
        r = " right" if i >= 3 else ""
        lines = f'<span class="tip am{r}" tabindex="0"><span class="lab">{html.escape(old)}</span><b class="gold">{html.escape(new)}</b><span class="pop">{html.escape(why)}</span></span>'
        cells.append(strip_cell(i, None, lines).replace(f"Level {i + 1}<", f"To level {i + 2}<"))
    return '<div class="strip four">' + "".join(cells) + "</div>"


def load():
    cols = []
    for i, (a, b, why) in enumerate(LOAD):
        bg = LEVELS[i][2]
        r = " right" if i >= 3 else ""
        cols.append(f'<span class="tip col{r}" tabindex="0"><span class="pair"><i class="bar old" style="height:{a * 6}px"></i><i class="bar" style="height:{b * 6}px;background:{bg}"></i></span><span class="bn">{a} to {b}</span><span class="pop">Level {i + 1}: {a} new things today, {b} with this plan. {html.escape(why)}</span></span>')
    return '<div class="chart">' + "".join(cols) + "</div>"


def cards():
    out = []
    for i, (q, opts, line, tip) in enumerate(CARDS):
        pills = "".join(f'<span class="pill{" on" if k == 0 else ""}">{html.escape(o)}</span>' for k, o in enumerate(opts))
        out.append(f'<span class="tip q" tabindex="0"><span class="qn">{i + 1}</span><b class="qt">{html.escape(q)}</b><span class="pills">{pills}</span><span class="ql">{html.escape(line)}</span><span class="pop">{html.escape(tip)}</span></span>')
    return '<div class="cards">' + "".join(out) + "</div>"


CSS = """
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1180px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:30px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:270px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.right > .pop { left:auto; right:0; }
.key { display:flex; flex-wrap:wrap; gap:6px; margin:6px 0 10px; } .key .tip { padding:3px 12px; border-radius:6px; font-size:13px; }
.board { position:relative; }
.edges { position:absolute; left:0; top:0; width:100%; height:100%; }
.edges path { fill:none; stroke:#7d8794; stroke-width:2; vector-effect:non-scaling-stroke; }
.edges path.pay { stroke:#d9a441; } .edges path.s { stroke-dasharray:5 4; stroke:#8f6fc9; }
.slot { position:absolute; width:20%; box-sizing:border-box; padding:0 4px; display:flex; align-items:stretch; }
.slot .n { width:100%; }
.hd { align-items:center; gap:6px; font-size:14px; border-radius:6px; background-clip:content-box; padding:0 12px; }
.hd span { white-space:nowrap; overflow:hidden; text-overflow:ellipsis; } .rl { position:absolute; left:4px; background:#14171c; padding-right:4px; font-size:11px; font-weight:700; color:#8b939d; text-transform:uppercase; letter-spacing:.04em; }
.n, .ln { gap:6px; box-sizing:border-box; border-radius:7px; padding:3px 7px; font-size:14px; font-weight:600; border:2px solid transparent; }
.ln { display:flex; width:100%; height:27px; margin-bottom:4px; font-size:13px; }
.pic { flex:none; width:24px; height:24px; display:block; } .pic img, .pic svg { width:100%; height:100%; display:block; } .ln .pic { width:20px; height:20px; }
.tx { min-width:0; line-height:1.1; }
.T { background:#262c34; color:#e6e8eb; } .N { background:#1f9d4d; color:#fff; } .C { background:#1d3f5e; color:#d7e8f7; border-color:#4b8fc9; } .S { background:#d08e12; color:#14171c; }
.slot.box { display:block; background:#1c2128; border:2px solid; background-clip:padding-box; border-radius:9px; padding:4px; width:calc(20% - 8px); margin-left:4px; }
.bt { font-size:12px; font-weight:700; color:#aab2bc; margin:0 0 4px 3px; }
.strip { display:grid; grid-template-columns:repeat(5,1fr); gap:8px; } .strip.four { grid-template-columns:repeat(4,1fr); }
.cell { background:#1c2128; border:2px solid; border-radius:9px; padding-bottom:6px; min-width:0; } .ch { font-size:12px; font-weight:700; padding:2px 8px; border-radius:6px 6px 0 0; }
.am { display:flex; flex-direction:column; align-items:flex-start; width:100%; box-sizing:border-box; padding:5px 8px 0; font-size:14px; }
.lab { color:#aab2bc; font-size:13px; } .to { display:flex; align-items:center; gap:6px; } .gold { color:#ecc166; font-size:14px; }
.chart { display:flex; align-items:flex-end; gap:8px; background:#1c2128; border-radius:10px; padding:10px 14px 6px; height:96px; }
.col { flex-direction:column; justify-content:flex-end; flex:1; height:100%; } .pair { display:flex; gap:3px; align-items:flex-end; width:100%; justify-content:center; } .bar { display:block; width:34%; border-radius:4px 4px 0 0; } .bar.old { background:#4a525d; } .bn { font-size:12px; color:#aab2bc; }
.col .pop { top:auto; bottom:calc(100% + 6px); width:200px; }
.cards { display:grid; grid-template-columns:repeat(3,1fr); gap:12px; }
.q { display:block; background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:11px 13px; }
.qn { display:inline-block; background:#d9a441; color:#14171c; font-weight:800; width:24px; height:24px; line-height:24px; text-align:center; border-radius:50%; margin-right:7px; }
.qt { font-size:17px; } .pills { display:flex; flex-wrap:wrap; gap:6px; margin:8px 0 5px; } .pill { padding:2px 14px; border-radius:12px; background:#2d343d; color:#8b939d; font-weight:700; } .pill.on { background:#2fa35a; color:#fff; }
.ql { display:block; font-size:14px; color:#cfd3d8; }
details { background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; } summary { cursor:pointer; font-weight:700; } pre { font-size:12px; white-space:pre-wrap; word-break:break-word; color:#cfd3d8; }
@media (max-width:1000px) {
  .pop, .right > .pop, .col .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
  .strip, .strip.four, .cards { grid-template-columns:1fr; }
}
@media (max-width:640px) {
  .hd { padding:0 6px; font-size:11px; } .hd span { display:none; } .slot { padding:0 2px; } .n, .ln { padding:2px 3px; font-size:10px; gap:3px; } .ln { height:27px; font-size:10px; }
  .pic { width:15px; height:15px; } .ln .pic { display:none; } .bt { font-size:9px; } .slot.box { width:calc(20% - 4px); margin-left:2px; padding:2px; }
}
"""

KEY = [("T", "Today", "Already in the game, works the same."), ("N", "New", "A new item or building. Content rows, plus an icon and a model."),
       ("C", "Changed", "In the game, with a new price or recipe."), ("S", "Needs sim", "Needs new code in the sim, not only content.")]


def page():
    key = "".join(f'<span class="tip {c}" tabindex="0">{t}<span class="pop">{html.escape(w)}</span></span>' for c, t, w in KEY)
    return f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Economy Plan</title><style>{CSS}</style></head><body><main>
<h1>Economy plan</h1>
<p class="sub">In the content since 6 November, except the fast belt. Not played yet. Each level's refined item pays for the next level. Hover or tap anything.</p>
<div class="key">{key}</div>
{board()}
<h3>Ammo</h3>
{ammo()}
<h3>Core bills: today, then the plan</h3>
{bills()}
<h3>New things per level: grey today, colour the plan</h3>
{load()}
<h3>Questions for Yassine</h3>
{cards()}

</main></body></html>
"""


with open(OUT, "w") as f:
    f.write(page())
print("wrote", OUT, os.path.getsize(OUT))
