#!/usr/bin/env python3
"""Build docs/wave-designer.html, the abbey wave designer Yassine places enemy cards on (asked 16 Nov 2026).

Usage: build.py [<output html>]
Reads content/enemies.json, buildings.json, units.json, hero.json and maps/abbey.json, embeds the game's icons from
unity/Assets/Hollowtide/UI/Resources/Icons (cropped and shrunk to 64 px with Pillow), and writes one page. serve.py serves it and
saves what he places to content/maps/abbey-waves-design.json. The counters come from
content/counters-page.json (shift-content, worked out from the numbers, not a fight run); pairs it lists under
needsSim show as "not measured".
"""
import base64
import io
import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
CONTENT = ROOT / "content"
ICONS = ROOT / "unity/Assets/Hollowtide/UI/Resources/Icons"
COUNTERS = CONTENT / "counters-page.json"

# Enemy kinds on the tray, in the order he meets them. Swimmers are left out: the abbey has no water.
ENEMIES = ["runner", "bat", "fire_elemental", "ice_elemental", "bone_archer", "husk", "shield_husk",
           "carrion_kite", "golem"]
BOSSES = ["rift_ox", "ember_drake", "bone_hound", "rift_mother", "bone_dragon", "skull_colossus", "necromancer"]

# Everything that can hurt an enemy. hits: g ground, a air. dmg x rate is the rules damage per second of one shot.
DEFS = [
    # id, name, icon, ammo icon, kind, dmg, rate, hits, level, ring, extra words
    ("arrow_tower+wood", "Arrow tower, wood", "Buildings/arrow_tower", "Items/wood", "physical", 4, 1.0, "ga", 1, 0, ""),
    ("arrow_tower+arrow", "Arrow tower, arrows", "Buildings/arrow_tower", "Items/arrow", "physical", 8, 1.0, "ga", 1, 0, ""),
    ("arrow_tower+stone_arrow", "Arrow tower, stone arrows", "Buildings/arrow_tower", "Items/stone_arrow", "physical", 16, 1.0, "ga", 2, 0, ""),
    ("arrow_tower+iron_arrow", "Arrow tower, iron arrows", "Buildings/arrow_tower", "Items/iron_arrow", "pierce", 14, 1.0, "ga", 3, 1, "goes through"),
    ("arrow_tower+fire_arrow", "Arrow tower, fire arrows", "Buildings/arrow_tower", "Items/fire_arrow", "fire", 8, 1.0, "ga", 3, 1, "sets on fire, 3 a second for 3 s"),
    ("volley_tower+wood", "Volley tower, wood", "Buildings/volley_tower", "Items/wood", "physical", 6, 4.8, "g", 1, 0, "12 arrows a volley on the thickest 2.5 m of a crowd, a volley every 2.5 s"),
    ("trap:stake_trap", "Stake trap", "Buildings/stake_trap", None, "pierce", 20, 0, "g", 1, 0, "stakes on the road: 8 uses, holds each enemy 0.6 s, a big one uses 3; fire burns it, a shield husk pushes it"),
    ("catapult+stone", "Catapult, stone", "Buildings/catapult", "Items/stone", "rock", 40, 0.2, "g", 2, 2, "hits a 2.5 m circle, far range 32 m"),
    ("catapult+fire_pot", "Catapult, fire pot", "Buildings/catapult", "Items/fire_pot", "fire", 30, 0.2, "g", 5, 2, "fire in a 3 m circle"),
    ("catapult+ice_pot", "Catapult, ice pot", "Buildings/catapult", "Items/ice_pot", "frost", 30, 0.2, "g", 5, 2, "freezes a 3 m circle for 2 s"),
    ("flame_tower+coal", "Flame tower, coal", "Buildings/flame_tower", "Items/coal", "fire", 10, 1.0, "g", 3, 1, "a cone of fire, burns 4 a second"),
    ("frost_tower+lapis", "Frost tower, lapis", "Buildings/frost_tower", "Items/lapis", "frost", 6, 1.0, "g", 4, 1, "slows to half speed for 2 s"),
    ("frost_tower+frost_crystal", "Frost tower, frost crystal", "Buildings/frost_tower", "Items/frost_crystal", "frost", 8, 0.5, "g", 4, 1, "freezes for 2 s"),
    ("tesla_tower+copper", "Lightning tower, copper", "Buildings/tesla_tower", "Items/copper", "lightning", 12, 1.0, "ga", 4, 2, "jumps to 3 enemies"),
    ("ballista_mast+wood", "Ballista, wood", "Buildings/ballista_mast", "Items/wood", "physical", 25, 0.667, "a", 3, 1, "shoots flyers only"),
    ("ballista_mast+iron", "Ballista, iron", "Buildings/ballista_mast", "Items/iron", "pierce", 40, 0.667, "a", 3, 1, "flyers only, through two"),
    ("holy_tower+silver", "Light tower, silver", "Buildings/holy_tower", "Items/silver", "holy", 30, 0.5, "ga", 5, 3, "a 6 m pulse, mends walls"),
    ("archer", "Archer", "Units/archer", None, "pierce", 8, 1.0, "ga", 3, 2, "made at the barracks from wood and iron"),
    ("knight", "Knight", "Units/knight", None, "physical", 15, 0.8, "g", 3, 2, "blocks the road, made from iron and stone"),
    ("pyromancer", "Fire mage", "Units/pyromancer", None, "fire", 6, 1.0, "g", 3, 2, "a cone of fire, made from coal"),
    ("hero_bow", "Hero's bow", "Tech/hunters_bow", None, "pierce", 20, 1.6, "ga", 1, 0, "range 9 m"),
    ("hero_sword", "Hero's sword", "SWORD", None, "physical", 38, 1.2, "g", 1, 0, "a 120 degree swing, staggers"),
]


