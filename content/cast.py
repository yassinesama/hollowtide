"""Which playable map sends each enemy and boss, and from which night (16 Nov, for the cast page).

Reads each playable map's own waves (a map without them plays waves.json). An enemy counts when a night's rows or bosses
name it, when it roams by a rift, trickles by day, or is made by another (the rift mother's runners, the ox's runners on
death, the necromancer's summons): those carry the night the maker first comes, with a note.

Writes content/cast.json: {"runner": {"valley": 1, "abbey": 0}, "husk": {}, ...} and "_notes" per kind and map where it
does not come straight out of a night. An empty {} means no playable map sends it.
Run: python3 -I content/cast.py"""
import importlib.util
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("summons", os.path.join(HERE, "summons.py"))
SUMMONS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(SUMMONS)
PLAYABLE = ["valley", "abbey"]   # the maps he plays (16 Nov); add one here when it becomes playable


def load(name):
    with open(os.path.join(HERE, name)) as f:
        return json.load(f)


ENEMIES = load("enemies.json")
BASE = load("waves.json")


def rows(n):
    out = [r["enemy"] for r in n.get("perRift", []) + n.get("total", [])]
    out += [r["enemy"] for rs in n.get("byRift", {}).values() for r in rs]
    out += [n["boss"]] if n.get("boss") else []
    return out + [b["enemy"] for b in n.get("bosses", [])]


def made_by(kind):
    e = ENEMIES.get(kind, {})
    kids = []
    if e.get("spawns"):
        kids.append((e["spawns"]["enemy"], f"spawned by the {e['displayName'].lower()}"))
    if e.get("onDeath"):
        kids.append((e["onDeath"]["enemy"], f"comes out when the {e['displayName'].lower()} dies"))
    kids += [(k, f"summoned by the {e['displayName'].lower()}") for k in SUMMONS.names(e)]
    return kids


def main():
    cast = {k: {} for k in ENEMIES}
    notes = {}
    for mname in PLAYABLE:
        m = load(os.path.join("maps", mname + ".json"))
        w = m.get("waves", BASE)
        first = {}
        for n in sorted(w.get("nights", []), key=lambda n: n["night"]):
            for k in rows(n):
                first.setdefault(k, n["night"])
        start = min((n["night"] for n in w.get("nights", [])), default=1)   # the map's first night: roamers are out from the start
        for r in w.get("roamers", []):
            notes.setdefault(r["enemy"], {})[mname] = "roams by a rift from the start"
            first[r["enemy"]] = min(first.get(r["enemy"], 99), start)
        if w.get("day"):
            k = w["day"]["enemy"]
            notes.setdefault(k, {})[mname] = f"also trickles in by day from night {w['day'].get('fromNight', 1)}"
            first.setdefault(k, w["day"].get("fromNight", 1))
        todo = list(first)
        while todo:
            maker = todo.pop()
            for kid, how in made_by(maker):
                if kid not in first or first[kid] > first[maker]:
                    notes.setdefault(kid, {})[mname] = how + (f", night {first[maker]} on" if kid in first else "")
                    first[kid] = min(first.get(kid, 99), first[maker])
                    todo.append(kid)
        for k, night in first.items():
            if k in cast:
                cast[k][mname] = night
    out = dict(cast)
    out["_notes"] = notes
    out["_about"] = ("Night each playable map first sends the kind (0 is the abbey's opening night); {} means no playable map "
                     "sends it. Built by content/cast.py from the maps' waves, " + ", ".join(PLAYABLE) + ".")
    with open(os.path.join(HERE, "cast.json"), "w") as f:
        json.dump(out, f, indent=1)
        f.write("\n")
    print("never sent:", [k for k, v in cast.items() if not v])


if __name__ == "__main__":
    main()
