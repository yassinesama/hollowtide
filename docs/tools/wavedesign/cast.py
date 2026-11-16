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


def shots(kind):
    return {p: ("cast-img/%s-%s.png" % (kind, p)) if (SHOTS / ("%s-%s.png" % (kind, p))).exists() else None for p in POSES}


def world_notes(entry):
    """World's cast.json row, read loosely: any value that says stand-in, borrowed or wrong becomes a warning."""
    warn, words = [], []
    if not isinstance(entry, dict):
        return warn, words
    for k, v in entry.items():
        text = v if isinstance(v, str) else json.dumps(v)
        words.append("%s: %s" % (k, text))
        low = (k + " " + text).lower()
        if v and any(w in low for w in ("stand-in", "stand in", "standin", "borrow", "wrong", "missing", "placeholder")):
            if not (isinstance(v, bool) and not v) and text.lower() not in ("none", "null", "[]", "\"\"", "false", "own"):
                warn.append(text if isinstance(v, str) else k.replace("_", " "))
    return warn, words


def build_page():
    enemies = json.loads((build.CONTENT / "enemies.json").read_text())
    sends = read(build.CONTENT / "cast.json")
    notes = sends.get("_notes", {})
    world = read(SHOTS / "cast.json")
    world = world.get("kinds", world) if isinstance(world, dict) else {}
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
