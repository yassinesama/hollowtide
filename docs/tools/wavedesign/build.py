#!/usr/bin/env python3
"""Build docs/wave-designer.html, the abbey wave designer Yassine places enemy cards on (asked 16 Nov 2026).

Usage: build.py [<output html>]
Every value comes from content at build time, and serve.py builds on every open (19 Nov rule: content JSON is the only
source of numbers and words). Enemies: enemies.json (their "what" and "special" sentences too). Towers, traps and walls:
buildings.json, one row per tower and ammo, ammo names from items.json. Units: units.json. Hero: hero.json. Waves with
no save yet: maps/abbey.json. Growth and moon calendar defaults: maps/abbey.json "waves.afterLastNight" and "moons". Counters: content/counters-page.json. Icons from unity/Assets/Hollowtide/UI/Resources/Icons
(cropped and shrunk to 64 px with Pillow). The only words made here are the plain names of damage kinds and targets.
serve.py saves what he places to content/maps/abbey-waves-design.json.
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

def read(name):
    try:
        return json.loads((CONTENT / name).read_text())
    except (OSError, ValueError):
        return {}


def tray():
    """Enemy kinds on the tray, from content/enemies.json, in the order he meets them (ring, then life). Kinds that only
    swim are left out: the abbey has no water. Bosses come second, in the same order."""
    enemies = read("enemies.json")
    order = sorted(enemies, key=lambda k: (enemies[k].get("ring", 0), enemies[k].get("hp", 0)))
    plain = [k for k in order if not enemies[k].get("boss") and enemies[k].get("swims") != "only"]
    return plain, [k for k in order if enemies[k].get("boss")]


def m(v):
    return ("%g" % v)


def feed_words(b, f):
    """Short plain words for one tower and ammo, every number read from buildings.json."""
    w = ["range %s m" % m(b["range"])] if b.get("range") else []
    if b.get("minRange"):
        w.append("cannot hit closer than %s m" % m(b["minRange"]))
    if b.get("volleyArrows"):
        w.append("%d arrows a volley" % b["volleyArrows"])
    if f.get("splashRadius"):
        w.append("hits a %s m circle" % m(f["splashRadius"]))
    if f.get("chain"):
        w.append("jumps to %d enemies" % f["chain"])
    if f.get("pierceCount"):
        w.append("goes through %d" % f["pierceCount"])
    elif f.get("effect") == "pierce":
        w.append("goes through")
    if f.get("stunSeconds"):
        w.append("stuns %s s" % m(f["stunSeconds"]))
    return ", ".join(w) + (". " + b["what"] if b.get("what") else "")


def defs():
    """Everything that can hurt an enemy, read from content at every build: one row per tower and ammo (buildings.json
    feeds, names from items.json), the traps, the units (units.json) and the hero's bow and sword (hero.json).
    Row: id, name, icon, ammo icon, damage kind, damage, shots a second, hits (g ground, a air), level, ring, words,
    counter (content's "vs" by monster class and its "counter" sentence, 19 Nov). A volley's shots a second counts every
    arrow of the volley. A tower's ammo may carry its own "vs": its classes replace the tower's."""
    buildings, items, units, hero = read("buildings.json"), read("items.json"), read("units.json"), read("hero.json")
    out = []
    for k, b in buildings.items():
        if not isinstance(b, dict):
            continue
        if b.get("kind") == "tower":
            for item, f in b.get("feeds", {}).items():
                it = items.get(item, {})
                hits = ("g" if b.get("hitsGround", True) else "") + ("a" if b.get("hitsAir") else "")
                out.append(("%s+%s" % (k, item), "%s, %s" % (b["displayName"], it.get("plural", item)), "Buildings/" + k,
                            it.get("icon", "Items/" + item), f["damageKind"], f["damage"],
                            f["shotsPerSecond"] * b.get("volleyArrows", 1), hits,
                            max(b.get("level", 1), it.get("level", 1)), max(b.get("ring", 0), it.get("ring", 0)), feed_words(b, f),
                            {"vs": dict(b.get("vs", {}), **f.get("vs", {})), "counter": b.get("counter", "")}))
        elif b.get("kind") == "trap":
            out.append(("trap:" + k, b["displayName"], "Buildings/" + k, None, b["damageKind"], b["damage"], 0, "g",
                        b.get("level", 1), b.get("ring", 0), b.get("what", ""), {"vs": b.get("vs", {}), "counter": b.get("counter", "")}))
    barracks = buildings.get("barracks", {})
    for k, u in units.items():
        w = ["range %s m" % m(u["range"])] + (["blocks the road"] if u.get("blocks") else []) + ["made at the barracks"]
        out.append((k, u["displayName"], "Units/" + k, None, u["damageKind"], u["damage"], u["attacksPerSecond"],
                    "g" + ("a" if u.get("hitsAir") else ""), barracks.get("level", 1), max(u.get("ring", 0), barracks.get("ring", 0)), ", ".join(w),
                    {"vs": u.get("vs", {}), "counter": u.get("counter", "")}))
    if hero:
        out.append(("hero_bow", "Hero's bow", "Tech/hunters_bow", None, hero["bowDamageKind"], hero["bowDamage"],
                    hero["bowShotsPerSecond"], "ga", 1, 0, "range %s m" % m(hero["bowRange"]), {"vs": hero.get("vs", {}), "counter": hero.get("counter", "")}))
        out.append(("hero_sword", "Hero's sword", "SWORD", None, hero["swordDamageKind"], hero["swordDamage"],
                    hero["swordHitsPerSecond"], "g", 1, 0, "a %s degree swing, range %s m, holds the enemy %s s"
                    % (m(hero["swordArcDegrees"]), m(hero["swordRange"]), m(hero["swordStaggerSeconds"])), {"vs": hero.get("vs", {}), "counter": hero.get("counter", "")}))
    return out


def walls():
    """The walls and gates from buildings.json walls: id, name, icon, level, words (life and content's own sentence)."""
    return [(k, w["displayName"], "Buildings/" + k, w.get("level", 1), "%d life. %s" % (w["hp"], w.get("what", "")))
            for k, w in read("buildings.json").get("walls", {}).items() if isinstance(w, dict) and "hp" in w]


KIND_WORD = {"physical": "plain hits", "pierce": "piercing", "fire": "fire", "frost": "frost", "lightning": "lightning",
             "rock": "rocks", "holy": "light"}
TARGET_WORD = {"hearthfire": "your fire", "extractor": "camps and mines", "units": "your soldiers",
               "nearest_building": "the nearest building", "tower_or_refiner": "towers and workshops"}

def content_waves():
    """With no save yet the page starts from the waves the game plays today: content/maps/abbey.json, one row per night."""
    out = []
    for n in read("maps/abbey.json").get("waves", {}).get("nights", []):
        def rows(lst):
            return [{k: e[k] for k in ("enemy", "count", "hpScale", "groups", "secondsApart") if k in e} for e in lst]
        w = {"night": n["night"], "fire": n.get("fire", 2), "rift_a": rows(n.get("byRift", {}).get("rift_a", [])),
             "rift_b": rows(n.get("byRift", {}).get("rift_b", []))}
        if n.get("day"):
            w["day"] = {"rift_a": rows(n["day"].get("byRift", {}).get("rift_a", [])), "rift_b": rows(n["day"].get("byRift", {}).get("rift_b", []))}
        out.append(w)
    return out


# No real icon yet (16 Nov rule: "placeholder should be ?"): these show a "?" tile with their name, never another
# picture. The five boss icons landed in ui's dde0658; the sword still has no icon. Take a name out when ui says its
# rendered icon has landed.
NO_ICON = {"SWORD": "Sword", "Buildings/volley_tower": "Volley", "Buildings/stake_trap": "Stakes"}   # no game icon yet: a "?" tile with the name


def map_defaults():
    """Growth after the last hand made night and the moon calendar as the game plays them: content/maps/abbey.json
    "waves.afterLastNight" and "moons" (the sim's own keys; a full moon night is the enraged night). A save of the page
    that carries its own "growth" or "moons" wins over these."""
    abbey = read("maps/abbey.json")
    return abbey.get("waves", {}).get("afterLastNight", {}), abbey.get("moons", {})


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


def question_svg(name):
    svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><rect x="2" y="2" width="60" height="60" rx="10" '
           'fill="#2a2f3a" stroke="#94a3b8" stroke-width="2" stroke-dasharray="5 4"/>'
           '<text x="32" y="38" font-family="Arial,sans-serif" font-size="34" font-weight="700" fill="#e2e8f0" text-anchor="middle">?</text>'
           '<text x="32" y="55" font-family="Arial,sans-serif" font-size="%d" fill="#cbd5e1" text-anchor="middle">%s</text></svg>'
           % (10 if len(name) < 11 else 8, name))
    return "data:image/svg+xml;base64," + base64.b64encode(svg.encode()).decode()


ICON_MEMO = {}


def icon_cache(names):
    """Each icon cropped to what is drawn (many renders sit small in a big empty square), squared, 64 px, as text.
    Kept in memory per file and change time, so a page rebuilt on every open stays quick."""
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
        key = (n, src.stat().st_mtime)
        if key not in ICON_MEMO:
            im = Image.open(src).convert("RGBA")
            box = im.getchannel("A").point(lambda a: 255 if a > 24 else 0).getbbox() or (0, 0, im.width, im.height)
            im = im.crop(box)
            side = max(im.size) + 4
            sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
            sq.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
            sq = sq.resize((64, 64), Image.LANCZOS)
            buf = io.BytesIO()
            sq.save(buf, "PNG", optimize=True)
            ICON_MEMO[key] = "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()
        out[n] = ICON_MEMO[key]
    return out


def threat(e, runner_hp, nerf=1.0):
    """Estimate, not measured: how much of a fight one enemy is, in runners (its life over a runner's, from enemies.json)."""
    t = e["hp"] / float(runner_hp)
    if e.get("flies"):
        t *= 1.5
    if e.get("shield"):
        t *= 1.5
    t *= 1 + 0.15 * len(e.get("immune", []))
    return round(t * nerf, 2)


def enemy_card(key, e, boss, runner_hp=None):
    """One enemy as the pages show it. The words are content's own: its "what" and "special" sentences from
    enemies.json; the short lines after them only name fields content has, with content's numbers."""
    if runner_hp is None:
        runner_hp = read("enemies.json").get("runner", {}).get("hp", 30)
    special = [x for x in (e.get("what"), e.get("special")) if x]
    for k, w in (("ignitesOnTouch", "sets buildings on fire"), ("noStagger", "cannot be pushed back"), ("climbs", "climbs cliffs"),
                 ("shootsOverWalls", "shoots over walls"), ("ethereal", "a spirit: most weapons pass through")):
        if e.get(k):
            special.append(w)
    if e.get("freezesTowerSeconds"):
        special.append("freezes towers %s s" % m(e["freezesTowerSeconds"]))
    if e.get("chargeDamage"):
        special.append("charges for %d damage" % e["chargeDamage"])
    if e.get("breathEverySeconds"):
        special.append("breathes fire every %s s, %s tiles" % (m(e["breathEverySeconds"]), m(e.get("breathTiles", 0))))
    if e.get("dives"):
        special.append("dives on belts and steals %d items" % e["dives"]["takesItems"])
    if e.get("spawns"):
        special.append("makes a %s every %s s" % (e["spawns"].get("enemy", "runner").replace("_", " "), m(e["spawns"]["everySeconds"])))
    if e.get("onDeath"):
        special.append("drops %d %s when it dies" % (e["onDeath"]["count"], str(e["onDeath"].get("enemy", "runner")).replace("_", " ")))
    if e.get("smashEverySeconds"):
        special.append("smashes %d every %s s" % (e["smashDamage"], m(e["smashEverySeconds"])))
    if e.get("summonEverySeconds"):
        special.append("calls a boss every %s s" % m(e["summonEverySeconds"]))
    return {
        "key": key, "name": e["displayName"], "boss": boss, "hp": e["hp"], "speed": e["speed"],
        "dmg": e.get("damage", 0), "aps": e.get("attacksPerSecond", 0), "flies": bool(e.get("flies")),
        "shield": bool(e.get("shield")), "breaker": e.get("behaviour") == "breaker",
        "targets": TARGET_WORD.get(e.get("targets"), e.get("targets")), "ring": e.get("ring", 0),
        "immune": [KIND_WORD.get(k, k) for k in e.get("immune", [])],
        "weak": {KIND_WORD.get(k, k): v for k, v in e.get("weakTo", {}).items()},
        "resist": {KIND_WORD.get(k, k): v for k, v in e.get("resist", {}).items()},
        "special": special, "threat": threat(e, runner_hp),
        "cls": e.get("class", ""), "colour": e.get("colour", ""), "specialName": e.get("specialName", ""),
        "counter": e.get("counter", ""), "beats": e.get("beats", ""),
    }


def def_rows():
    """The defence rows as the pages read them (wave designer, cast, ideas), built from content at every call."""
    return [{"id": d[0], "name": d[1], "icon": d[2], "ammo": d[3], "kind": KIND_WORD.get(d[4], d[4]), "dps": round(d[5] * d[6], 1),
             "air": "a" in d[7], "ground": "g" in d[7], "level": d[8], "ring": d[9], "words": d[10],
             "vs": d[11]["vs"], "counter": d[11]["counter"]} for d in defs()]


def def_icons():
    return [d["icon"] for d in def_rows()] + [d["ammo"] for d in def_rows() if d["ammo"]]


def with_common(page):
    """Put the shared tooltip, sheet and card code (common.css, common.js) into a page template."""
    page = page.replace("/*COMMON_CSS*/", (HERE / "common.css").read_text())
    return page.replace("/*COMMON_JS*/", (HERE / "common.js").read_text())


def build():
    """The wave designer page, read fresh from content every time (serve.py calls this on every open)."""
    enemies = read("enemies.json")
    abbey = read("maps/abbey.json")
    runner_hp = enemies.get("runner", {}).get("hp", 30)
    plain, bosses = tray()
    cards = [enemy_card(k, enemies[k], False, runner_hp) for k in plain] + [enemy_card(k, enemies[k], True, runner_hp) for k in bosses]
    measured = read("counters-page.json")
    names = {c["key"] for c in cards}
    ids = {i for mm in measured.values() if isinstance(mm, dict) for i in mm.get("best", []) + mm.get("worst", [])}
    extra = [i.split("+") for i in ids if "+" in i]
    wl = walls()
    icon_names = (["Enemies/" + k for k in names] + def_icons() + [w[2] for w in wl]
                  + ["Buildings/" + t for t, _ in extra] + ["Items/" + a for _, a in extra])
    icons = icon_cache(sorted(set(icon_names)))
    data = {
        "cards": cards, "defs": def_rows(),
        "walls": [{"id": w[0], "name": w[1], "icon": w[2], "level": w[3], "words": w[4]} for w in wl],
        "icons": icons, "measured": measured, "maxRing": abbey.get("maxRing", 3),
        "proposal": content_waves(), "seasons": read("seasons.json"),
        "growthDefault": map_defaults()[0], "moonsDefault": map_defaults()[1],
        "moonForms": moon_forms(), "dayForm": day_form(),
        "examples": {"runnerHp": runner_hp, "oxHp": enemies.get("rift_ox", {}).get("hp")},
        # When each rift first sends enemies: abbey.json's opensNight.
        "rifts": [{"id": r["id"], "name": "Rift " + r["id"][-1].upper(), "where": "west" if r["id"] == "rift_a" else "south east",
                   "opens": r.get("opensNight", 0)} for r in abbey.get("rifts", [])],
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
