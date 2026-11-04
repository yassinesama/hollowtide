"""Check the Hollowtide content files for broken references and for the counter matrix in DESIGN.md section 4.

Usage: python3 -I check.py <content folder>

This is shift-content's own quick check, run before every commit. It does not replace the schema test
that shift-sim keeps in sim-tests (dotnet test); it checks the game rules the schema cannot see:
every item named anywhere exists, every enemy in a wave exists, every recipe makes a known thing,
and for each enemy the towers DESIGN.md says it "dies to" really hurt it, and the ones it "shrugs off"
really do nothing (immune or cannot reach it). It also prints the clean rates per minute.
"""

import json
import os
import sys

DAMAGE_KINDS = {"physical", "pierce", "fire", "frost", "lightning", "holy", "rock"}

# DESIGN.md section 4, written as (tower, feed item) pairs. "dies" must do at least 1.5x damage
# (a weakness), "shrugs" must do nothing (immune, or the tower cannot hit it at all).
MATRIX = {
    "runner": {
        "dies": [("arrow_tower", "arrow"), ("frost_tower", "lapis"), ("flame_tower", "coal")],
        "shrugs": [],
    },
    "bat": {
        "dies": [("arrow_tower", "arrow"), ("tesla_tower", "copper")],
        "shrugs": [("catapult", "stone"), ("frost_tower", "lapis")],
    },
    "fire_elemental": {
        "dies": [("frost_tower", "lapis"), ("catapult", "ice_pot")],
        "shrugs": [("flame_tower", "coal"), ("arrow_tower", "fire_arrow")],
    },
    "husk": {
        "dies": [("tesla_tower", "copper"), ("catapult", "stone"), ("arrow_tower", "iron_arrow")],
        "shrugs": [("arrow_tower", "arrow"), ("flame_tower", "coal")],
    },
    "ice_elemental": {
        "dies": [("flame_tower", "coal"), ("arrow_tower", "fire_arrow")],
        "shrugs": [("frost_tower", "lapis")],
    },
    "ghost": {
        # Only fire and light hurt a ghost; fire arrows are the ring 1 answer next to the flame tower.
        "dies": [("holy_tower", "silver"), ("flame_tower", "coal"), ("arrow_tower", "fire_arrow")],
        "shrugs": [("arrow_tower", "arrow"), ("arrow_tower", "iron_arrow"), ("catapult", "stone"), ("tesla_tower", "copper")],
    },
    "golem": {
        "dies": [("catapult", "stone"), ("tesla_tower", "copper")],
        "shrugs": [("arrow_tower", "arrow"), ("flame_tower", "coal"), ("frost_tower", "lapis")],
    },
    "rift_mother": {
        # catapult and holy are the real answers; flame and frost must still hurt her fully, since a ring 1 build has nothing else.
        "dies": [("catapult", "stone"), ("holy_tower", "silver"), ("flame_tower", "coal"), ("frost_tower", "lapis")],
        "shrugs": [],
    },
}


def load(folder, name):
    with open(os.path.join(folder, name)) as f:
        return json.load(f)


def multiplier(enemy, kind):
    """Damage taken per point dealt. resist is the share removed (0.25 takes 75 percent), the way the sim reads it."""
    if kind in enemy["immune"]:
        return 0.0
    return max(0.0, 1.0 - enemy["resist"].get(kind, 0.0)) * enemy["weakTo"].get(kind, 1.0)


def inside(poly, x, y):
    """Point in polygon, the even-odd rule."""
    hit = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            hit = not hit
        j = i
    return hit