def in_game(d):
    """A defence stays on the pages only while content still has its tower and its ammo (17 Nov: content is taking
    the flame, frost and holy towers, the harpoon pier, lapis, frost crystal, fire and ice pots and fire arrows out of
    the game). Units and the hero are not buildings and always stay."""
    try:
        buildings = json.loads((CONTENT / "buildings.json").read_text())
        items = json.loads((CONTENT / "items.json").read_text())
    except (OSError, ValueError):
        return True
    if d[2].startswith("Buildings/") and d[2].split("/", 1)[1] not in buildings:
        return False
    if d[3] and d[3].startswith("Items/") and d[3].split("/", 1)[1] not in items:
        return False
    return True


DEFS = [d for d in DEFS if in_game(d)]
WALLS = [("palisade", "Wooden wall", "Buildings/palisade", 1, "600 hp, burns, 2 wood a tile"),
         ("stone", "Stone wall", "Buildings/stone", 2, "1200 hp, does not burn"),
         ("gate", "Gate", "Buildings/gate", 1, "600 hp, your people pass, monsters do not")]

KIND_WORD = {"physical": "plain hits", "pierce": "piercing", "fire": "fire", "frost": "frost", "lightning": "lightning",
             "rock": "rocks", "holy": "light"}
TARGET_WORD = {"hearthfire": "your fire", "extractor": "camps and mines", "units": "your soldiers",
               "nearest_building": "the nearest building", "tower_or_refiner": "towers and workshops"}

# The proposal game design asked for (16 Nov). Counts are per rift for the whole night; the third number is hpScale for a boss.
PROPOSAL = [
    {"night": 0, "fire": 2, "rift_a": [["runner", 6]], "rift_b": []},
    {"night": 1, "fire": 2, "rift_a": [["runner", 30]], "rift_b": []},
    {"night": 2, "fire": 2, "rift_a": [["runner", 35]], "rift_b": [["runner", 35]]},
    {"night": 3, "fire": 3, "rift_a": [["runner", 45], ["rift_ox", 1, 0.5]], "rift_b": [["runner", 45]]},
    {"night": 4, "fire": 3, "rift_a": [["runner", 60], ["rift_ox", 1, 0.75]], "rift_b": [["runner", 60], ["ember_drake", 1, 1.0]]},
    {"night": 5, "fire": 4, "rift_a": [["runner", 75], ["bat", 6]], "rift_b": [["runner", 75]]},
    {"night": 6, "fire": 4, "rift_a": [["runner", 90], ["bat", 8]], "rift_b": [["runner", 90], ["bat", 8], ["shield_husk", 3]]},
    {"night": 7, "fire": 5, "rift_a": [["runner", 110], ["bat", 10], ["shield_husk", 4]],
     "rift_b": [["runner", 110], ["bat", 10], ["shield_husk", 4], ["carrion_kite", 3]]},
]
PROPOSAL_WHY = {
    0: "A few runners from the west only, so the first night teaches the road.",
    1: "Still west only, a real wave.",
    2: "Rift B opens: both sides, so the hero must pick one side to hold.",
    3: "A weak ox (half strength) breaks a wall: its charge hits 960, a wooden wall has 600.",
    4: "A stronger ox west, the ember drake (the small dragon) south east.",
    5: "Both sides grow. Bats come in, on one side only.",
    6: "Bats on both sides, shield husks start south east.",
    7: "Shield husks on both sides, carrion kites start (they steal from belts).",
}


