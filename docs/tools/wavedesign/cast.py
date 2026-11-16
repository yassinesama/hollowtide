#!/usr/bin/env python3
"""Build docs/cast.html, every character in one page: enemies, bosses and your side (asked 16 Nov 2026).

Usage: cast.py [<output html>]
Pictures come from the built game, taken by shift-world: unity/Logs/cast/<kind>-stand.png, -walk.png, -attack.png,
all-together.png, with cast.json (own model or stand-in, own animation or borrowed, what looks wrong). They are not
embedded: serve.py serves them at cast-img/<file>, so the page is opened from make waves. A picture that is not there
shows a "?" tile. Which map sends each kind from which night comes from content/cast.json (shift-content). Stats and
counters reuse the wave designer's data (build.py) and its shared tooltip and sheet code (common.js, common.css).
"""
import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build  # noqa: E402

ROOT = build.ROOT
SHOTS = ROOT / "unity/Logs/cast"
OURS = [("hero_bow", "Hero with the bow"), ("hero_sword", "Hero with the sword"), ("archer", "Archer"), ("knight", "Knight"),
        ("pyromancer", "Fire mage")]
POSES = ("stand", "walk", "attack")
MAP_WORD = {"valley": "the valley", "abbey": "the abbey"}


def read(path):
    try:
        return json.loads(path.read_text())
    except (OSError, ValueError):
        return {}


FILE_KIND = {"hero_bow": "hero-bow", "hero_sword": "hero-sword"}  # world's file and row names for the hero


def shots(kind):
    k = FILE_KIND.get(kind, kind)
    return {p: ("cast-img/%s-%s.png" % (k, p)) if (SHOTS / ("%s-%s.png" % (k, p))).exists() else None for p in POSES}


def world_notes(row):
    """World's cast.json row (16 Nov shape): drawn, animation, stand, walk, attack, off (a list of problems), sentBy.
    A stand-in model, a borrowed animation and every entry of "off" become amber warnings on the card."""
    warn, words = [], []
    if not isinstance(row, dict):
        return warn, words
    drawn, anim = str(row.get("drawn") or ""), str(row.get("animation") or "")
    if "stand-in" in drawn.lower() or "stand in" in drawn.lower():
        warn.append("stand-in model")
    if "borrow" in anim.lower():
        warn.append("borrowed animation")
    off = row.get("off") or []
    warn += [str(x) for x in (off if isinstance(off, list) else [off]) if x]
    for key, word in (("drawn", "drawn as"), ("animation", "animation"), ("stand", "standing"), ("walk", "walking"),
                      ("attack", "attacking"), ("sentBy", "sent by")):
        v = row.get(key)
        if v not in (None, "", []):
            words.append("%s: %s" % (word, ", ".join(map(str, v)) if isinstance(v, list) else v))
    for x in (off if isinstance(off, list) else [off]):
        if x:
            words.append("looks wrong: %s" % x)
    return warn, words


def build_page():
    enemies = json.loads((build.CONTENT / "enemies.json").read_text())
    sends = read(build.CONTENT / "cast.json")
    notes = sends.get("_notes", {})
    sheet = read(SHOTS / "cast.json")
    rows = sheet.get("kinds", []) if isinstance(sheet, dict) else []
    world = {str(r.get("kind", "")).replace("-", "_"): r for r in rows if isinstance(r, dict)} if isinstance(rows, list) else {}
    cards = [build.enemy_card(k, e, bool(e.get("boss"))) for k, e in enemies.items()]
    measured = read(build.COUNTERS)
    people = []
    for kind, name in [(k, enemies[k]["displayName"]) for k in enemies] + OURS:
        warn, words = world_notes(world.get(kind))
        where = sends.get(kind)
        people.append({"kind": kind, "name": name, "ours": kind in dict(OURS), "boss": bool(enemies.get(kind, {}).get("boss")),
                       "shots": shots(kind), "sends": where if isinstance(where, dict) else None,
                       "notes": notes.get(kind, {}), "warn": warn, "world": words, "seen": kind in world})
    icon_names = (["Enemies/" + k for k in enemies] + [d[2] for d in build.DEFS] + [d[3] for d in build.DEFS if d[3]]
                  + ["Buildings/" + i.split("+")[0] for m in measured.values() if isinstance(m, dict) for i in m.get("best", []) + m.get("worst", []) if "+" in i]
                  + ["Items/" + i.split("+")[1] for m in measured.values() if isinstance(m, dict) for i in m.get("best", []) + m.get("worst", []) if "+" in i])
    data = {
        "cards": cards, "people": people, "measured": measured, "maxRing": 3, "mapWord": MAP_WORD,
        "defs": [{"id": d[0], "name": d[1], "icon": d[2], "ammo": d[3], "kind": build.KIND_WORD[d[4]], "dps": round(d[5] * d[6], 1),
                  "air": "a" in d[7], "ground": "g" in d[7], "level": d[8], "ring": d[9], "words": d[10]} for d in build.DEFS],
        "icons": build.icon_cache(sorted(set(icon_names))),
        "group": "cast-img/all-together.png" if (SHOTS / "all-together.png").exists() else None,
        "worldSeen": bool(world), "question": build.question_svg("no picture"),
        "shotFrom": "Flyers are pictured from 10 m, everyone else from 16 m." if world else "",
        "build": sheet.get("build") if isinstance(sheet, dict) else None, "written": sheet.get("written") if isinstance(sheet, dict) else None,
    }
    page = build.with_common((HERE / "cast_page.html").read_text())
    page = page.replace("/*DATA*/", json.dumps(data, separators=(",", ":")))
    for bad in ("—", "–"):
        assert bad not in page, bad
    return page


def main():
    out = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "docs/cast.html"
    s = build_page()
    out.write_text(s)
    print("wrote", out, len(s) // 1024, "KB")


if __name__ == "__main__":
    main()