def check_mountains(m, mname, errors):
    """Mountains: solid rock, far from the fire, nothing placed in them, and every rift still has a way to the fire,
    in summer (water solid) and in winter (water frozen). Walked on a 1 m grid."""
    rocks = [r["polygon"] for r in m.get("mountains", [])]
    if not rocks:
        return
    for r in m["mountains"]:
        if r.get("passable", False):
            errors.append(f"{mname} mountain {r['id']}: passable must be false")
    fx, fy = m["hearthfire"]["pos"]
    for r in m["mountains"]:
        for x, y in r["polygon"]:
            if (x - fx) ** 2 + (y - fy) ** 2 < 40 ** 2:
                errors.append(f"{mname} mountain {r['id']}: corner ({x}, {y}) is closer than 40 m to the fire")
    things = [(f"node {n['id']}", n["pos"]) for n in m["nodes"]] + [(f"rift {r['id']}", r["pos"]) for r in m["rifts"]]
    things += [(f"ruin {r['id']}", r["pos"]) for r in m.get("ruins", [])]
    for what, (x, y) in things:
        if any(inside(p, x, y) for p in rocks):
            errors.append(f"{mname}: {what} is inside a mountain")
    hw, hh = m["width"] / 2, m["height"] / 2
    lakes = [w["polygon"] for w in m.get("water", [])]
    for season, solid in (("summer", rocks + lakes), ("winter", rocks)):
        open_cells = {(x, y) for x in range(int(-hw), int(hw) + 1) for y in range(int(-hh), int(hh) + 1)
                      if not any(inside(p, x + 0.01, y + 0.01) for p in solid)}
        start = (round(fx), round(fy))
        seen, todo = {start}, [start]
        while todo:
            x, y = todo.pop()
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in open_cells and n not in seen:
                    seen.add(n)
                    todo.append(n)
        for r in m["rifts"]:
            if (round(r["pos"][0]), round(r["pos"][1])) not in seen:
                errors.append(f"{mname}: rift {r['id']} has no way to the fire in {season}")


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
    items = load(folder, "items.json")
    buildings = load(folder, "buildings.json")
    enemies = load(folder, "enemies.json")
    units = load(folder, "units.json")
    waves = load(folder, "waves.json")
    load(folder, "seasons.json")
    load(folder, "hero.json")
    load(folder, "limits.json")
    first = load(folder, os.path.join("maps", "first.json"))
    errors = []

    def need_item(name, where):
        if name not in items:
            errors.append(f"{where}: unknown item {name}")

    for bname, b in buildings.items():
        for k in b.get("cost", {}):
            need_item(k, f"{bname} cost")
        for k in b.get("costPerMetre", {}):
            need_item(k, f"{bname} costPerMetre")
        for item, feed in b.get("feeds", {}).items():
            need_item(item, f"{bname} feed")
            if feed["damageKind"] not in DAMAGE_KINDS:
                errors.append(f"{bname} feed {item}: unknown damage kind {feed['damageKind']}")
        for r in b.get("recipes", []):
            for k in r["in"]:
                need_item(k, f"{bname} recipe in")
            for k in r.get("out", {}):
                need_item(k, f"{bname} recipe out")
            if "unit" in r and r["unit"] not in units:
                errors.append(f"{bname}: unknown unit {r['unit']}")
    # Every building, belt piece, splitter and wall can be hit, so each needs hp; every enemy needs a damage.
    for bname, b in buildings.items():
        if bname != "walls" and not b.get("hp", 0) > 0:
            errors.append(f"{bname}: no hp")
    for wname, wall in buildings["walls"].items():
        if not wall.get("hp", 0) > 0:
            errors.append(f"wall {wname}: no hp")
    # behaviour: a walker goes around and only hits what fully blocks it; a breaker smashes the nearest wall or building on its way.
    for ename, e in enemies.items():
        if "damage" not in e:
            errors.append(f"{ename}: no damage")
        if e.get("behaviour") not in ("walker", "breaker"):
            errors.append(f"{ename}: behaviour must be walker or breaker")
    # Every building and wall has a plain name and a one line "what" for the bar and the tooltip.
    for bname, b in list(buildings.items()) + [(f"wall {k}", w) for k, w in buildings["walls"].items()]:
        if bname == "walls":
            continue
        for field in ("displayName", "what"):
            if not b.get(field):
                errors.append(f"{bname}: no {field}")
    # Every building says where belts plug in: "inputs" and "outputs" are lists of sides at rotation 0 (empty allowed).
    # Belts, the belt fork (a point, not a box) and walls have no sides.
    for bname, b in buildings.items():
        if bname in ("walls", "belt", "splitter"):
            continue
        for field in ("inputs", "outputs"):
            sides = b.get(field)
            if not isinstance(sides, list):
                errors.append(f"{bname}: no {field} list")
            elif any(s not in ("north", "east", "south", "west") for s in sides) or len(set(sides)) != len(sides):
                errors.append(f"{bname}: {field} must be distinct sides out of north, east, south, west")
        if b.get("kind") == "tower" and b.get("outputs"):
            errors.append(f"{bname}: a tower gives nothing out")
    # Every status effect carries its own numbers (shift-sim's field names), so nothing rests on a hidden default.
    need = {"burn": ["burnDamagePerSecond", "burnSeconds"], "slow": ["slowFactor", "slowSeconds"],
            "freeze": ["freezeSeconds"], "stun": ["stunSeconds"]}
    rows = [(f"{bn} feed {it}", f) for bn, b in buildings.items() if isinstance(b, dict) for it, f in b.get("feeds", {}).items()]
    rows += [(f"unit {un}", u) for un, u in units.items()]
    for where, row in rows:
        for field in need.get(row.get("effect"), []):
            if field not in row:
                errors.append(f"{where}: effect {row['effect']} needs {field}")
    for ename, e in enemies.items():
        if e.get("ignitesOnTouch") and "burnPerSecondOnBuildings" not in e:
            errors.append(f"{ename}: ignitesOnTouch needs burnPerSecondOnBuildings")
    # A tower with several feeds says which one it fires first; the list must name exactly its feeds.
    for bname, b in buildings.items():
        feeds = b.get("feeds", {}) if isinstance(b, dict) else {}
        if len(feeds) > 1 and sorted(b.get("feedPriority", [])) != sorted(feeds):
            errors.append(f"{bname}: feedPriority must list exactly its feeds {sorted(feeds)}")
    if not buildings["hearthfire"].get("healPerSecondByDay", 0) > 0:
        errors.append("hearthfire: no healPerSecondByDay")
    for wname, wall in buildings["walls"].items():
        for k in list(wall.get("cost", {})) + list(wall.get("costPerMetre", {})):
            need_item(k, f"wall {wname}")

    for ename, e in enemies.items():
        for k in list(e["resist"]) + e["immune"] + list(e["weakTo"]):
            if k not in DAMAGE_KINDS:
                errors.append(f"{ename}: unknown damage kind {k}")
        if "spawns" in e and e["spawns"]["enemy"] not in enemies:
            errors.append(f"{ename}: spawns unknown enemy")

    for night in waves["nights"]:
        for row in night["perRift"]:
            if row["enemy"] not in enemies:
                errors.append(f"night {night['night']}: unknown enemy {row['enemy']}")
        if "boss" in night and night["boss"] not in enemies:
            errors.append(f"night {night['night']}: unknown boss")
        if "bossRift" in night and not 0 <= night["bossRift"] < len(first["rifts"]):
            errors.append(f"night {night['night']}: bossRift out of range")

    node_items = {"woods": "wood", "quarry": "stone", "iron": "iron_ore", "coal": "coal",
                  "copper": "copper", "lapis": "lapis", "silver": "silver"}
    for n in first["nodes"]:
        if n["kind"] not in node_items:
            errors.append(f"map node {n['id']}: unknown kind {n['kind']}")
        if n.get("purity") not in (0.5, 1.0, 2.0):
            errors.append(f"map node {n['id']}: purity must be 0.5, 1 or 2")

    for mname in sorted(os.listdir(os.path.join(folder, "maps"))):
        if mname.endswith(".json"):
            check_mountains(load(folder, os.path.join("maps", mname)), mname, errors)

    # The counter matrix.
    print("Counter matrix (damage multiplier, 0 means nothing happens):")
    for ename, rows in MATRIX.items():
        e = enemies[ename]
        for verdict in ("dies", "shrugs"):
            for tower, feed_item in rows[verdict]:
                t = buildings[tower]
                feed = t["feeds"][feed_item]
                reach = t["hitsAir"] or not e["flies"]
                m = multiplier(e, feed["damageKind"]) if reach else 0.0
                ok = m >= 1.5 if verdict == "dies" else m == 0.0
                if verdict == "dies" and ename == "rift_mother":
                    ok = m >= 1.0
                mark = "ok " if ok else "BAD"
                print(f"  {mark} {ename:15s} {verdict:6s} {tower}+{feed_item}: x{m:g}{'' if reach else ' (cannot reach)'}")
                if not ok:
                    errors.append(f"matrix: {ename} {verdict} {tower}+{feed_item} gives x{m:g}")

    # Clean rates, items per minute.
    print("Rates per minute at normal purity:")
    print(f"  drill makes {60 / buildings['drill']['secondsPerItem']:g}")
    belt = buildings["belt"]
    print(f"  a belt carries {60 * belt['speed'] / belt['spacing']:g}")
    for rname in ("forge", "fletcher", "kiln", "pot_maker"):
        for r in buildings[rname]["recipes"]:
            ins = ", ".join(f"{60 * v / r['seconds']:g} {k}" for k, v in r["in"].items())
            outs = ", ".join(f"{60 * v / r['seconds']:g} {k}" for k, v in r["out"].items())
            print(f"  {rname}: eats {ins}, makes {outs}")
    for tname, t in buildings.items():
        if t.get("kind") == "tower":
            eats = ", ".join(f"{60 * f['shotsPerSecond']:g} {k}" for k, f in t["feeds"].items())
            print(f"  {tname} at full fire eats {eats}")

    if errors:
        print(f"\n{len(errors)} problem(s):")
        for e in errors:
            print("  " + e)
        sys.exit(1)
    print("\nall content checks passed")


if __name__ == "__main__":
    main()