# No real icon yet (16 Nov rule: "placeholder should be ?"): these show a "?" tile with their name, never another
# picture. The five boss icons landed in ui's dde0658; the sword still has no icon. Take a name out when ui says its
# rendered icon has landed.
NO_ICON = {"SWORD": "Sword", "Buildings/volley_tower": "Volley", "Buildings/stake_trap": "Stakes"}   # no game icon yet: a "?" tile with the name


# After the last hand made night the game grows the waves by itself (content's maker, hand_maps.py ABBEY_GROWTH, 16 Nov);
# the page edits these numbers as "growth" in the save file. Same defaults as the maker.
# Moon nights (shift-content, 16 Nov): listed nights win, otherwise a full moon every fullEvery nights and a blood moon
# every bloodEvery, blood winning a tie. Saved in the page file as "moons".
MOONS_DEFAULT = {"full": [4, 8], "blood": [12], "fullEvery": 4, "bloodEvery": 12}


def moon_forms():
    """How much stronger enemies are on a moon night: limits.json enemyForms hp and damage (they move together)."""
    try:
        f = json.loads((CONTENT / "limits.json").read_text()).get("enemyForms", {})
    except (OSError, ValueError):
        f = {}
    return {"full": (f.get("fullMoon") or {}).get("hp", 1.15), "blood": (f.get("bloodMoon") or {}).get("hp", 1.3)}


def day_form():
    """How enemies change by day: limits.json enemyForms.day (damage and speed; life is unchanged)."""
    try:
        f = json.loads((CONTENT / "limits.json").read_text()).get("enemyForms", {}).get("day", {})
    except (OSError, ValueError):
        f = {}
    return {"damage": f.get("damage", 0.85), "speed": f.get("speed", 0.85), "hp": f.get("hp", 1.0)}


GROWTH_DEFAULT = {"countGrowth": 1.2, "strengthGrowth": 1.1, "bossEveryNights": 2, "bossHpGrowth": 1.25,
                  "bossPool": [{"enemy": "rift_ox", "rift": "rift_b"}, {"enemy": "ember_drake", "rift": "rift_a"}]}


def question_svg(name):
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><rect x="2" y="2" width="60" height="60" rx="10" '
           'fill="#2a2f3a" stroke="#94a3b8" stroke-width="2" stroke-dasharray="5 4"/>'
           '<text x="32" y="38" font-family="Arial,sans-serif" font-size="34" font-weight="700" fill="#e2e8f0" text-anchor="middle">?</text>'
           '<text x="32" y="55" font-family="Arial,sans-serif" font-size="%d" fill="#cbd5e1" text-anchor="middle">%s</text></svg>'
           % (10 if len(name) < 11 else 8, name))
    return "data:image/svg+xml;base64," + base64.b64encode(svg.encode()).decode()


def icon_cache(names):
    """Each icon cropped to what is drawn (many renders sit small in a big empty square), squared, 64 px, as text."""
    from PIL import Image
    out = {}
    for n in names:
        if n in NO_ICON:
            out[n] = question_svg(NO_ICON[n])
            continue
        src = ICONS / (n + ".png")
        if not src.exists():
            out[n] = None
            continue
        im = Image.open(src).convert("RGBA")
        box = im.getchannel("A").point(lambda a: 255 if a > 24 else 0).getbbox() or (0, 0, im.width, im.height)
        im = im.crop(box)
        side = max(im.size) + 4
        sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
        sq = sq.resize((64, 64), Image.LANCZOS)
        buf = io.BytesIO()
        sq.save(buf, "PNG", optimize=True)
        out[n] = "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()
    return out


def threat(e, nerf=1.0):
    """Estimate, not measured: how much of a fight one enemy is, in runners. Runner hp is 30."""
    t = e["hp"] / 30.0
    if e.get("flies"):
        t *= 1.5
    if e.get("shield"):
        t *= 1.5
    t *= 1 + 0.15 * len(e.get("immune", []))
    return round(t * nerf, 2)


