#!/usr/bin/env python3
"""Barracks with a night garrison (card FTT-303, his idea of 26 Nov): the proposal page.

Today's numbers are read from the content rows (towers, monsters, the lumber camp, the hero, the abbey's nights); nothing of today's
game is typed here. The proposed numbers live once, in PROPOSAL below. The script prints one static page and the proposal as a file:

  python3 -I docs/design/barracks_garrison.py
  -> docs/design/barracks-garrison/index.html
  -> docs/design/barracks-garrison/proposal.json   (what the content card copies into the rows)

Nothing the game reads. A proposal only: no rules run has played these numbers yet.
"""
import base64
import json
import os
import subprocess
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
CONTENT = os.path.join(REPO, "content")
ICONS = os.path.join(REPO, "unity/Assets/Hollowtide/UI/Resources/Icons")
OUT = os.path.join(HERE, "barracks-garrison")

# ---------------------------------------------------------------- the proposal (the only typed numbers)
PROPOSAL = {
    "barracks": {
        "level": 2, "tiles": 3, "cost": {"wood": 90, "plank": 10}, "hp": 400, "hopperMax": 20,
        "maxByLevel": [0, 2, 3],
        "alertTiles": 14, "leashTiles": 18, "strollTiles": 4, "warriorsPerMonster": 3,
        "tiers": [
            {"name": "Plank", "price": {"wood": 15, "plank": 10}, "rateScale": 1.15, "hpScale": 1.25},
            {"name": "Stone", "material": "stone", "price": {"block": 8}, "rateScale": 1.3, "hpScale": 1.6},
            {"name": "Iron", "material": "iron", "price": {"iron": 12}, "rateScale": 1.5, "hpScale": 2.0},
        ],
        "garrison": [
            {"unit": "warrior", "max": 10, "fromLevel": 2, "in": {"wood": 10}, "seconds": 10},
            {"unit": "archer", "max": 10, "fromLevel": 2, "in": {"wood": 15}, "seconds": 15},
            {"unit": "pyromancer", "max": 5, "fromLevel": 3, "in": {"coal": 10}, "seconds": 25},
        ],
        "ironArms": {"unit": "knight", "instead": "warrior", "extra": {"iron": 2}},
        "wanted": "the player sets a count per kind, 0 to its max; a new barracks asks for the max of every kind",
        "fed": {"item": "fish", "windowSeconds": 60, "soldiersPerItem": 1,
                "rule": "the fish that came into this barracks in the last windowSeconds (by belt or from the hero's hands) is how many of its soldiers come out and fight; the others wait inside, kept, and come out again when fish comes; it takes a fish only while that count is under what the player asked for; fish is never the price of making a soldier"},
    },
    "fish": {
        "item": {"fish": {"level": 2, "raw": True, "name": "fish", "plural": "fish"}},
        "node": {"pond": {"item": "fish", "secondsPerItem": 6.0}},
        "hero": {"fishSecondsPerItem": 1.0},
        "building": {"fishery": {"displayName": "Fishing machine", "kind": "extractor", "nodeKinds": ["pond"], "level": 2, "tiles": 2, "hp": 400,
                                 "cost": {"wood": 120, "plank": 20}, "secondsPerItem": 6.0, "perPond": 4,
                                 "tiers": [{"name": "Plank", "price": {"wood": 15, "plank": 10}, "rateScale": 1.15, "hpScale": 1.25},
                                           {"name": "Stone", "material": "stone", "price": {"block": 8}, "rateScale": 1.3, "hpScale": 1.6},
                                           {"name": "Iron", "material": "iron", "price": {"iron": 12}, "rateScale": 1.5, "hpScale": 2.0}]}},
        "map": {"abbey": {"ponds": 1}},
    },
    "units": {
        "warrior": {"displayName": "Warrior", "hp": 120, "speed": 6, "range": 1.5, "damage": 4, "damageKind": "physical",
                    "attacksPerSecond": 1.0, "hitsAir": False, "blocks": False, "look": "the old hero body (Characters/Barbarian) with his axe"},
        "knight": {"displayName": "Knight", "hp": 200, "armor": 3, "speed": 6, "range": 1.5, "damage": 4, "damageKind": "physical",
                   "attacksPerSecond": 1.0, "hitsAir": False, "blocks": False},
        "archer": {"displayName": "Archer", "hp": 60, "speed": 6, "range": 8, "damage": 4, "damageKind": "pierce",
                   "attacksPerSecond": 0.8, "hitsAir": True, "vs": {"flyer": 1.5}},
        "pyromancer": {"displayName": "Mage", "hp": 60, "speed": 6, "range": 4, "damage": 2, "damageKind": "fire",
                       "attacksPerSecond": 1.0, "hitsAir": False, "burnDamagePerSecond": 2, "burnSeconds": 3.0, "coneDegrees": 60},
    },
}
# Guesses, said as guesses on the page: the share of the fight a soldier really spends hitting, and how many monsters stand in a mage's flame.
HITTING_SHARE = {"warrior": 0.5, "archer": 0.7, "pyromancer": 0.5}
IN_THE_FLAME = 2
COLOUR = {"fish": "#5fb8d9", "warrior": "#e0703a", "archer": "#4fae6a", "pyromancer": "#b06fd8", "tower": "#4b8fc9", "monster": "#e6e0cc", "wood": "#b98654", "knight": "#9fb4c8"}
NAME = {"warrior": "Warrior", "archer": "Archer", "pyromancer": "Mage"}


def rows(name):
    with open(os.path.join(CONTENT, name)) as f:
        return json.load(f)


def n(x):
    """A number as he reads it: 12, 3.5, 0.87."""
    return f"{x:.2f}".rstrip("0").rstrip(".") if abs(x - round(x)) > 0.004 else str(int(round(x)))


def price(cost):
    words = {"wood": "wood", "plank": "planks", "block": "stone blocks", "iron": "iron", "coal": "coal", "fish": "fish"}
    return " + ".join(f"{v} {words.get(k, k)}" for k, v in cost.items())


