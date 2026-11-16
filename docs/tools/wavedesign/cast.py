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
# Problems seen by eye in the pictures that world's measuring does not catch (game design, 16 Nov). Remove a line when
# world's cast.json reports it in "off" or the picture is fixed.
LOOKS_WRONG = {"bone_hound": "looks wrong: the attack picture does not show it"}
# Notes in world's "off" that world says are wrong (16 Nov 17:38): these kinds are drawn in the crowd batch, so world's
# tool could not find them in the picture. Fixed for world's next run; drop a kind here once its "off" is clean.
FALSE_OFF = {"bone_archer": "not in the picture", "necromancer": "not in the picture"}
FULL = {"skull_colossus"}  # too tall for a cut square: shown as the whole picture
MAP_WORD = {"valley": "the valley", "abbey": "the abbey"}


def read(path):
    try:
        return json.loads(path.read_text())
    except (OSError, ValueError):
        return {}


FILE_KIND = {"hero_bow": "hero-bow", "hero_sword": "hero-sword"}  # world's file and row names for the hero


def shots(kind, big=False, centre=None):
    """URLs of the three pictures; the server cuts each to a square, 600 px for a boss, 380 for the rest, around the
    body's point world measured ("centre" in cast.json, pixels from the top left), else around the middle."""
    k = FILE_KIND.get(kind, kind)
    size = 900 if kind in FULL else 600 if big else 380
    out = {}
    for p in POSES:
        if not (SHOTS / ("%s-%s.png" % (k, p))).exists():
            out[p] = None
            continue
        url = "cast-img/%s-%s.png?s=%d" % (k, p, size)
        c = (centre or {}).get(p)
        if isinstance(c, list) and len(c) == 2:
            url += "&c=%d,%d" % (round(c[0]), round(c[1]))
        out[p] = url
    return out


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
    off = [x for x in (off if isinstance(off, list) else [off]) if FALSE_OFF.get(row.get("kind"), "\0") not in str(x)]
    warn += [str(x) for x in (off if isinstance(off, list) else [off]) if x]
    for key, word in (("drawn", "drawn as"), ("animation", "animation"), ("stand", "standing"), ("walk", "walking"),
                      ("attack", "attacking"), ("sentBy", "sent by")):
        v = row.get(key)
        if key in ("stand", "walk", "attack") and str(v).strip().lower() == "nothing drawn there":
            v = "height not measured (the crowd draws it in one batch); the picture shows it"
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
        said = " ".join(map(str, (world.get(kind) or {}).get("off") or [])).lower()
        if kind in LOOKS_WRONG and not ("lying" in said or "not in the picture" in said or "hidden" in said):
            warn.append(LOOKS_WRONG[kind])
            words.append(LOOKS_WRONG[kind])
        where = sends.get(kind)
        row = world.get(kind) or {}
        sent_world = row.get("sentBy") or ""
        sent_world = [x.strip() for x in (sent_world if isinstance(sent_world, list) else str(sent_world).split(",")) if x.strip()]
        sh = shots(kind, bool(enemies.get(kind, {}).get("boss")) or kind == "golem", row.get("centre"))
        people.append({"kind": kind, "name": name, "ours": kind in dict(OURS), "boss": bool(enemies.get(kind, {}).get("boss")),
                       "shots": sh, "sends": where if isinstance(where, dict) else None,
                       "noAttack": kind in world and not sh["attack"], "onlyIn": [m for m in sent_world if m not in MAP_WORD],
                       "notes": notes.get(kind, {}), "warn": warn, "world": words, "seen": kind in world})
    icon_names = (["Enemies/" + k for k in enemies] + [d[2] for d in build.DEFS] + [d[3] for d in build.DEFS if d[3]]
                  + ["Buildings/" + i.split("+")[0] for m in measured.values() if isinstance(m, dict) for i in m.get("best", []) + m.get("worst", []) if "+" in i]
                  + ["Items/" + i.split("+")[1] for m in measured.values() if isinstance(m, dict) for i in m.get("best", []) + m.get("worst", []) if "+" in i])
    data = {
        "cards": cards, "people": people, "measured": measured, "maxRing": 3, "mapWord": MAP_WORD,
        "defs": [{"id": d[0], "name": d[1], "icon": d[2], "ammo": d[3], "kind": build.KIND_WORD[d[4]], "dps": round(d[5] * d[6], 1),
                  "air": "a" in d[7], "ground": "g" in d[7], "level": d[8], "ring": d[9], "words": d[10]} for d in build.DEFS],
        "icons": build.icon_cache(sorted(set(icon_names))),
        "group": ["cast-img/%s" % f.name for f in sorted(SHOTS.glob("together-*.png"))]
                 or (["cast-img/all-together.png"] if (SHOTS / "all-together.png").exists() else []),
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