def enemy_card(key, e, boss):
    special = []
    for k, w in (("ignitesOnTouch", "sets buildings on fire"), ("freezesTowerSeconds", "freezes towers 5 s"),
                 ("shootsOverWalls", "shoots over walls, 10 m"), ("noStagger", "cannot be pushed back"),
                 ("climbs", "climbs cliffs")):
        if e.get(k):
            special.append(w)
    if e.get("shield"):
        special.append("a shield in front blocks plain and piercing hits")
    if e.get("chargeDamage"):
        special.append("charges for %d damage, breaks a wooden wall (600)" % e["chargeDamage"])
    if e.get("breathEverySeconds"):
        special.append("breathes fire every %d s, %d tiles" % (e["breathEverySeconds"], e["breathTiles"]))
    if e.get("dives"):
        special.append("dives on belts and steals %d items" % e["dives"]["takesItems"])
    if e.get("spawns"):
        special.append("makes a runner every %g s" % e["spawns"]["everySeconds"])
    if e.get("onDeath"):
        special.append("drops %d runners when it dies" % e["onDeath"]["count"])
    if e.get("leapsWallLevel"):
        special.append("jumps over wooden walls, hunts soldiers")
    if e.get("smashEverySeconds"):
        special.append("smashes %d every %d s, only towers hurt it" % (e["smashDamage"], e["smashEverySeconds"]))
    if e.get("summonEverySeconds"):
        special.append("raises the dead, calls a boss every 60 s, the night lasts until it dies")
    if e.get("ethereal"):
        special.append("a spirit: most weapons pass through")
    return {
        "key": key, "name": e["displayName"], "boss": boss, "hp": e["hp"], "speed": e["speed"],
        "dmg": e.get("damage", 0), "aps": e.get("attacksPerSecond", 0), "flies": bool(e.get("flies")),
        "shield": bool(e.get("shield")), "breaker": e.get("behaviour") == "breaker",
        "targets": TARGET_WORD.get(e.get("targets"), e.get("targets")), "ring": e.get("ring", 0),
        "immune": [KIND_WORD.get(k, k) for k in e.get("immune", [])],
        "weak": {KIND_WORD.get(k, k): v for k, v in e.get("weakTo", {}).items()},
        "resist": {KIND_WORD.get(k, k): v for k, v in e.get("resist", {}).items()},
        "special": special, "threat": threat(e),
    }


def with_common(page):
    """Put the shared tooltip, sheet and card code (common.css, common.js) into a page template."""
    page = page.replace("/*COMMON_CSS*/", (HERE / "common.css").read_text())
    return page.replace("/*COMMON_JS*/", (HERE / "common.js").read_text())


def build():
    enemies = json.loads((CONTENT / "enemies.json").read_text())
    abbey = json.loads((CONTENT / "maps/abbey.json").read_text())
    cards = [enemy_card(k, enemies[k], False) for k in ENEMIES if k in enemies]
    cards += [enemy_card(k, enemies[k], True) for k in BOSSES if k in enemies]
    measured = json.loads(COUNTERS.read_text()) if COUNTERS.exists() else {}
    names = {c["key"] for c in cards}
    ids = {i for m in measured.values() for i in m.get("best", []) + m.get("worst", [])}
    extra = [i.split("+") for i in ids if "+" in i]
    icon_names = (["Enemies/" + k for k in names] + [d[2] for d in DEFS] + [d[3] for d in DEFS if d[3]] + [w[2] for w in WALLS]
                  + ["Buildings/" + t for t, _ in extra] + ["Items/" + a for _, a in extra])
    icons = icon_cache(sorted(set(icon_names)))
    data = {
        "cards": cards,
        "defs": [{"id": d[0], "name": d[1], "icon": d[2], "ammo": d[3], "kind": KIND_WORD[d[4]], "dps": round(d[5] * d[6], 1),
                  "air": "a" in d[7], "ground": "g" in d[7], "level": d[8], "ring": d[9], "words": d[10]} for d in DEFS],
        "walls": [{"id": w[0], "name": w[1], "icon": w[2], "level": w[3], "words": w[4]} for w in WALLS],
        "icons": icons, "measured": measured, "maxRing": abbey.get("maxRing", 3),
        "proposal": PROPOSAL, "why": PROPOSAL_WHY, "seasons": json.loads((CONTENT / "seasons.json").read_text()),
        "growthDefault": GROWTH_DEFAULT, "moonsDefault": MOONS_DEFAULT, "moonForms": moon_forms(), "dayForm": day_form(),
        # When each rift first sends enemies: abbey.json's opensNight (18 Nov: the west sleeps until night 10, the south opens on 0).
        "rifts": [{"id": r["id"], "name": "Rift " + r["id"][-1].upper(), "where": "west" if r["id"] == "rift_a" else "south east",
                   "opens": r.get("opensNight", 0)} for r in abbey["rifts"]],
    }
    page = with_common((HERE / "page.html").read_text())
    page = page.replace("/*DATA*/", json.dumps(data, separators=(",", ":")))
    for bad in ("\u2014", "\u2013"):
        assert bad not in page, bad
    return page


def main():
    out = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "docs/wave-designer.html"
    s = build()
    out.write_text(s)
    print("wrote", out, len(s) // 1024, "KB")


if __name__ == "__main__":
    main()