def tip(shown, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{shown}<span class="pop">{pop}</span></span>'


def chip(shown, pop, cls=""):
    return tip(f'<b class="chip">{shown}</b>', pop, cls)


def icon(path, size=64):
    """A project icon shrunk and written into the page as text, so the page stays one file."""
    with tempfile.TemporaryDirectory() as d:
        small = os.path.join(d, "i.png")
        subprocess.run(["sips", "-Z", str(size), path, "--out", small], capture_output=True, check=True)
        with open(small, "rb") as f:
            return "data:image/png;base64," + base64.b64encode(f.read()).decode()


# ---------------------------------------------------------------- today's game, from the rows
B, E, HERO, LIM = rows("buildings.json"), rows("enemies.json"), rows("hero.json"), rows("limits.json")
ABBEY = rows("maps/abbey.json")
TOWER = B["arrow_tower"]
T_FEED = TOWER["feeds"]["wood"]
T_DPS = T_FEED["damage"] * T_FEED["shotsPerSecond"]
T_WOOD = TOWER["cost"]["wood"]
T_EATS = T_FEED["shotsPerSecond"] / T_FEED["shotsPerItem"]
STONE_STEP = next(t for t in TOWER["tiers"] if t["name"] == "Stone")
T_STONE_DPS = TOWER["feeds"]["stone_arrow"]["damage"] * STONE_STEP["damageScale"] * TOWER["feeds"]["stone_arrow"]["shotsPerSecond"] * STONE_STEP["rateScale"]
WOOD_A_SECOND = 1.0 / B["lumber_camp"]["secondsPerItem"]
AXE_DPS = HERO["swordDamage"] * HERO["swordHitsPerSecond"]
LEAST = LIM["armorLeavesAtLeast"]
P_B, P_U = PROPOSAL["barracks"], PROPOSAL["units"]
FISHERY = PROPOSAL["fish"]["building"]["fishery"]
FISH_A_MINUTE = 60.0 / FISHERY["secondsPerItem"]          # one plain fishing machine
FED = P_B["fed"]["soldiersPerItem"] * 60.0 / P_B["fed"]["windowSeconds"]   # soldiers one fish a minute keeps
MOST_ARMY = sum(g["max"] for g in P_B["garrison"]) * P_B["maxByLevel"][-1]
PLANK_WOOD = B["sawmill"]["recipes"][0]["in"]["wood"] / B["sawmill"]["recipes"][0]["out"]["plank"]   # wood that one plank costs
T_STONE_WOOD = T_WOOD + sum(t["price"].get("wood", 0) + t["price"].get("plank", 0) * PLANK_WOOD for t in TOWER["tiers"][:TOWER["tiers"].index(STONE_STEP) + 1])
# His base at day 9 of his 25 Nov wood run (docs/briefs/STATE-balance.md, "Wood run"): the one typed fact about today's game.
HIS_BASE = {"arrow_tower": 29, "volley_tower": 19, "ballista_mast": 15}
HIS_DPS = sum(c * B[k]["feeds"]["wood"]["damage"] * B[k]["feeds"]["wood"]["shotsPerSecond"] for k, c in HIS_BASE.items())


def after_armour(damage, monster):
    return max(LEAST, damage - E[monster].get("armor", 0))


def paper_dps(kind):
    """What one soldier takes off a second while it is hitting."""
    u = P_U[kind]
    if kind == "pyromancer":
        return (u["damage"] * u["attacksPerSecond"] + u["burnDamagePerSecond"]) * IN_THE_FLAME
    return u["damage"] * u["attacksPerSecond"]


def garrison_rows(level):
    return [g for g in P_B["garrison"] if g["fromLevel"] <= level]


def house(level):
    """One barracks at this fire level, full: wood for the soldiers, paper damage a second, the same with the hitting share."""
    wood = sum(g["max"] * g["in"].get("wood", 0) for g in garrison_rows(level))
    paper = sum(g["max"] * paper_dps(g["unit"]) for g in garrison_rows(level))
    real = sum(g["max"] * paper_dps(g["unit"]) * HITTING_SHARE[g["unit"]] for g in garrison_rows(level))
    return wood, paper, real


def fisheries_for(level):
    """Plain fishing machines one full barracks of this level needs, and their price in wood (planks counted as wood)."""
    mouths = sum(g["max"] for g in garrison_rows(level))
    count = -(-mouths // int(FISH_A_MINUTE * FED))
    return count, count * (FISHERY["cost"]["wood"] + FISHERY["cost"]["plank"] * PLANK_WOOD)


def night_life(night):
    return sum(r["count"] * E[r["enemy"]]["hp"] for rows_ in night["byRift"].values() for r in rows_)


# ---------------------------------------------------------------- drawings
def scene(kind):
    """The same spot three times: by day, at dusk, at night."""
    sky = {"day": "#24402a", "dusk": "#4a3524", "night": "#141c33"}[kind]
    out = [f'<svg viewBox="0 0 300 200" class="map" role="img" aria-label="{kind}"><rect width="300" height="200" fill="{sky}" rx="8"/>']
    bx, by = 96, 104
    if kind == "night":
        out.append(f'<circle cx="{bx}" cy="{by}" r="92" fill="#22305a" stroke="#f0c040" stroke-width="2" stroke-dasharray="6 5"/>')
        out.append(f'<text x="{bx - 40}" y="36" fill="#f0c040" font-size="11" font-weight="700">the ring: {P_B["alertTiles"]} tiles</text>')
    # the belt bringing wood, then the barracks
    out.append(f'<rect x="0" y="{by - 5}" width="{bx - 22}" height="10" fill="#3a3f47"/>')
    out += [f'<rect x="{x}" y="{by - 3}" width="9" height="6" rx="2" fill="{COLOUR["wood"]}"/>' for x in (8, 30, 52)]
    out.append(f'<rect x="{bx - 22}" y="{by - 22}" width="44" height="44" rx="4" fill="#7a5632" stroke="#c9a15f" stroke-width="2"/>')
    out.append(f'<polygon points="{bx - 22},{by - 22} {bx},{by - 8} {bx + 22},{by - 22}" fill="#8f6a40"/>')
    out.append(f'<rect x="{bx - 7}" y="{by + 14}" width="14" height="8" fill="#2a1c10"/>')
    spots = [(-30, 36), (-14, 44), (4, 40), (22, 46), (36, 30), (-40, 14), (44, 8), (-24, 58), (12, 60), (30, 62)]
    if kind == "day":
        out.append('<circle cx="262" cy="34" r="16" fill="#f4d35e"/>')
        for i in range(10):
            lit = COLOUR["warrior"] if i < 7 else "#3b3f46"
            out.append(f'<circle cx="{bx - 36 + i * 8}" cy="{by - 36}" r="3.4" fill="{lit}" stroke="#14171c"/>')
        out.append(f'<text x="{bx + 52}" y="{by - 32}" fill="#fff" font-size="15" font-weight="800">7 / 10</text>')
        out.append(f'<text x="{bx + 52}" y="{by - 16}" fill="#cfd3d8" font-size="11">inside, resting</text>')
        out.append(f'<text x="6" y="{by + 22}" fill="#cfd3d8" font-size="11">wood in</text>')
    if kind == "dusk":
        out.append('<circle cx="262" cy="52" r="16" fill="#e8843c"/>')
        for i, (dx, dy) in enumerate(spots):
            out.append(f'<circle cx="{bx + dx}" cy="{by + dy}" r="5" fill="{COLOUR["warrior"]}" stroke="#14171c"/>')
            if i % 3 == 0:
                out.append(f'<path d="M{bx + dx + 6},{by + dy} q8,-8 14,0" fill="none" stroke="#f4e3c0" stroke-width="1.5" stroke-dasharray="3 3"/>')
        out.append(f'<text x="{bx + 60}" y="{by + 70}" fill="#f4e3c0" font-size="11">out, strolling by the door</text>')
    if kind == "night":
        out.append('<circle cx="264" cy="30" r="13" fill="#dfe6f5"/>')
        monsters = [(160, 84), (172, 112), (150, 132)]
        for mx, my in monsters:
            out.append(f'<circle cx="{mx}" cy="{my}" r="5.5" fill="{COLOUR["monster"]}" stroke="#14171c"/>')
        out.append(f'<circle cx="262" cy="150" r="5.5" fill="{COLOUR["monster"]}" opacity="0.45"/>')
        out.append('<text x="290" y="172" fill="#9aa3ad" font-size="10" text-anchor="end">outside the ring: left alone</text>')
        runners = [(118, 92, 0), (124, 100, 0), (126, 108, 1), (122, 118, 1), (116, 126, 2), (110, 134, 2)]
        for sx, sy, m in runners:
            mx, my = monsters[m]
            out.append(f'<line x1="{sx}" y1="{sy}" x2="{mx - 7}" y2="{my}" stroke="{COLOUR["warrior"]}" stroke-width="1.5"/>')
            out.append(f'<circle cx="{sx}" cy="{sy}" r="5" fill="{COLOUR["warrior"]}" stroke="#14171c"/>')
        out.append('<text x="290" y="192" fill="#f4e3c0" font-size="10" text-anchor="end">each takes the monster nearest the barracks</text>')
    out.append("</svg>")
    return "".join(out)


def hall():
    """The look, as a flat sketch: the wall counts who is inside."""
    o = ['<svg viewBox="0 0 420 210" class="map" role="img" aria-label="The barracks, front"><rect width="420" height="210" fill="#1b2a1e" rx="8"/>']
    o.append('<rect x="0" y="176" width="420" height="34" fill="#22361f"/>')
    o.append('<polygon points="60,84 210,26 360,84" fill="#6b4526" stroke="#c9a15f" stroke-width="2"/>')
    o.append('<rect x="76" y="84" width="268" height="94" fill="#8a6238" stroke="#c9a15f" stroke-width="2"/>')
    for x in range(92, 344, 18):
        o.append(f'<line x1="{x}" y1="84" x2="{x}" y2="178" stroke="#6f4d2a" stroke-width="1"/>')
    o.append('<rect x="180" y="118" width="60" height="60" rx="4" fill="#3a2614" stroke="#d4af37" stroke-width="2"/><line x1="210" y1="118" x2="210" y2="178" stroke="#d4af37" stroke-width="2"/>')
    for cx in (166, 254):   # the brass wheels that open the door
        o.append(f'<circle cx="{cx}" cy="148" r="11" fill="none" stroke="#d4af37" stroke-width="3"/><circle cx="{cx}" cy="148" r="3" fill="#d4af37"/>')
        o += [f'<line x1="{cx}" y1="148" x2="{cx + dx}" y2="{148 + dy}" stroke="#d4af37" stroke-width="2"/>' for dx, dy in ((9, 0), (-9, 0), (0, 9), (0, -9))]
    for i in range(10):     # warriors: shields
        o.append(f'<circle cx="{92 + i * 26}" cy="100" r="8" fill="{COLOUR["warrior"] if i < 7 else "#4a3a2a"}" stroke="#2a1c10" stroke-width="2"/>')
    for i in range(5):      # archers: bows, left of the door; mages: lanterns under the roof
        o.append(f'<path d="M{96 + i * 15},128 q8,14 0,28" fill="none" stroke="{COLOUR["archer"] if i < 4 else "#4a3a2a"}" stroke-width="3"/>')
        o.append(f'<path d="M{270 + i * 15},128 q8,14 0,28" fill="none" stroke="{COLOUR["archer"] if i < 3 else "#4a3a2a"}" stroke-width="3"/>')
        o.append(f'<rect x="{166 + i * 20}" y="56" width="8" height="12" rx="2" fill="{COLOUR["pyromancer"] if i < 2 else "#4a3a2a"}" stroke="#2a1c10"/>')
    o.append('<line x1="210" y1="26" x2="210" y2="6" stroke="#c9a15f" stroke-width="3"/><polygon points="210,6 236,13 210,20" fill="#c0392b"/>')
    o.append('<path d="M372,96 q-10,16 0,22 q10,-6 0,-22" fill="#d4af37"/><line x1="344" y1="92" x2="376" y2="92" stroke="#c9a15f" stroke-width="3"/>')
    o.append('<text x="210" y="198" fill="#cfd3d8" font-size="11" text-anchor="middle">a lit shield, bow or lantern is a soldier inside</text>')
    o.append("</svg>")
    return "".join(o)


def card_mock():
    """The barracks card as a flat sketch: the fish it gets, a number to set for each kind, and what must still come."""
    want, here = {"warrior": 10, "archer": 4, "pyromancer": 0}, {"warrior": 7, "archer": 4, "pyromancer": 0}
    cost = {g["unit"]: g["in"] for g in P_B["garrison"]}
    o = ['<svg viewBox="0 0 420 182" class="map" role="img" aria-label="The barracks card"><rect width="420" height="182" fill="#232a33" rx="8"/>']
    o.append(f'<rect x="14" y="10" width="392" height="26" rx="6" fill="#14171c"/><ellipse cx="30" cy="23" rx="9" ry="5" fill="{COLOUR["fish"]}"/><polygon points="38,23 45,18 45,28" fill="{COLOUR["fish"]}"/>')
    o.append('<text x="54" y="28" fill="#9fdcf2" font-size="14" font-weight="700">14 fish a minute: 14 soldiers can fight</text>')
    for i, kind in enumerate(("warrior", "archer", "pyromancer")):
        y = 58 + i * 32
        o.append(f'<circle cx="24" cy="{y}" r="9" fill="{COLOUR[kind]}"/><text x="42" y="{y + 5}" fill="#e6e8eb" font-size="14" font-weight="700">{NAME[kind]}s</text>')
        o.append(f'<rect x="150" y="{y - 12}" width="24" height="24" rx="5" fill="#39414c"/><text x="162" y="{y + 6}" fill="#fff" font-size="18" text-anchor="middle">-</text>')
        o.append(f'<text x="196" y="{y + 6}" fill="#fff" font-size="17" font-weight="800" text-anchor="middle">{want[kind]}</text>')
        o.append(f'<rect x="218" y="{y - 12}" width="24" height="24" rx="5" fill="#39414c"/><text x="230" y="{y + 6}" fill="#fff" font-size="18" text-anchor="middle">+</text>')
        missing = want[kind] - here[kind]
        o.append(f'<text x="262" y="{y + 5}" fill="{"#f0c040" if missing else "#8fd3a4"}" font-size="13">{here[kind]} here' + (f', {missing} to come' if missing else '') + '</text>')
    wood = sum((want[k] - here[k]) * cost[k].get("wood", 0) for k in want)
    o.append(f'<rect x="14" y="148" width="392" height="26" rx="6" fill="#14171c"/><rect x="24" y="156" width="14" height="10" rx="2" fill="{COLOUR["wood"]}"/>')
    o.append(f'<text x="46" y="166" fill="#f0c040" font-size="14" font-weight="700">{wood} wood still to come, then it is full</text>')
    o.append("</svg>")
    return "".join(o)


def fish_scene():
    """The pond, its fishing machine, the belt of fish, the barracks it feeds, and the hero fishing by hand."""
    o = ['<svg viewBox="0 0 420 190" class="map" role="img" aria-label="Fish feeds the barracks"><rect width="420" height="190" fill="#24402a" rx="8"/>']
    o.append('<ellipse cx="78" cy="112" rx="66" ry="44" fill="#2f6f8f" stroke="#8fd0e6" stroke-width="2"/>')
    o += [f'<ellipse cx="{x}" cy="{y}" rx="12" ry="4" fill="none" stroke="#bfe8f5" stroke-width="1.5"/>' for x, y in ((52, 100), (96, 126))]
    o.append(f'<ellipse cx="60" cy="128" rx="9" ry="4.5" fill="{COLOUR["fish"]}"/><polygon points="68,128 75,123 75,133" fill="{COLOUR["fish"]}"/>')
    # the fishing machine: a small brass framed hut, its rod over the water, the line down
    o.append('<rect x="132" y="86" width="40" height="40" rx="5" fill="#7a5632" stroke="#d4af37" stroke-width="2"/><circle cx="152" cy="106" r="10" fill="none" stroke="#d4af37" stroke-width="3"/><circle cx="152" cy="106" r="3" fill="#d4af37"/>')
    o.append('<path d="M150,86 Q124,34 92,56" fill="none" stroke="#c9a15f" stroke-width="4" stroke-linecap="round"/><line x1="92" y1="56" x2="92" y2="106" stroke="#e6e8eb" stroke-width="1.5"/>')
    o.append(f'<ellipse cx="92" cy="98" rx="8" ry="4" fill="{COLOUR["fish"]}"/><polygon points="92,104 86,112 98,112" fill="{COLOUR["fish"]}"/>')
    o.append('<rect x="172" y="100" width="150" height="12" fill="#3a3f47"/>')
    for x in (188, 222, 256, 290):
        o.append(f'<ellipse cx="{x}" cy="106" rx="8" ry="4" fill="{COLOUR["fish"]}"/><polygon points="{x - 8},106 {x - 14},102 {x - 14},110" fill="{COLOUR["fish"]}"/>')
    o.append('<rect x="322" y="78" width="56" height="56" rx="5" fill="#7a5632" stroke="#c9a15f" stroke-width="2"/><polygon points="322,78 350,96 378,78" fill="#8f6a40"/>')
    for i in range(10):
        o.append(f'<circle cx="{324 + i * 6}" cy="68" r="2.6" fill="{COLOUR["warrior"]}"/>')
    o.append(f'<text x="247" y="92" fill="#9fdcf2" font-size="13" font-weight="700" text-anchor="middle">{n(FISH_A_MINUTE)} fish a minute</text>')
    o.append('<text x="350" y="152" fill="#fff" font-size="13" font-weight="700" text-anchor="middle">10 can fight</text>')
    o.append('<text x="178" y="132" fill="#cfd3d8" font-size="11">fishing machine</text>')
    # the hero, fishing by hand at the near bank
    o.append('<circle cx="40" cy="160" r="7" fill="#f4d35e" stroke="#14171c"/><line x1="46" y1="156" x2="64" y2="138" stroke="#c9a15f" stroke-width="2.5"/><line x1="64" y1="138" x2="64" y2="148" stroke="#e6e8eb" stroke-width="1"/>')
    o.append('<text x="54" y="176" fill="#f4e3c0" font-size="11">your hero can fish too</text>')
    o.append("</svg>")
    return "".join(o)


def bar(label, value, top, colour, pop, unit=""):
    return (f'<div class="hb">{tip(f"<span class=hl>{label}</span>", pop)}<span class="ht"><i style="width:{max(2, 100 * value / top):.1f}%;background:{colour}"></i></span>'
            f'<b class="hv">{n(value)}{unit}</b></div>')


# ---------------------------------------------------------------- the page
CSS = """
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1180px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:30px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tag { display:inline-block; background:#d08e12; color:#14171c; font-weight:800; border-radius:6px; padding:1px 9px; font-size:13px; margin-left:8px; vertical-align:middle; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:50; left:0; top:calc(100% + 6px); width:280px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.right > .pop { left:auto; right:0; }
.three { display:grid; grid-template-columns:repeat(3,1fr); gap:12px; }
.card { background:#1c2128; border-radius:12px; padding:10px; } .card h2 { font-size:18px; margin:6px 2px 2px; } .card p { margin:0 2px; color:#cfd3d8; font-size:14px; }
svg.map { width:100%; display:block; }
.chips { display:flex; gap:6px; flex-wrap:wrap; margin-top:10px; } .chip { background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; font-weight:600; }
.band { display:grid; grid-template-columns:112px 1fr 380px; border:2px solid; border-radius:12px; margin:14px 0; background:#1c2128; }
.head { padding:12px; border-radius:9px 0 0 9px; display:flex; flex-direction:column; gap:4px; color:#14171c; } .big { font-size:44px; font-weight:800; line-height:1; } .nm { font-weight:800; }
.head img { width:56px; height:56px; background:#14171c; border-radius:8px; }
.mid { padding:9px 12px; min-width:0; } .mid h2 { margin:0 0 4px; font-size:19px; }
.side { padding:10px 14px; } .lab { color:#aab2bc; font-size:13px; margin-bottom:4px; }
.hb { display:grid; grid-template-columns:150px 1fr 52px; gap:8px; align-items:center; margin:5px 0; font-size:13px; } .hl { color:#cfd3d8; }
.ht { background:#0b0d11; border-radius:5px; height:14px; display:block; } .ht i { display:block; height:14px; border-radius:5px; } .hv { text-align:right; }
.two { display:grid; grid-template-columns:1fr 1fr; gap:12px; }
.chart { display:flex; align-items:flex-end; gap:8px; height:150px; background:#1c2128; border-radius:10px; padding:14px 14px 6px; }
.col { flex-direction:column; justify-content:flex-end; flex:1; height:100%; } .bar { display:block; width:100%; border-radius:4px 4px 0 0; } .bn { font-size:12px; color:#aab2bc; }
.col .pop { top:auto; bottom:calc(100% + 6px); width:230px; }
.cards { display:grid; grid-template-columns:repeat(2,1fr); gap:12px; }
.q { display:block; background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:11px 13px; }
.qn { display:inline-block; background:#d9a441; color:#14171c; font-weight:800; width:24px; height:24px; line-height:24px; text-align:center; border-radius:50%; margin-right:7px; }
.qt { font-size:17px; } .opt { display:flex; gap:8px; align-items:baseline; margin:7px 0; font-size:14px; } .pill { padding:2px 12px; border-radius:12px; background:#2d343d; color:#aab2bc; font-weight:700; white-space:nowrap; } .pill.on { background:#2fa35a; color:#fff; }
details { background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; } summary { cursor:pointer; font-weight:700; } details li { font-size:14px; margin:5px 0; }
@media (max-width:1000px) {
  .three, .two, .cards { grid-template-columns:1fr; } .band { grid-template-columns:96px 1fr; } .side { grid-column:1 / 3; }
  .hb { grid-template-columns:110px 1fr 46px; }
  .pop, .right > .pop, .col .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
"""


def soldier_band(g, level, pic):
    kind, u = g["unit"], P_U[g["unit"]]
    colour = COLOUR[kind]
    dps = paper_dps(kind)
    all_paper, all_real = g["max"] * dps, g["max"] * dps * HITTING_SHARE[kind]
    gear = {"warrior": f'An axe and its handle. One lumber machine gives {n(WOOD_A_SECOND)} wood a second, so its belt alone keeps the barracks making without a pause. A dead one costs the same again.',
            "archer": 'A bow and its arrows. A dead one costs the same again.',
            "pyromancer": 'Fire needs coal. Coal comes at fire level 3 from a mine on the coal spot, 10 a minute: one mage a minute, and the forge and the fire arrows want the same coal.'}[kind]
    chips = [chip(f'{price(g["in"])} each', gear),
             chip('eats 1 fish a minute', 'Not a price: a mouth. The fish that reached the barracks in the last minute is how many soldiers come out to fight. See the fish section at the top.'),
             chip(f'one every {g["seconds"]} s', f'While its gear arrives. All {g["max"]} take {g["max"] * g["seconds"]} s; your day lasts 180 s. The barracks steps (Plank, Stone, Iron) shorten this.'),
             chip(f'{u["hp"]} life', 'They heal back to full inside the barracks by day, for free.')]
    if kind == "warrior":
        runner, raider, husk = E["runner"], E["raider"], E["husk"]
        alone = runner["hp"] / after_armour(u["damage"], "runner")
        chips += [chip(f'{u["damage"]} a hit, 1 hit a second', f'The same as a wooden arrow from a tower. Alone he kills a runner ({runner["hp"]} life) in {n(alone)} s and loses {n(alone * runner["damage"])} life doing it; three together take {n(alone / 3)} s. An arrow tower takes {n(runner["hp"] / T_DPS)} s.'),
                  chip('weak on armour', f'Armour takes a fixed bite off each hit. On a raider (armour {raider["armor"]}) his {u["damage"]} becomes {after_armour(u["damage"], "raider")}; on an armoured husk (armour {husk["armor"]}) it becomes {after_armour(u["damage"], "husk")}. Big armoured monsters stay a job for the ballista.'),
                  chip('ground only', 'An axe cannot reach a flyer. The archers can.')]
    if kind == "archer":
        chips += [chip(f'{u["damage"]} an arrow, every {n(1 / u["attacksPerSecond"])} s', f'Today\'s archer does 8 once a second. An arrow tower shoots {T_FEED["damage"]} three times every two seconds from much further.'),
                  chip(f'reach {u["range"]} tiles', f'An arrow tower reaches {TOWER["range"]} tiles. The archer makes up for it by running to the fight.'),
                  chip('hits flyers', f'One and a half times as hard on them: {n(u["damage"] * 1.5)} an arrow.')]
    if kind == "pyromancer":
        chips += [chip(f'{u["damage"]} a second of flame', f'To every monster in a short cone in front of him ({u["coneDegrees"]} degrees, {u["range"]} tiles). Today\'s mage does 6 to one group.'),
                  chip(f'then it burns: {u["burnDamagePerSecond"]} a second', f'For {n(u["burnSeconds"])} s after the flame. Fire does not care about armour, so the mages are the answer to armoured crowds.'),
                  chip('must stand close', f'A reach of {u["range"]} tiles and {u["hp"]} life: he works in the crowd and dies in it.')]
    side = (f'<div class="lab">All {g["max"]} of them, damage a second, with one arrow tower for scale</div>'
            + bar('one arrow tower', T_DPS, all_paper, COLOUR["tower"], f'{T_WOOD} wood, wooden arrows: {n(T_DPS)} damage a second, reach {TOWER["range"]} tiles, always shooting what it sees, never dying to a runner.')
            + bar(f'{g["max"]} {NAME[kind].lower()}s, all hitting', all_paper, all_paper, colour, 'On paper: every one of them hitting every second. It never happens: they run between monsters and some are dead.' + (f' Counted with {IN_THE_FLAME} monsters in each flame.' if kind == "pyromancer" else ''))
            + bar('my guess in a real fight', all_real, all_paper, colour, f'I guess they spend {int(HITTING_SHARE[kind] * 100)} percent of a fight hitting and the rest running. A guess: the first rules run must measure it.'))
    return (f'<section class="band" style="border-color:{colour}"><div class="head" style="background:{colour}"><div class="big">{g["max"]}</div><div class="nm">{NAME[kind]}s</div>'
            f'<img src="{pic}" alt="{NAME[kind]}"><div class="nm">fire level {level}</div></div>'
            f'<div class="mid"><h2>{HEADLINE[kind]}</h2><div class="chips">{"".join(chips)}</div></div><div class="side">{side}</div></section>')


HEADLINE = {"warrior": "The old hero body with an axe. Runs in and hits.",
            "archer": "The archer you have. Shoots from a few tiles, hits flyers.",
            "pyromancer": "The mage you have. Burns a whole group at once."}


def page():
    pics = {"warrior": icon(os.path.join(ICONS, "Units/hero_sword.png")), "archer": icon(os.path.join(ICONS, "Units/archer.png")),
            "pyromancer": icon(os.path.join(ICONS, "Units/pyromancer.png"))}
    h = [f'<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Barracks with a night garrison</title><style>{CSS}</style></head><body><main>']
    h.append('<h1>Barracks with a night garrison<span class="tag">proposal</span></h1>')
    h.append('<p class="sub">Your idea of 26 Nov with numbers on it. Nothing is built or played yet. Hover or tap anything for the detail.</p>')

    h.append('<h3>Fish feeds the army</h3><div class="two"><div class="card">' + fish_scene() + '</div><div class="card"><h2>The fish of the last minute is the size of your army</h2><div class="chips">')
    h.append(chip('1 fish a minute feeds 1 soldier', 'Your rule. Each barracks counts the fish that came in during the last minute: 10 fish, 10 soldiers come out to fight. More fishing machines, or better ones, and the army grows.'))
    h.append(chip('fish maintains, it does not buy', 'Your question: fish to produce and fish to maintain? My pick: only to maintain. Making a soldier costs its gear (wood, coal, iron), fish keeps it fighting. One job for each material, so the card stays easy to read.'))
    h.append(chip('unfed soldiers wait inside', 'Like a tower with no arrows: it does not vanish, it stops. Fish stops coming and the hungry ones stay in the barracks, kept. Fish comes back and they come out again, nothing to pay twice.'))
    h.append(chip('your hero can fish', f'By hand at the pond, one fish every {n(PROPOSAL["fish"]["hero"]["fishSecondsPerItem"])} s, {HERO["stackMax"]} in his arms. Dropped at a barracks they count like belt fish: {HERO["stackMax"]} fish, {HERO["stackMax"]} soldiers out for the next minute. From fire level 2, like the machine: enough to try soldiers before you can pay for one.', "right"))
    h.append(chip(f'a fishing machine: {n(FISH_A_MINUTE)} fish a minute', f'One fish every {n(FISHERY["secondsPerItem"])} s, the pace of a mine. One dip of the rod for one fish, so you see and hear its speed. One plain machine feeds 10 soldiers.', "right"))
    h.append(chip(price(FISHERY["cost"]), f'Expensive on purpose, your words. From fire level 2, like the barracks. An arrow tower is {T_WOOD} wood, a catapult {price(B["catapult"]["cost"])}, the barracks {price(P_B["cost"])}.'))
    h.append(chip('one pond on the abbey', f'Fish is a new material and the pond a new spot, like a stone deposit that is a small pond. Up to {FISHERY["perPond"]} fishing machines stand round it, as {LIM["minesPerDeposit"]} mines stand on a deposit today.', "right"))
    steps = ", ".join(f'{t["name"]} {n(FISH_A_MINUTE * t["rateScale"])}' for t in FISHERY["tiers"])
    h.append(chip('steps make it fish faster', f'The same ladder as the other machines. Fish a minute: plain {n(FISH_A_MINUTE)}, {steps}.', "right"))
    h.append(chip('a barracks takes only the fish it needs', 'It stops taking fish once it has enough for the soldiers you asked for, so the rest rides on to the next barracks.', "right"))
    h.append('</div><div class="lab" style="margin-top:12px">How big an army the pond can feed</div>')
    for label, value, pop in ((f'{k} plain machine' + ('s' if k > 1 else ''), k * FISH_A_MINUTE * FED, f'{k} fishing machine{"s" if k > 1 else ""}: {n(k * FISH_A_MINUTE)} fish a minute, {price({kk: v * k for kk, v in FISHERY["cost"].items()})}.') for k in (1, 2, FISHERY["perPond"])):
        h.append(bar(label, value, MOST_ARMY, COLOUR["fish"], pop))
    best = FISHERY["perPond"] * FISH_A_MINUTE * FISHERY["tiers"][-1]["rateScale"] * FED
    h.append(bar(f'{FISHERY["perPond"]} machines at Iron', best, MOST_ARMY, COLOUR["fish"], f'The most one pond gives: {n(best)} fish a minute.'))
    h.append(bar('three full barracks', MOST_ARMY, MOST_ARMY, "#555c66", f'What three barracks could hold at fire level 3: {MOST_ARMY} soldiers. One pond never feeds them all: you choose who eats.'))
    h.append('</div></div>')

    h.append('<h3>One day at the barracks</h3><div class="three">')
    for kind, title, line in (("day", "Day", "Inside. The wall counts them."), ("dusk", "Dusk", "They come out and stroll by the door."), ("night", "Night", "A monster in the ring: they run at it.")):
        h.append(f'<div class="card">{scene(kind)}<h2>{title}</h2><p>{line}</p></div>')
    h.append('</div><div class="chips">')
    h.append(chip(f'ring: {P_B["alertTiles"]} tiles', f'A monster that steps inside {P_B["alertTiles"]} tiles of the barracks wakes it. Your hero\'s bow reaches {HERO["bowRange"]}, an arrow tower {TOWER["range"]}. You see the ring while you place the barracks, like a tower\'s reach. Put it by the bridge and the bridge is watched.'))
    h.append(chip(f'they give up at {P_B["leashTiles"]} tiles', f'A soldier further than {P_B["leashTiles"]} tiles from its barracks drops its monster and walks home, so they are never pulled across the map.'))
    h.append(chip(f'they run {P_U["warrior"]["speed"]} tiles a second', f'Today soldiers walk 3 to 3.5. A runner does {E["runner"]["speed"]}, a scamp {E["scamp"]["speed"]}, your hero {HERO["speed"]}. At {P_U["warrior"]["speed"]} they catch what runs past; the hoard rat ({E["hoard_rat"]["speed"]}) and the bone hound ({E["bone_hound"]["speed"]}) still outrun them.'))
    h.append(chip(f'at most {P_B["warriorsPerMonster"]} warriors on one monster', 'My addition to your rule. Each warrior takes the monster nearest the barracks that does not already have three on it, so ten of them do not all chase one runner. A boss takes as many as come.'))
    h.append(chip('no orders', 'They think alone: no flag, no click to move them. Nothing for you to watch at night. The move orders today\'s soldiers take go away for these.', "right"))
    h.append(chip('they do not block the road', 'Monsters can run past them. A line of ten bodies closing a lane would be a free wall, and that would change the game.', "right"))
    h.append('</div>')

    h.append('<h3>Who lives there</h3>')
    for g in P_B["garrison"]:
        h.append(soldier_band(g, g["fromLevel"], pics[g["unit"]]))

    h.append('<h3>The barracks itself</h3><div class="two"><div class="card">' + hall() + '</div><div class="card"><h2>A guard hall that counts its people</h2><div class="chips">')
    h.append(chip(price(P_B["cost"]), f'From fire level 2, your words: nothing of this at level 1. An arrow tower is {T_WOOD} wood, a catapult {price(B["catapult"]["cost"])}. Today\'s barracks is level 3 and costs {price(B["barracks"]["cost"])}.'))
    h.append(chip('2 barracks, then 3', 'None at fire level 1, two at level 2, three at level 3: the numbers you gave for those levels. The game already has this kind of limit for lumber machines.'))
    h.append(chip('fills in this order', 'Warriors first, then archers, then mages, up to the numbers you set. A dead soldier is made again the same way.', "right"))
    h.append(chip('takes wood only when someone is missing', f'Full, it takes nothing: a belt that passes it keeps feeding your towers. It keeps {P_B["hopperMax"]} wood in reserve, two warriors.', "right"))
    h.append(chip(f'{P_B["tiles"]} by {P_B["tiles"]} tiles, {P_B["hp"]} life', 'The size it has today. If it falls at night its soldiers fight on until dawn, then they are gone; rebuilt, it starts empty.', "right"))
    steps = "; ".join(f'{t["name"]} ({price(t["price"])}): one soldier {n(100 * (t["rateScale"] - 1))} percent sooner, life times {n(t["hpScale"])}' for t in P_B["tiers"])
    h.append(chip('steps: Plank, Stone, Iron', f'The same ladder as the gather machines. {steps}. The look changes with each step: logs and thatch, boards, a stone foot, iron bands and a brass bell.', "right"))
    h.append(chip('the look', 'Our own design, in the family of the new machines: the door opens at dusk on two brass wheels you see turning, a bell rings when the ring is crossed. On the wall, ten shields, ten bows and five lanterns: each one lit is a soldier inside.', "right"))
    h.append('</div></div></div>')

    # is it too strong: one full house per level against towers, then the nights
    h.append('<h3>Is it too strong?</h3><div class="two"><div class="card"><div class="lab">Damage a second, on paper</div>')
    top = max(house(3)[1], AXE_DPS, T_STONE_DPS)
    for level in (2, 3):
        wood, paper, real = house(level)
        h.append(bar(f'full barracks, level {level}', real, top, "#d08e12", f'One barracks with everyone it may hold at fire level {level}: everyone fed and armed. {n(paper)} if all hit all the time, {n(real)} with my guess of the time they really spend hitting.'))
    h.append(bar('your hero\'s axe', AXE_DPS, top, "#c9ccd1", f'{HERO["swordDamage"]} a hit, {HERO["swordHitsPerSecond"]} hits a second. Ten warriors together, all hitting, are about one hero\'s axe.'))
    h.append(bar('one plain arrow tower', T_DPS, top, COLOUR["tower"], f'{T_WOOD} wood, wooden arrows: {T_FEED["damage"]} a shot, {T_FEED["shotsPerSecond"]} shots a second. Twice that on archers, exploders and flyers.'))
    h.append(bar('one Stone tower, stone arrows', T_STONE_DPS, top, COLOUR["tower"], 'The same tower two steps up, fed stone arrows. Towers grow five times stronger with steps and better arrows. Soldiers never do: that is what keeps the barracks a help early and a side dish late.'))
    h.append('</div><div class="card"><div class="lab">Damage a second for each 100 wood you spend</div>')
    per = [("plain arrow tower", 100 * T_DPS / T_WOOD, COLOUR["tower"], f'{T_WOOD} wood for {n(T_DPS)} damage a second.')]
    for level in (2, 3):
        wood, paper, real = house(level)
        machines, fish_wood = fisheries_for(level)
        spent = wood + P_B["cost"]["wood"] + P_B["cost"]["plank"] * PLANK_WOOD + fish_wood
        per.append((f'full barracks, level {level}', 100 * real / spent, "#d08e12", f'{n(spent)} wood in all: the barracks, the {machines} fishing machine{"s" if machines > 1 else ""} that feed it (planks counted as wood) and every soldier, for {n(real)} damage a second, my guess of a real fight. The coal of the mages and the deaths come on top.'))
    per.append(("Stone tower, stone arrows", 100 * T_STONE_DPS / T_STONE_WOOD, COLOUR["tower"], f'{n(T_STONE_WOOD)} wood in all (the tower and its two steps, planks counted as wood) plus {STONE_STEP["price"]["block"]} stone blocks, for {n(T_STONE_DPS)} damage a second. The stone arrows it eats are not counted.'))
    top = max(v for _, v, _, _ in per)
    for label, value, colour, pop in per:
        h.append(bar(label, value, top, colour, pop))
    add = 3 * house(3)[2]
    h.append(f'<p style="margin-top:10px">With the fishing machines counted, soldiers cost more than towers for the same damage: a help you pay for, not a bargain. ' + tip('<u>On your base of 25 Nov</u>', f'Day 9 of your wood run: {HIS_BASE["arrow_tower"]} arrow towers, {HIS_BASE["volley_tower"]} volley towers, {HIS_BASE["ballista_mast"]} ballistas, about {n(HIS_DPS)} damage a second on one target with wooden arrows. Three full barracks: about {n(add)}.', "right") + f' three full barracks would add about {int(round(100 * add / HIS_DPS))} percent.</p></div></div>')

    h.append('<h3>Your answers</h3><div class="cards">')
    h.append('<div class="q"><span class="qn">1</span><b class="qt">Who is in the garrison: you set the numbers</b>' + card_mock()
             + '<div class="opt"><span class="pill on">your answer</span>' + tip('A number for each kind, and the card says what must still come', 'Your words: "we can select how many of what we want. Then it says how much resources must come and then it starts popping them." Minus and plus on each kind, from 0 to its most. A new barracks starts with everyone asked for, so it works even if you never open the card. Ask for fewer than are alive: nobody is sent away, the extra ones are just not replaced when they die.') + '</div></div>')
    k_, w_ = P_U["knight"], P_U["warrior"]
    h.append('<div class="q"><span class="qn">2</span><b class="qt">Iron on the belt arms the next warriors</b>'
             + '<div class="opt"><span class="pill on">your answer</span>' + tip('A knight comes out in place of a warrior', f'With {P_B["ironArms"]["extra"]["iron"]} iron in the barracks, the next warrior comes out as a knight (the knight body you have): {k_["hp"]} life instead of {w_["hp"]}, and armour {k_["armor"]}, so the {E["runner"]["damage"]} of a runner becomes {max(LEAST, E["runner"]["damage"] - k_["armor"])}. Same axe. No iron: plain warriors keep coming.') + '</div></div>')
    h.append('</div>')

    h.append('<details><summary>What changes from the barracks you have today</summary><ul>'
             f'<li>Today: fire level 3, {price(B["barracks"]["cost"])}, one on the map. It makes an archer from wood and iron, a knight from iron and stone, a mage from coal, 20 s each, 8 soldiers at most.</li>'
             '<li>Proposed: fire level 2, fed with fish, wood for warriors and archers, coal for mages, iron for knights, a garrison per barracks. The old three recipes and the limit of 8 go away.</li>'
             '<li>Today soldiers stand at a flag and take move orders. Proposed: they live in the barracks and think alone.</li>'
             f'<li>Soldiers get weaker one by one (archer 8 a shot to {P_U["archer"]["damage"]}, mage 6 to {P_U["pyromancer"]["damage"]}) because there are many more of them: 25 a barracks instead of 8 in all.</li></ul></details>')
    h.append('<details><summary>What is a guess in these numbers</summary><ul>'
             f'<li>The share of a fight spent hitting: warriors {int(HITTING_SHARE["warrior"] * 100)} percent, archers {int(HITTING_SHARE["archer"] * 100)}, mages {int(HITTING_SHARE["pyromancer"] * 100)} with {IN_THE_FLAME} monsters in each flame.</li>'
             '<li>How many die each night. Each death is wood again; no number for it until the rules play it.</li>'
             '<li>Every fish number (a fish every 6 s, one fish a minute for one soldier, the price of the machine, four machines on a pond, the hero at one fish a second): first guesses, nothing played.</li>'
             '<li>The proof I ask before these numbers go into your game: the rules play the abbey with and without barracks, and soldiers must take off between a tenth and a third of the monsters\' life, and a base with barracks and no tower must lose by night 4. Outside that, only the damage is changed.</li></ul></details>')
    h.append('<details><summary>Where today\'s numbers come from</summary><ul>'
             '<li>Towers, the lumber machine, today\'s barracks: content/buildings.json</li><li>Monsters: content/enemies.json. Hero: content/hero.json. Nights: content/maps/abbey.json</li>'
             '<li>This page is printed by docs/design/barracks_garrison.py; the proposed rows are beside it in proposal.json</li></ul></details>')
    h.append('</main></body></html>')
    return "".join(h)


def main():
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, "index.html"), "w") as f:
        f.write(page())
    with open(os.path.join(OUT, "proposal.json"), "w") as f:
        json.dump(PROPOSAL, f, indent=2)
        f.write("\n")
    for level in (2, 3):
        wood, paper, real = house(level)
        print(f"level {level}: one full barracks {wood} wood of soldiers, {n(paper)} damage a second on paper, {n(real)} guessed; an arrow tower {n(T_DPS)} for {T_WOOD} wood")
    print(os.path.join(OUT, "index.html"))


if __name__ == "__main__":
    main()
