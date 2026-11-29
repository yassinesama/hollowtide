"""Pure economy numbers: what the towers eat, what a kill costs in wood, what a night needs against what the camps make (25 Nov, his words:
"I just want pure ideal economy numbers to have an idea").

Every number comes from the content rows; none is typed here. Where a rule lives only in sim/ (not in a row) the comment names the file and
line, and the tables print it under "not a row". No map positions: the abbey map file is read only for its waves, moons and tree purity.
A field the game's loader needs (Need() in sim/Game/Content.Need.cs) is needed here too: missing, the calculator stops and names it. A field
the loader reads with a default of its own (J.F(row, key, default) in sim/Game/Content.cs) gets that same default here, with its line; the
list is RULE_DEFAULTS below. To try a number, change a row with --set; never type it here.

Usage (from the repo root):
  python3 -I content/economy.py                                  the four tables on today's rows (content/)
  python3 -I content/economy.py --content unity/build/content-export/content-b41e48cf
  python3 -I content/economy.py --set buildings.ballista_mast.feeds.wood.shotsPerItem=1 --set enemies.husk.hp=450
  python3 -I content/economy.py --base arrow_tower=29,volley_tower=19,ballista_mast=15,camps=7,unloaders=0,belts=0
  python3 -I content/economy.py --item stone_arrow --mines 2 --rocks 2x150 --armour armoured=3   wood AND stone per item, per kill, per night
  python3 -I content/economy.py --check                          the three checks against run A (needs tmp/economy/campprobe.log and
                                                                  tmp/wood-experiments/logs/A1.log, both made by feed-the-towers-map)
Other knobs: --fire 1,1,2,2,2,2,2,2,3 (fire level per night), --trees N (trees in a camp's reach), --tech id,id (bought tech),
--tail S (seconds a night lasts after its last group comes out), --share 0.25,0.5,1 (firing share for table 4), --map abbey.
"""
import argparse
import json
import math
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# Rules that live only in sim/, named once here so every table can print them.
NOT_A_ROW = [
    "A hit is damage x the shot's vs for the monster's class (the feed's own vs, else the tower's), minus armour only for physical shots "
    "without effect pierce, times the monster's share from towers: sim/Core/World.Towers.cs line 591 to 608, sim/Game/Content.cs line 820 and 1136.",
    "One item opens shotsPerItem shots; a store (storeMax) is counted in shots and an item is refused when its shots would not fit: "
    "sim/Core/World.Towers.cs line 76 to 78, sim/Core/World.Belts.cs line 202 and 233.",
    "Reload is 1 / (shotsPerSecond x tier rateScale), times the reload tech: sim/Core/World.Towers.cs line 91.",
    "A camp cuts purity / secondsPerItem of the tree row (nodes.json) per second while the tree has 1 or more left; the mine speed tech does "
    "not touch camps: sim/Core/World.Belts.cs line 34.",
    "A tree grows back regrowPerSecond x the season's regrowMultiplier x the regrow tech, once a second, up to maxAmount: "
    "sim/Core/World.Structures.cs line 861, sim/Game/Sim.cs line 679.",
    "Season of night n (and of the day before it): (n - 1) // nightsPerSeason, the last season kept after the list: sim/Game/Sim.cs line 629 to 633.",
    "The day before night n lasts daySecondsByNight[n - 1] (rules 108): sim/Game/Sim.cs line 518, sim/Game/GameSettings.cs line 33.",
    "A night ends when its last monster is dead (rules 19), the cap at most: sim/Game/Sim.cs line 520 and 533. Its length here is the last "
    "group's delay plus --tail seconds, a stand in, not a row.",
    "A monster's life: row hp x nightlyStrength^(n-1) x limits enemyHpScale x its form's hp (a full or blood moon) x the boss's hpScale: "
    "sim/Core/World.cs line 1156 to 1158, sim/Game/Sim.cs line 372 and 1197.",
    "A day row with everySeconds is a trickle: count every everySeconds from its start to 15 s before the day ends: "
    "sim/Game/Sim.NightTrials.cs line 95 and 106 to 111.",
    "A belt moves speed x the season's beltSpeedScale x the belt tech metres a second, one item per spacing: sim/Core/World.Belts.cs line 316.",
]

LEFT_OUT = [
    "a rift mother's runners (one every spawns.everySeconds while it lives: depends on how long it lives)",
    "the necromancer's raised dead and summons",
    "shields (a shield husk takes shield.frontTakes from its front, backTakes from behind; counted here as a plain hit)",
    "splash, cone, chain and pierce: every number is one target, so a volley or a pierce bolt does better in a crowd than shown",
    "a tower's tier and tech unless --tech or --tier says so",
    "the hero, units, walls and traps",
]


# ----- loading -----

# Where the game's loader gives a field a default of its own, the same default, with the line that says it: {field: (defaults, where)}.
# Every other field is needed (need()). --self-check refuses a row read here whose default is not listed (a number that would hide a
# missing row). A field with two defaults has two readers in the rules (a wave row's count 0, a death's kin count 1).
RULE_DEFAULTS = {
    "strength": ((0,), "night row, 0 none (times 1): sim/Game/Content.Waves.cs line 78"),
    "damageScale": ((1,), "tower tier: sim/Game/Content.cs line 687"),
    "rateScale": ((1,), "tower tier: sim/Game/Content.cs line 687"),
    "stockScale": ((0,), "tower tier, 0 the plain store: sim/Game/Content.cs line 688"),
    "damage": ((1, 5), "feed 1: sim/Game/Content.cs line 1108; unit 5: line 522"),
    "attacksPerSecond": ((1,), "unit: sim/Game/Content.cs line 522"),
    "keepApartTiles": ((0,), "monster, 0 none: sim/Game/Content.cs line 389"),
    "domeRadiusTiles": ((0,), "monster, 0 no dome: sim/Game/Content.cs line 384"),
    "domeCapacity": ((0,), "monster: sim/Game/Content.cs line 384"),
    "domeGatherTiles": ((0,), "monster, 0 three times the radius: sim/Game/Content.cs line 384 and 385"),
    "fromLevel": ((0,), "garrison entry, 0 any fire level: sim/Game/Content.Garrison.cs line 35"),
    "seconds": ((1,), "refiner recipe: sim/Game/Content.cs line 1142"),
    "shotsPerSecond": ((1,), "feed: sim/Game/Content.cs line 1108"),
    "shotsPerItem": ((1,), "feed, at least 1: sim/Game/Content.cs line 1113"),
    "storeMax": ((0,), "feed, 0 a hopper: sim/Game/Content.cs line 1113"),
    "hopperMax": ((10,), "building: sim/Game/Content.cs line 704"),
    "tiles": ((1,), "building: sim/Game/Content.cs line 703"),
    "workRadius": ((0,), "building: sim/Game/Content.cs line 706"),
    "secondsPerItem": ((1,), "building, and a node's when it writes none: sim/Game/Content.cs line 303 and 706"),
    "ring": ((1,), "building, monster, item: sim/Game/Content.cs line 284, 355 and 702"),
    "level": ((1,), "building, item: sim/Game/Content.cs line 289 and 710"),
    "hp": ((10, 1, 100), "monster 10: sim/Game/Content.cs line 358; an enemyForms form 1: line 324; a wall 100: line 632"),
    "size": ((0.8,), "monster, tiles across: sim/Game/Content.cs line 360"),
    "splashRadius": ((0,), "feed: sim/Game/Content.cs line 1110"),
    "chain": ((0,), "feed: sim/Game/Content.cs line 1111"),
    "maxAttackersPerEdge": ((0,), "wall, 0 no limit: sim/Game/Content.cs line 634"),
    "bowDamage": ((10,), "hero: sim/Game/Content.cs line 551"),
    "bowShotsPerSecond": ((1,), "hero: sim/Game/Content.cs line 551"),
    "stackMax": ((10,), "hero: sim/Game/Content.cs line 549"),
    "speed": ((3,), "monster: sim/Game/Content.cs line 358"),
    "armor": ((0,), "monster: sim/Game/Content.cs line 359"),
    "towers": ((1,), "a monster's takes: sim/Core/Tables.cs line 245"),
    "count": ((0, 1), "wave row 0: sim/Game/Content.cs line 1030; onDeath 1: line 452"),
    "groups": ((1,), "wave row: sim/Game/Content.cs line 1030"),
    "secondsApart": ((0,), "wave row: sim/Game/Content.cs line 1030"),
    "delaySeconds": ((0,), "wave row: sim/Game/Content.cs line 1030"),
    "hpScale": ((1,), "boss: sim/Game/Content.cs line 1005"),
    "nightlyStrength": ((1,), "waves.json, the map's falling back to it: sim/Game/Content.cs line 243 and 924"),
    "minesPerDeposit": ((4,), "limits.json: sim/Game/Content.cs line 318"),
    "regrowPerSecond": ((0,), "node: sim/Game/Content.cs line 302"),
    "maxAmount": ((0,), "node: sim/Game/Content.cs line 302"),
    "amount": ((100,), "map node: sim/Game/MapData.cs line 276"),
    "purity": ((1,), "map node: sim/Game/MapData.cs line 276"),
    "nightsPerSeason": ((3,), "seasons.json: sim/Game/Content.cs line 849"),
    "dayScale": ((1,), "season: sim/Game/Content.cs line 865"),
    "beltSpeedScale": ((1,), "season: sim/Game/Content.cs line 866"),
}
# Counts in --base (what a base holds), not rows: 0 when the base does not say.
BASE_KEYS = {"camps", "belt_camps", "unloaders", "belts", "lanes", "mines"}
# Read with a default that is a rule of its own, written beside the read (not a plain number): a season's regrowMultiplier (1 with
# woodsRegrow, else 0: sim/Game/Content.cs line 867), a feed's damageKind (physical), daySecondsAfterList (repeat), a map's maxRing (none).


def need(row, key, where):
    """A field the game's loader needs (Need() in sim/Game/Content.Need.cs): missing, stop and name it, as the game would."""
    if not isinstance(row, dict) or row.get(key) is None:
        raise SystemExit(f"{where}: no \"{key}\" (the game needs it to load; give it in the row, or try one with --set)")
    return row[key]


# ----- roles: what the calculator does with each row, read from the row's own words -----

# His words, 27 Nov: adding one new building to our list must make it visible to the calculator; if no prediction can be worked out from
# its row, a test fails saying what is missing. A building row's role is the first line here whose "is" words the row has (a word with a
# value: that value; True: the word is there), never its name. "needs" are the words the calculator reads for that role. A new kind of
# building is a new line here, with what the calculator does with it (test_economy_coverage.py fails until it has one).
ROLES = [
    # (role, is, needs, what the calculator does with it)
    ("tower", {"kind": "tower"}, ["feeds", "range"], "shoots: damage per item eaten, the nights' kill and deliver answers"),
    ("trap", {"kind": "trap"}, ["damage", "charges"], "seen, not counted yet (LEFT_OUT: traps)"),
    ("gatherer", {"kind": "extractor"}, ["nodeKinds", "fewNodes"], "pumps items from map nodes; maxByLevel caps how many at a fire level"),
    ("refiner", {"kind": "refiner"}, ["recipes"], "turns items into others at its recipes' pace (refined_rates)"),
    ("store", {"kind": "storehouse"}, ["storeMax", "itemsPerSecond"], "keeps the day's stock (storeMax) and gives it out on a belt by night"),
    ("unloader", {"kind": "unloader"}, ["itemsPerSecond"], "puts items from the pile on the tower belt"),
    ("barracks", {"kind": "barracks"}, ["garrison"], "sends soldiers (garrison), fed by its fed item"),
    ("fire", {"kind": "hearthfire"}, ["levels"], "the goal: its level sets the gather limits and the garrison"),
    ("lookout", {"kind": "outpost"}, ["seesRiftWithin"], "sight only: adds no number"),
    ("belt piece", {"shape": "junction"}, [], "hands items on to the belts beside it (fed_by_belts follows it)"),
    ("belt", {"speed": True}, ["spacing"], "carries items: speed / spacing items a second a lane"),
    ("belt elevator", {"placement": "cliff"}, ["countsAsBeltTiles"], "carries a belt up or down a cliff at the belt's own speed: adds no number of its own"),
    ("watcher", {"watcher": True}, [], "a signal only: adds no number"),
]
WALL_ROLE = ("wall", ["hp"], "holds monsters at its edge (wall_hold)")


def role(b):
    """The calculator's role of a building row (ROLES), None when no line knows it."""
    if not isinstance(b, dict):
        return None
    for name, is_, _needs, _what in ROLES:
        if all((w in b) if v is True else b.get(w) == v for w, v in is_.items()):
            return name
    return None


def _role_words():
    return "; ".join(" and ".join(f"{w} {v}" if v is not True else w for w, v in is_.items()) + f" ({name})" for name, is_, _n, _w in ROLES)


def coverage(rows):
    """{(table, id): (role, missing)} for every building, wall, item and unit row: its role ("" when none) and what is missing, one plain line
    naming the word ("" when nothing is)."""
    B = {k: b for k, b in rows["buildings"].items() if isinstance(b, dict) and k != "walls" and not k.startswith("_") and not b.get("retired")}
    out = {}
    for tid, b in B.items():
        r = role(b)
        if r is None:
            out[("buildings", tid)] = ("", f"no calculator role: its kind {b.get('kind')!r} and its words match none of: {_role_words()} "
                                           f"(add a line to ROLES in content/economy.py)")
            continue
        needs = next(n for name, _i, n, _w in ROLES if name == r)
        miss = [w for w in needs if w not in b]
        out[("buildings", tid)] = (r, f"{r} but its row has no {', '.join(miss)}" if miss else "")
    for tid, w in rows["buildings"].get("walls", {}).items():
        if isinstance(w, dict) and not tid.startswith("_"):
            miss = [x for x in WALL_ROLE[1] if x not in w]
            out[("walls", tid)] = (WALL_ROLE[0], f"wall but its row has no {', '.join(miss)}" if miss else "")
    gathered = {rows["nodes"].get(nk, {}).get("item") for b in B.values() if role(b) == "gatherer" for nk in b.get("nodeKinds", [])}
    made = {i for b in B.values() if role(b) == "refiner" for r in b.get("recipes", []) for i in r.get("out", {})}
    ammo = {i for b in B.values() if role(b) == "tower" for i in b.get("feeds", {})}
    food = {(b.get("fed") or {}).get("item") for b in B.values() if role(b) == "barracks"}
    for tid, it in rows["items"].items():
        if not isinstance(it, dict) or tid.startswith("_") or it.get("retired"):
            continue
        uses = [u for u, s in (("ammo", ammo), ("food", food)) if tid in s]
        if it.get("junk"):
            out[("items", tid)] = ("junk", "")
        elif it.get("raw"):
            out[("items", tid)] = (", ".join(["raw"] + uses), "" if tid in gathered else
                                   f"raw, but no gatherer pumps it: no node row of nodes.json gives {tid} under a gatherer's nodeKinds")
        elif tid in made:
            out[("items", tid)] = (", ".join(["made"] + uses), "")
        elif tid in rows.get("given", {}):   # only a map's start pile has it: the calculator counts it as given, never made
            out[("items", tid)] = (", ".join([f"given by {', '.join(rows['given'][tid])}"] + uses), "")
        else:
            out[("items", tid)] = (", ".join(["made"] + uses), f"not raw, but no refiner recipe makes it (no recipe has {tid} in its out) "
                                   f"and no map's startPile gives it")
    sent = set()
    for b in B.values():
        if role(b) == "barracks":
            sent |= {g.get("unit") for g in b.get("garrison", [])}
            sent.add((b.get("ironArms") or {}).get("unit"))
    for tid, u in rows["units"].items():
        if isinstance(u, dict) and not tid.startswith("_") and not u.get("retired"):
            out[("units", tid)] = ("soldier", "" if tid in sent else "no barracks sends it: no garrison unit or ironArms unit names it")
    return out


def uncovered(rows):
    """One line per row the calculator cannot use, naming the row and the missing word ([] when every row is known)."""
    return [f"{t}.{tid}: {miss}" for (t, tid), (_r, miss) in coverage(rows).items() if miss]


def given_items(folder):
    """{item: [map names]} of the items some map's startPile gives (sim/Game/MapData.cs line 237), for an item no recipe makes."""
    out = {}
    maps = os.path.join(folder, "maps")
    for f in sorted(os.listdir(maps)) if os.path.isdir(maps) else []:
        if f.endswith(".json"):
            with open(os.path.join(maps, f)) as fh:
                pile = json.load(fh).get("startPile") or {}
            for it, n in pile.items():
                if n:
                    out.setdefault(it, []).append(f[:-5])
    return out


def gather_cap(b, fire_level):
    """How many of this gatherer may stand at this fire level: its maxByLevel at the level (past the list's end its last), None when the
    row has no cap: sim/Game/Sim.Bills.cs line 77 to 89 (rules 109)."""
    caps = b.get("maxByLevel")
    if not caps:
        return None
    return caps[min(max(1, fire_level), len(caps)) - 1]


def table_rows(folder, names):
    """The content tables of these names from folder, no map: {name: rows}, and "given" (the one table loader; things_check uses it)."""
    def j(name):
        with open(os.path.join(folder, name)) as f:
            return json.load(f)
    rows = {n: j(n + ".json") for n in names}
    rows["given"] = given_items(folder)
    return rows


def load_rows(folder, map_name):
    rows = table_rows(folder, ("buildings", "enemies", "items", "nodes", "seasons", "limits", "tech", "waves", "units", "hero"))
    with open(os.path.join(folder, "maps", map_name + ".json")) as f:
        rows["map"] = json.load(f)
    return rows


def self_check(folder, map_name):
    """--self-check, three checks; prints one line per problem, returns how many.
    1. Every row field read in economy.py and economy_time.py with a number default uses the rules' own default (RULE_DEFAULTS).
    2. A row changed in a copy of the content moves the tables with no edit here: the mine's node secondsPerItem halved, so what one mine
       digs a second doubles in the stone tables (S4).
    3. Every row has a calculator role (coverage)."""
    import ast
    import shutil
    import subprocess
    import tempfile
    bad = 0
    here = os.path.dirname(os.path.abspath(__file__))
    for f in ("economy.py", "economy_time.py"):
        tree = ast.parse(open(os.path.join(here, f)).read())
        for node in ast.walk(tree):
            if not (isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute) and node.func.attr == "get" and len(node.args) == 2):
                continue
            key, dflt = node.args
            if not (isinstance(key, ast.Constant) and isinstance(key.value, str) and isinstance(dflt, ast.Constant)
                    and isinstance(dflt.value, (int, float)) and not isinstance(dflt.value, bool)):
                continue
            ok = (key.value in BASE_KEYS and dflt.value == 0) or dflt.value in RULE_DEFAULTS.get(key.value, ((),))[0]
            if not ok:
                bad += 1
                print(f"content/{f} line {node.lineno}: \"{key.value}\" read with default {dflt.value}, not the rules' default "
                      f"({RULE_DEFAULTS[key.value][0] if key.value in RULE_DEFAULTS else 'none: the field is needed'})")
    rows = load_rows(folder, map_name)
    for line in uncovered(rows):   # 3. every building, wall, item and unit row has a role the calculator uses (ROLES)
        bad += 1
        print(line)
    mname, mine = next(iter(mine_rows(rows).items()))
    nk = mine["nodeKinds"][0]
    ore = rows["nodes"][nk]["item"]
    feed = next((it for t in rows["buildings"].values() if isinstance(t, dict) and role(t) == "tower" and not t.get("retired")
                 for it in t.get("feeds", {}) if ore in (raw_cost(rows, it) or {}) and it != ore), None)
    if feed is None:
        print(f"no tower feed is made of {ore}: the row change check has nothing to read")
        return bad + 1
    tmp = tempfile.mkdtemp(prefix="economy-check-")
    try:
        copy = os.path.join(tmp, "content")
        shutil.copytree(folder, copy, ignore=shutil.ignore_patterns("__pycache__", "his-bases*", "decor"))
        nodes = json.load(open(os.path.join(copy, "nodes.json")))
        before = nodes[nk].get("secondsPerItem") or mine.get("secondsPerItem", 1)
        nodes[nk]["secondsPerItem"] = before / 2
        json.dump(nodes, open(os.path.join(copy, "nodes.json"), "w"))

        def dig(content):
            out = subprocess.run([sys.executable, "-I", os.path.join(here, "economy.py"), "--content", content, "--map", map_name,
                                  "--item", feed, "--mines", "1"], capture_output=True, text=True)
            if out.returncode:
                raise SystemExit(out.stderr.strip())
            part = out.stdout.split("## S4.")[1]
            return float([ln for ln in part.split("\n") if ln.startswith("| ")][1].split("|")[3])   # the first season's row, under the header
        a, b = dig(folder), dig(copy)
        print(f"{nk} secondsPerItem {before:g} -> {before / 2:g} in a copy: one {mname} digs {a:g} -> {b:g} {ore} a second in S4 "
              f"({'moved, x' + format(b / a, '.2f') if a else 'nothing'}).")
        if not a or abs(b / a - 2) > 0.02:
            bad += 1
            print("the stone tables did not follow the row")
    finally:
        shutil.rmtree(tmp)
    return bad


def ready(rows):
    """After the --set changes: the numbers read once for every table (the armour floor)."""
    ARMOUR_MIN[0] = float(need(rows["limits"], ARMOUR_MIN_KEY, "limits.json"))


def set_path(rows, spec):
    """--set file.key.key=value: change one row for a what-if (value read as JSON when it can be)."""
    path, _, raw = spec.partition("=")
    try:
        value = json.loads(raw)
    except ValueError:
        value = raw
    keys = path.split(".")
    node = rows[keys[0]]
    for k in keys[1:-1]:
        node = node[k] if not isinstance(node, list) else node[int(k)]
    node[keys[-1]] = value


# ----- what an item costs in raw things -----

def raw_cost(rows, item, seen=()):
    """{raw item: amount} for one of item, through the refiner recipes (the first that makes it). None: nothing makes it."""
    it = rows["items"].get(item, {})
    if it.get("raw"):
        return {item: 1.0}
    if item in seen:
        return None
    for b in rows["buildings"].values():
        if not isinstance(b, dict) or role(b) != "refiner" or b.get("retired"):
            continue
        for rec in b.get("recipes", []):
            out = rec.get("out", {})
            if item not in out:
                continue
            total = {}
            for src, n in rec["in"].items():
                sub = raw_cost(rows, src, seen + (item,))
                if sub is None:
                    total = None
                    break
                for k, v in sub.items():
                    total[k] = total.get(k, 0) + v * n / out[item]
            if total is not None:
                return total
    return None


# ----- towers and hits -----

def tech_effects(rows, ids):
    eff = {}
    for t in rows["tech"].get("techs", rows["tech"]) if isinstance(rows["tech"], dict) else rows["tech"]:
        if t.get("id") in ids:
            eff.setdefault(t["effect"], []).append(t)
    return eff


def towers(rows, tech, tiers):
    """Every tower and feed with the numbers a shot really has (tier and tech applied)."""
    out = []
    for name, t in rows["buildings"].items():
        if not isinstance(t, dict) or role(t) != "tower" or t.get("retired"):
            continue
        tier = tiers.get(name, 0)
        tr = t.get("tiers", [])[tier - 1] if tier > 0 else {}
        dmg_scale = tr.get("damageScale", 1.0)
        rate_scale = tr.get("rateScale", 1.0)
        # sim/Game/Sim.Tech.cs line 129 to 139: the damage boosts of its family add up; the reload cuts take off the wait, never below
        # 0.05 of it (the rules' own floor there).
        add =sum(e["amount"] for e in tech.get("towerDamagePct", []) if e.get("family") in (None, t.get("family"))) / 100.0
        reload_less = sum(e["amount"] for e in tech.get("towerReloadPct", []) if e.get("family") in (None, t.get("family"))) / 100.0
        for item, f in t.get("feeds", {}).items():
            if rows["items"].get(item, {}).get("retired"):
                continue
            spi = max(1, int(f.get("shotsPerItem", 1)))
            rate = f.get("shotsPerSecond", 1.0) * rate_scale / max(0.05, 1 - reload_less)
            store = store_of(t, f, tr, spi)
            cost = raw_cost(rows, item)
            out.append({
                "tower": name, "item": item, "label": f"{t.get('displayName', name)} + {rows['items'].get(item, {}).get('name', item)}",
                "damage": f.get("damage", 1) * dmg_scale * (1 + add), "kind": f.get("damageKind", "physical"),
                "pierce": f.get("effect") == "pierce", "vs": f.get("vs", t.get("vs", {})), "rate": rate, "spi": spi, "store": store,
                "air": t.get("hitsAir", False), "ground": t.get("hitsGround", True), "water": t.get("hitsWaterOnly", False),
                "level": t.get("level", 1), "ring": t.get("ring", 1), "cost": cost,
                # rules 49 and 90: a shot into a shield giant's dome does nothing unless the tower pierces domes or the ammo cracks them
                # (sim/Game/GameHooks.Domes.cs line 28 to 42)
                "dome": bool(t.get("piercesDome") or f.get("cracksDome")),
                "splash": f.get("splashRadius", 0), "chain": f.get("chain", 0),
                "area": "splash" if f.get("splashRadius") else "cone" if f.get("coneDegrees") else "chain" if f.get("chain") else
                        "pierce" if f.get("effect") == "pierce" else "",
            })
    return out


def store_of(t, f, tr, spi):
    """Shots of one feed a tower holds when full, as sim/Core/World.TierStock.cs line 14 to 22: a store feed (storeMax) times its step's
    stockScale (rounded down, the plain store when the step writes none); a hopper feed hopperMax items."""
    sm = int(f.get("storeMax", 0))
    if sm <= 0:
        return int(t.get("hopperMax", 10)) * spi
    scale = float(tr.get("stockScale", 0))
    return sm if scale <= 0 else int(sm * scale + 1e-4)


def in_ring(rows, tw):
    """A tower the map's ring lets in (a map with no maxRing lets every ring in: sim/Game/MapData.cs line 227)."""
    mr = rows["map"].get("maxRing")
    return mr is None or tw["ring"] <= mr


def wood_per_item(tw, wood):
    return None if tw["cost"] is None else tw["cost"].get(wood, 0.0)


def reaches(tw, e):
    if e.get("flies"):
        return tw["air"]
    if e.get("swims") == "only":
        return tw["water"] or tw["ground"]
    return tw["ground"] and not tw["water"]


ARMOUR_MIN_KEY = "armorLeavesAtLeast"   # the limits.json key (armorLeavesAtLeast) the rules read for the smallest hit armour leaves (BRIEF-upgrades section 5)
ARMOUR_MIN = [1.0]   # one cell so main() can set it from the rows; 1 until core's row exists


def hit_on(tw, e, by="towers"):
    """One hit on this monster, as sim/Core/World.Towers.cs line 591 to 608 does it (no shield, no rock floor). by: whose share of the
    monster's takes counts (a soldier's hit, by "units", has no share written today: 1)."""
    amount = tw["damage"] * float(tw["vs"].get(e.get("class"), 1.0))
    if e.get("hurtOnlyBy") and tw["kind"] not in e["hurtOnlyBy"]:
        return 0.0   # 26 Nov (rules 133, the wraith): a hit of any other damage kind passes through it (EnemyKind.PassesThrough)
    if tw["kind"] == "physical" and not tw["pierce"]:
        # 25 Nov (his decision): a hit that armour brings under the floor does the floor, never more than the hit did before armour;
        # a hit that is 0 before armour stays 0. The floor is the content row ARMOUR_MIN_KEY in limits.json (set in load_rows()).
        amount = max(0.0, amount - e.get("armor", 0)) if amount <= 0 else max(amount - e.get("armor", 0), min(ARMOUR_MIN[0], amount))
    return amount * float(e.get("takes", {}).get(by, 1.0))


def wood_per_kill(tw, e, hp, wood):
    """None: cannot hurt or reach it. Shots rounded up to whole shots, divided by shots per wood."""
    if not reaches(tw, e):
        return None
    h = hit_on(tw, e)
    if h <= 0:
        return None
    per = wood_per_item(tw, wood)
    if not per:
        return None
    return math.ceil(hp / h - 1e-9) / tw["spi"] * per


# ----- calendar, waves, camps -----

class Calendar:
    def __init__(self, rows, tail):
        s = rows["seasons"]
        self.s = s
        self.order = s.get("order") or list(s["seasons"].keys())
        self.per = s.get("nightsPerSeason", 3)
        self.tail = tail
        self.rows = rows
        self.dusk = need(s, "duskSeconds", "seasons.json")
        self.cap = need(rows["limits"], "nightCapSeconds", "limits.json")

    def season(self, n):
        return self.order[min(len(self.order) - 1, (n - 1) // self.per)]

    def day_seconds(self, n):
        lst = self.s.get("daySecondsByNight") or []
        if not lst:
            return need(self.s, "daySeconds", "seasons.json") * self.s["seasons"][self.season(n)].get("dayScale", 1.0)
        i = max(1, n) - 1
        return lst[i % len(lst)] if self.s.get("daySecondsAfterList", "repeat") == "repeat" else lst[min(i, len(lst) - 1)]

    def night_seconds(self, n):
        night = night_row(self.rows, n)
        last = max([r.get("delaySeconds", 0) for rs in (night or {}).get("byRift", {}).values() for r in rs] or [0])
        cap = (night or {}).get("maxSeconds") or self.cap
        return min(cap, last + self.tail)


def night_row(rows, n):
    for r in rows["map"]["waves"]["nights"]:
        if r["night"] == n:
            return r
    return None


def moon_hp(rows, n):
    moons = rows["map"].get("moons", {})
    forms = rows["limits"].get("enemyForms", {})
    if n in moons.get("blood", []):
        return forms.get("bloodMoon", {}).get("hp", 1.0)
    if n in moons.get("full", []):
        return forms.get("fullMoon", {}).get("hp", 1.0)
    return forms.get("night", {}).get("hp", 1.0)


def strength_of(rows, n):
    """The night's growth of life: the map's nightlyStrength, else waves.json's, else 1, times the night row's own "strength" when it has one."""
    s = rows["map"]["waves"].get("nightlyStrength", rows["waves"].get("nightlyStrength", 1.0))
    own = next((x.get("strength", 0) for x in rows["map"]["waves"].get("nights", []) if x.get("night") == n), 0)   # 29 Nov: a night's own "strength" (sim/Game/Parts/Sim.Waves.cs NightStrength)
    return s ** (n - 1) * (own if own > 0 else 1.0)


def hp_of(e):
    return e.get("hp", 10)   # sim/Game/Content.cs line 358


def wave_count(rows, count):
    """A wave row's count under limits.json enemyCountScale: rounded up, at least 1, when the knob is not 1 (sim/Game/Sim.cs line 977)."""
    scale = need(rows["limits"], "enemyCountScale", "limits.json")
    if count > 0 and scale > 0 and scale != 1:
        return max(1, math.ceil(count * scale))
    return count


def monsters_of(rows, cal, n):
    """[(kind, count, hp, when)] for night n and the day before it, kin of a death included."""
    strength = strength_of(rows, n)
    hp_knob = need(rows["limits"], "enemyHpScale", "limits.json")
    en = rows["enemies"]
    night = night_row(rows, n) or {}
    out = []

    def add(kind, count, hp, when):
        if count <= 0:
            return
        out.append((kind, count, hp, when))
        kin = en[kind].get("onDeath")
        if kin:
            add(kin["enemy"], count * kin.get("count", 1), hp_of(en[kin["enemy"]]) * strength * hp_knob * (moon_hp(rows, n) if when == "night" else 1.0), when)

    for rs in night.get("byRift", {}).values():
        for r in rs:
            add(r["enemy"], wave_count(rows, r.get("count", 0)), hp_of(en[r["enemy"]]) * strength * hp_knob * moon_hp(rows, n), "night")
    for b in night.get("bosses", []):
        add(b["enemy"], 1, hp_of(en[b["enemy"]]) * strength * hp_knob * moon_hp(rows, n) * b.get("hpScale", 1.0), "night")
    # The day's trickle ends dayTrickleEndsBeforeDuskSeconds before dusk, never before dayTrickleFromShare of the day (waves.json;
    # sim/Game/Sim.NightTrials.cs line 95, sim/Game/Content.Need.cs line 116 to 117).
    day_len = cal.day_seconds(n)
    end = max(day_len * need(rows["waves"], "dayTrickleFromShare", "waves.json"),
              day_len - need(rows["waves"], "dayTrickleEndsBeforeDuskSeconds", "waves.json"))
    day_hp = rows["limits"].get("enemyForms", {}).get("day", {}).get("hp", 1.0)
    for rs in night.get("day", {}).get("byRift", {}).values():
        for r in rs:
            c = wave_count(rows, r.get("count", 0))
            if r.get("everySeconds"):
                start = min(end, r["delaySeconds"]) if r.get("delaySeconds") else r["everySeconds"]
                c *= max(1, int(math.floor((end - start) / r["everySeconds"])) + 1)
            add(r["enemy"], c, hp_of(en[r["enemy"]]) * strength * hp_knob * day_hp, "day")
    return out


def extractors(rows):
    """{name: row} of every extractor, each with the fewNodes the rules need of it (sim/Game/Content.cs line 771): above 0 a camp (it
    paces by its trees and keeps its own speed), 0 a mine (sim/Core/World.Belts.cs line 34, sim/Game/State.cs line 622)."""
    out = {}
    for name, b in rows["buildings"].items():
        if isinstance(b, dict) and role(b) == "gatherer" and not b.get("retired"):
            need(b, "fewNodes", "buildings.json " + name)
            out[name] = b
    return out


def camp_row(rows):
    for name, b in extractors(rows).items():
        if b["fewNodes"] > 0:
            need(b, "maxByLevel", "buildings.json " + name)
            return name, b
    raise SystemExit("no camp (an extractor with fewNodes above 0) in buildings.json")


def tree_row(rows, camp):
    nk = camp["nodeKinds"][0]
    return nk, rows["nodes"][nk]


def purity(rows, nk):
    """The mean purity of the map's nodes of that kind (1 not written, and 1 with none: sim/Game/MapData.cs line 276)."""
    ps = [n.get("purity", 1.0) for n in rows["map"].get("nodes", []) if n.get("kind") == nk]
    return sum(ps) / len(ps) if ps else 1.0


def season_regrow(rows, season):
    """The season's regrowMultiplier; not written: 1 when the season says woodsRegrow, else 0 (sim/Game/Content.cs line 867)."""
    so = rows["seasons"]["seasons"][season]
    return so.get("regrowMultiplier", 1.0 if so.get("woodsRegrow") else 0.0)


def regrow_mul(rows, tech, season):
    m = season_regrow(rows, season)
    for e in tech.get("treeRegrowMul", []):
        m *= e["amount"]
    return m


def belt_lane(rows, tech, season):
    belt = need(rows["buildings"], "belt", "buildings.json")   # the rules know the belt row by its name: sim/Game/Content.cs line 608 to 613
    scale = rows["seasons"]["seasons"][season].get("beltSpeedScale", 1.0) * (1 + sum(e["amount"] for e in tech.get("beltSpeedPct", [])) / 100.0)
    return need(belt, "speed", "buildings.json belt") * scale / need(belt, "spacing", "buildings.json belt")


def unloader_rate(rows, count):
    """Items a second each unloader puts out (buildings.json itemsPerSecond, needed: sim/Game/Content.cs line 776). None needed for 0."""
    if not count:
        return 0.0
    name, unl = next(((k, b) for k, b in rows["buildings"].items() if isinstance(b, dict) and role(b) == "unloader"), (None, None))
    if unl is None:
        raise SystemExit("the base has unloaders but buildings.json has no row of kind unloader")
    return float(need(unl, "itemsPerSecond", "buildings.json " + name))


def cut_rate(rows, camp, tr, nk):
    """Wood a second one camp cuts: purity / the tree's secondsPerItem (the camp's when the tree writes none). The mine speed tech does not
    touch a camp (fewNodes above 0): sim/Core/World.Belts.cs line 34."""
    return purity(rows, nk) / (tr.get("secondsPerItem") or camp.get("secondsPerItem", 1.0))


def make_wood(rows, cal, tech, fire, trees, nights):
    """Wood made per night window (day before, dusk, night) by the camps allowed at each fire level. Each camp works `trees` trees of its
    own that start full; a camp built later comes with fresh trees. Second by second, pooled per camp."""
    _, camp = camp_row(rows)
    nk, tr = tree_row(rows, camp)
    cut = cut_rate(rows, camp, tr, nk)
    full = tr.get("maxAmount", 0) * trees
    grow = tr.get("regrowPerSecond", 0.0) * trees
    camps = []   # wood left in each camp's trees
    out = {}
    for n in range(1, max(nights) + 1):
        level = fire[min(n, len(fire)) - 1]
        allowed = camp["maxByLevel"][min(level, len(camp["maxByLevel"])) - 1]
        while len(camps) < allowed:
            camps.append(full)
        mul = regrow_mul(rows, tech, cal.season(n))
        parts = {}
        for phase, secs in (("day", cal.day_seconds(n)), ("dusk", cal.dusk), ("night", cal.night_seconds(n))):
            made = 0.0
            for _ in range(int(round(secs))):
                for i in range(len(camps)):
                    take = min(cut, camps[i]) if camps[i] >= 1 else 0.0
                    camps[i] = min(full, camps[i] - take + grow * mul)
                    made += take
            parts[phase] = made
        out[n] = {"level": level, "camps": allowed, "season": cal.season(n), **parts}
    return out


# ----- the four tables -----

def fmt(x, nd=1):
    if x is None:
        return "cannot"
    return f"{x:,.{nd}f}" if abs(x) < 1000 else f"{x:,.0f}"


def table1(rows, tws, wood, classes):
    print("## 1. Each tower and feed: wood eaten, how long its own stock lasts, damage per wood\n")
    print("Single target numbers: splash, cone, chain and pierce hurt more than one in a crowd, marked in the last column.\n")
    head = "| Tower + feed | wood in one item | other things in one item | wood a minute at full fire | stock (shots) lasts, s | " + \
           " | ".join(f"damage per wood vs {c}" for c in classes) + " | area |"
    print(head)
    print("|" + "---|" * (head.count("|") - 1))
    for tw in tws:
        per = wood_per_item(tw, wood)
        rest = ", ".join(f"{v:.2f} {rows['items'].get(k, {}).get('name', k)}" for k, v in sorted((tw["cost"] or {}).items()) if k != wood) or ("nothing makes it" if tw["cost"] is None else "")
        wpm = None if per is None else tw["rate"] * 60 / tw["spi"] * per
        lasts = tw["store"] / tw["rate"] if tw["rate"] else None
        dpw = []
        for c in classes:
            h = tw["damage"] * float(tw["vs"].get(c, 1.0))
            dpw.append("no wood" if not per else fmt(h * tw["spi"] / per, 0))
        print(f"| {tw['label']} | {fmt(per, 2) if per is not None else '-'} | {rest} | {fmt(wpm, 1) if per else '0'} | {fmt(lasts, 0)} | " +
              " | ".join(dpw) + f" | {tw['area'] or 'one'} |")
    print("\nDamage per wood here is before armour (every row has armour 0 today) and before a monster's share from towers.\n")


def table2(rows, tws, wood, wood_feeds):
    print("## 2. Each monster: wood per kill by each tower (its wood feed), and the cheapest\n")
    print("Life as the row says (no moon, no night growth). Whole shots, rounded up, divided by shots per wood.\n")
    names = [tw["tower"] for tw in wood_feeds]
    print("| Monster | class | life | " + " | ".join(rows["buildings"][n].get("displayName", n) for n in names) + " | cheapest |")
    print("|" + "---|" * (len(names) + 4))
    for kind, e in rows["enemies"].items():
        if e.get("retired"):
            continue
        wpk = [wood_per_kill(tw, e, e["hp"], wood) for tw in wood_feeds]
        ok = [(w, n) for w, n in zip(wpk, names) if w is not None]
        best = min(ok)[1] if ok else None
        note = " (shield not counted)" if e.get("shield") else ""
        print(f"| {e.get('displayName', kind)}{note} | {e.get('class')} | {e['hp']:g} | " + " | ".join(fmt(w, 2) for w in wpk) +
              f" | {rows['buildings'][best].get('displayName', best) if best else 'none'} |")
    print()


def night_need(rows, cal, n, fire_level, wood_feeds, wood, worst):
    allowed = [tw for tw in wood_feeds if tw["level"] <= fire_level and in_ring(rows, tw)]
    ideal = {tw["tower"]: 0.0 for tw in wood_feeds}
    worst_total, cannot = 0.0, []
    for kind, count, hp, _when in monsters_of(rows, cal, n):
        e = rows["enemies"][kind]
        ok = [(wood_per_kill(tw, e, hp, wood), tw["tower"]) for tw in allowed]
        ok = [o for o in ok if o[0] is not None]
        if not ok:
            cannot.append(kind)
            continue
        w, t = min(ok)
        ideal[t] += w * count
        wt = next((tw for tw in wood_feeds if tw["tower"] == worst), None)
        ww = wood_per_kill(wt, e, hp, wood) if wt else None
        worst_total += (ww if ww is not None else w) * count
    return ideal, worst_total, cannot


def table3(rows, cal, tech, fire, trees, wood_feeds, wood, worst, nights):
    made = make_wood(rows, cal, tech, fire, trees, nights)
    print(f"## 3. Each night of the map ({rows['map'].get('name', 'map')}): wood needed against wood made\n")
    print(f"Need: every monster of the night and of the day before (kin of a death counted), killed by its cheapest wood tower allowed at the "
          f"fire level (ideal), or by {rows['buildings'][worst].get('displayName', worst)}s only (worst). Made: the camps the fire level allows, "
          f"{trees} trees each, cut at the row's rate, trees growing back with the season, over the day, dusk and night.\n")
    names = [tw["tower"] for tw in wood_feeds]
    print("| Night | fire level | season | camps | day + dusk + night, s | " + " | ".join(f"ideal: {rows['buildings'][n].get('displayName', n)}" for n in names) +
          " | ideal total | worst | made (day / dusk / night) | made total | ideal over made | worst over made | moon life x | cannot be hurt |")
    print("|" + "---|" * (len(names) + 13))
    res = {}
    for n in nights:
        m = made[n]
        ideal, worst_total, cannot = night_need(rows, cal, n, m["level"], wood_feeds, wood, worst)
        tot = sum(ideal.values())
        mt = m["day"] + m["dusk"] + m["night"]
        secs = f"{cal.day_seconds(n):g} + {cal.dusk:g} + {cal.night_seconds(n):g}"
        print(f"| {n} | {m['level']} | {m['season']} | {m['camps']} | {secs} | " + " | ".join(fmt(ideal[x], 0) for x in names) +
              f" | {fmt(tot, 0)} | {fmt(worst_total, 0)} | {m['day']:.0f} / {m['dusk']:.0f} / {m['night']:.0f} | {fmt(mt, 0)} | "
              f"{tot / mt:.2f} | {worst_total / mt:.2f} | {moon_hp(rows, n):g} | {', '.join(sorted(set(cannot))) or '-'} |")
        res[n] = {"ideal": tot, "worst": worst_total, "made": mt, "split": ideal}
    print()
    return res


def table4(rows, tws, tech, base, shares, trees, wood):
    _, camp = camp_row(rows)
    nk, tr = tree_row(rows, camp)
    cut = cut_rate(rows, camp, tr, nk)
    camps, unloaders, belts = base.get("camps", 0), base.get("unloaders", 0), base.get("belts", 0)
    tower_counts = {k: v for k, v in base.items() if k in rows["buildings"]}
    feeds = {tw["tower"]: tw for tw in tws if tw["item"] == wood}
    print("## 4. Supply of a base: " + ", ".join(f"{v} {rows['buildings'][k].get('displayName', k).lower()}" for k, v in tower_counts.items()) +
          f", {camps} camps, {unloaders} unloaders, {belts or 'any'} belts\n")
    seasons = rows["seasons"].get("order") or list(rows["seasons"]["seasons"])
    print("What one belt carries and what a camp keeps up once its own trees are cut down, by season (trees per camp: "
          f"{trees}; a camp cuts {cut:g} a second while it has wood):\n")
    print("| Season | one belt, items a second | camp kept up by regrowth, wood a second | all camps, wood a second (while trees last / kept up) |")
    print("|---|---|---|---|")
    for s in seasons:
        lane = belt_lane(rows, tech, s)
        keep = min(cut, trees * tr.get("regrowPerSecond", 0) * regrow_mul(rows, tech, s))
        print(f"| {s} | {lane:.2f} | {keep:.3f} | {camps * cut:.2f} / {camps * keep:.2f} |")
    print()
    # The easiest and the hardest season by the rows: most and least regrowth (the hardest is also the slowest belt today).
    easy = max(seasons, key=lambda s: (regrow_mul(rows, tech, s), belt_lane(rows, tech, s)))
    hard = min(seasons, key=lambda s: (regrow_mul(rows, tech, s), belt_lane(rows, tech, s)))
    print(f"| Firing share | wood a second eaten | " + " | ".join(f"{rows['buildings'][k].get('displayName', k)}" for k in tower_counts) +
          f" | supply kept up, wood a second ({easy} / {hard}) | belts needed ({easy} / {hard}) | second each runs dry ({easy} / {hard}) |")
    print("|" + "---|" * (len(tower_counts) + 5))
    for sh in shares:
        eat = {k: n * feeds[k]["rate"] * sh / feeds[k]["spi"] for k, n in tower_counts.items() if k in feeds}
        total = sum(eat.values())
        sups, need, dry = [], [], []
        for s in (easy, hard):
            lane = belt_lane(rows, tech, s)
            keep = min(cut, trees * tr.get("regrowPerSecond", 0) * regrow_mul(rows, tech, s))
            supply = camps * keep + unloader_rate(rows, unloaders)
            sups.append(f"{supply:.2f}")
            need.append(f"{math.ceil(total / lane)}")
            sup = min(supply, belts * lane) if belts else supply
            ratio = sup / total if total else 1
            if ratio >= 1:
                dry.append("never")
            else:
                dry.append(", ".join(f"{rows['buildings'][k].get('displayName', k).lower()} {feeds[k]['store'] / (feeds[k]['rate'] * sh) / (1 - ratio):.0f}" for k in eat))
        print(f"| {sh:g} | {total:.2f} | " + " | ".join(f"{eat.get(k, 0):.2f}" for k in tower_counts) +
              f" | {' / '.join(sups)} | {need[0]} / {need[1]} | {dry[0]} / {dry[1]} |")
    print("\nRuns dry: each tower starts with a full store and gets its share of the supply in proportion to what it eats, so a store empties at "
          "its own seconds divided by the share of its eating that is not covered. Supply is what the camps keep up once their own trees are "
          "cut down (the row's cut rate at most), plus the unloaders; the pile is counted only through unloaders.\n")


# ----- the checks against run A (content b41e48cf, his recorded game) -----

TICKS_PER_SECOND = 20   # the rules' clock, a constant of the engine and not a row: sim/Core/Basics.cs line 50 (SimTime.TicksPerSecond)
A_FIRE_LEVEL = 2        # run A's fire level from dusk 5 to dawn 9 (his save), a fact of that run and not a row

def read_probe(path):
    camps, trees, phases, line0 = [], [], [], ""
    for ln in open(path):
        if ln.startswith("ExtractSpeedScale"):
            line0 = ln.strip()
        m = re.match(r"\[start\] camp \d+ at \(([-\d.]+),([-\d.]+)\)", ln)
        if m:
            camps.append((float(m.group(1)), float(m.group(2))))
        m = re.match(r"NODE \d+ kind (\S+) ([-\d.]+) ([-\d.]+) r ([\d.]+) rem ([\d.]+) max ([\d.]+) regrow ([\d.]+)", ln)
        if m:
            trees.append({"kind": m.group(1), "x": float(m.group(2)), "y": float(m.group(3)), "r": float(m.group(4)), "rem": float(m.group(5)),
                          "max": float(m.group(6)), "grow": float(m.group(7))})
        m = re.match(r"PHASE day(\d+)-(\w+) seconds (\d+) made (\d+)", ln)
        if m and int(m.group(3)) > 0:
            phases.append((int(m.group(1)), m.group(2), int(m.group(3)), int(m.group(4))))
    return camps, trees, phases, line0


def read_a1(path):
    """A's segments, shots by tower, and A's own wood fired (its LEDGER line: shots / shotsPerItem)."""
    segs, total, fired = {}, {}, None
    for ln in open(path):
        m = re.search(r"fired by shots/shotsPerItem ([\d.]+)", ln)
        if m:
            fired = float(m.group(1))
        m = re.search(r"SEG day(\d+)-(\w+) (.*)", ln)
        if m:
            kv = dict(re.findall(r"(\w+)=([\d.]+)", m.group(3)))
            segs[(int(m.group(1)), m.group(2))] = kv
        m = re.search(r"shotsTotal (.*)", ln)
        if m:
            total = {k: int(v) for k, v in re.findall(r"(\w+):(\d+)", m.group(1))}
    if fired is None:
        raise SystemExit(f"{path}: no LEDGER line with \"fired by shots/shotsPerItem\"")
    return segs, total, fired


def check(rows, cal, tws, wood, wood_feeds, worst, trees_default):
    probe = os.path.join(ROOT, "tmp", "economy", "campprobe.log")
    a1 = os.path.join(ROOT, "tmp", "wood-experiments", "logs", "A1.log")
    segs, total, a_fired = read_a1(a1)
    feeds = {tw["tower"]: tw for tw in tws if tw["item"] == wood}
    print("## Check 1: run A's shots give A's ammunition wood\n")
    calc = sum(n / feeds[k]["spi"] for k, n in total.items() if k in feeds and n)
    print("| Tower | shots in A (dusk 5 to dawn 9) | shots per wood (row) | wood |")
    print("|---|---|---|---|")
    for k, n in total.items():
        if k in feeds and n:
            print(f"| {rows['buildings'][k]['displayName']} | {n:,} | {feeds[k]['spi']} | {n / feeds[k]['spi']:,.1f} |")
    print(f"\nTotal {calc:,.1f} wood against A's {a_fired:,.0f}: a gap of {100 * (calc - a_fired) / a_fired:+.2f} percent.\n")

    camps, trees, phases, line0 = read_probe(probe)
    _, camp = camp_row(rows)
    nk, tr = tree_row(rows, camp)
    cut = cut_rate(rows, camp, tr, nk)
    # His bought tech, read from the probe's first line (the save's world): RegrowMultiplier there is season x tech.
    m = re.search(r"RegrowMultiplier ([\d.]+)", line0)
    season5 = cal.season(5)
    tech_mul = float(m.group(1)) / season_regrow(rows, season5) if m else 1.0
    half = camp.get("tiles", 1) / 2.0   # sim/Game/Content.cs line 703 and 706: tiles 1, workRadius 0 when not written
    reach = camp.get("workRadius", 0)
    woods = [t for t in trees if t["kind"] == nk]
    inreach = [[i for i, t in enumerate(woods) if (t["x"] - cx) ** 2 + (t["y"] - cy) ** 2 <= (reach + t["r"]) ** 2
                and not (abs(t["x"] - cx) <= half and abs(t["y"] - cy) <= half)] for cx, cy in camps]
    shared = len([i for i in range(len(woods)) if sum(i in r for r in inreach) > 1])
    print("## Check 2: wood made by his camps, dusk 5 to dawn 9\n")
    print(f"His save at dusk 5 has {len(camps)} camps. Trees in each one's reach (work radius {reach} plus the tree's own radius, not under the camp): "
          f"{', '.join(str(len(r)) for r in inreach)}; {shared} trees are in reach of two camps or more. Regrowth multiplier at dusk 5 "
          f"{m.group(1) if m else '?'} = {season5} {season_regrow(rows, season5):g} x his tech {tech_mul:g} (green shoots).\n")
    # Prediction, tick by tick as sim does it (20 ticks a second, sim/Core/Basics.cs line 50): a camp cuts the nearest tree in reach with 1
    # or more; when that tree is bare it looks for another only once a second, on its own tick of the second (sim/Core/World.Belts.cs
    # line 23 to 26), and cuts nothing meanwhile; trees grow back once a second by regrow x season x tech (sim/Core/World.cs line 454).
    # Run with switch=False too: the same without the wait, to show what the wait costs. Phase lengths are the run's (a night ends when cleared).
    tps = TICKS_PER_SECOND

    def predict(switch_wait):
        rem = [t["rem"] for t in woods]
        pick = [None] * len(camps)
        carry = [0.0] * len(camps)
        out, tick = [], 0
        dist = [{i: (woods[i]["x"] - cx) ** 2 + (woods[i]["y"] - cy) ** 2 for i in inreach[c]} for c, (cx, cy) in enumerate(camps)]
        for day, ph, secs, measured in phases:
            mul = season_regrow(rows, cal.season(day)) * tech_mul
            made = 0
            for _ in range(secs * tps):
                if tick % tps == 0:
                    for i, t in enumerate(woods):
                        rem[i] = min(t["max"], rem[i] + t["grow"] * mul)
                for c in range(len(camps)):
                    bare = pick[c] is None or rem[pick[c]] < 1
                    if bare and (not switch_wait or (tick + c) % tps == 0):
                        live = [i for i in inreach[c] if rem[i] >= 1]
                        pick[c] = min(live, key=lambda i: dist[c][i]) if live else None
                    if pick[c] is None or rem[pick[c]] < 1:
                        continue
                    carry[c] += cut / tps
                    while carry[c] >= 1 and rem[pick[c]] >= 1:
                        carry[c] -= 1
                        rem[pick[c]] -= 1
                        made += 1
                tick += 1
            out.append(made)
        return out

    waits = predict(True)
    nowait = predict(False)
    print("| Phase | seconds | camps x row rate | predicted, no wait at a bare tree | predicted, as sim (waits for its second) | measured in A | "
          "predicted over measured | wood a second measured |")
    print("|---|---|---|---|---|---|---|---|")
    sums = [0, 0, 0, 0]
    for (day, ph, secs, measured), w1, w0 in zip(phases, waits, nowait):
        naive = len(camps) * cut * secs
        for i, v in enumerate((naive, w0, w1, measured)):
            sums[i] += v
        print(f"| day {day} {ph.lower()} ({cal.season(day)}) | {secs} | {naive:.0f} | {w0} | {w1} | {measured} | {w1 / measured:.3f} | {measured / secs:.2f} |")
    print(f"| all | {sum(p[2] for p in phases)} | {sums[0]:.0f} | {sums[1]} | {sums[2]} | {sums[3]} | {sums[2] / sums[3]:.3f} | |\n")
    for name, nights_ in (("nights 5 and 6", (5, 6)), ("nights 7 and 8", (7, 8))):
        sel = [(w1, p[3]) for p, w1 in zip(phases, waits) if p[0] in nights_ or (p[0] - 1 in nights_ and p[1] == "Day")]
        print(f"- {name} (with the day before when the run has it): predicted {sum(a for a, _ in sel)}, measured {sum(b for _, b in sel)}.")
    print()
    union = sorted({i for r in inreach for i in r})
    start = sum(woods[i]["rem"] for i in union)
    print(f"Why: {len(union)} different trees feed his camps, holding {start:.0f} wood at dusk 5 (of {len(union) * tr.get('maxAmount', 0):g}). "
          "What they grow back, all together, against what 7 camps cut:")
    for s in sorted({cal.season(p[0]) for p in phases}, key=lambda x: cal.order.index(x)):
        g = len(union) * tr.get("regrowPerSecond", 0) * season_regrow(rows, s) * tech_mul
        print(f"- {s}: {g:.2f} wood a second grows back, the camps cut {len(camps) * cut:g}.")
    print()
    # Pooled stand in (what table 3 uses), on the same phases: his camps, his trees shared out evenly, the wood they held at dusk 5.
    per = len(union) / len(camps)
    pool = [start / len(camps)] * len(camps)
    tot = 0.0
    for day, ph, secs, measured in phases:
        mul = season_regrow(rows, cal.season(day)) * tech_mul
        for _ in range(secs):
            for c in range(len(camps)):
                take = min(cut, pool[c]) if pool[c] >= 1 else 0
                pool[c] = min(tr.get("maxAmount", 0) * per, pool[c] - take + tr.get("regrowPerSecond", 0) * per * mul)
                tot += take
    print(f"Table 3's pooled stand in (no positions: {per:.1f} trees a camp, the same start): {tot:.0f} wood against {sums[3]} measured, "
          f"{100 * (tot - sums[3]) / sums[3]:+.1f} percent.\n")

    print("## Check 3: table 3 for nights 5 to 8 beside what A fired\n")
    print("Need counts the night's own monsters only here (A fired by day too: that column is beside it). His fire level 2, his tech.\n")
    print("| Night | ideal (night) | worst (night) | A fired at night | A over ideal | A over worst | ideal (day before) | A fired in that day |")
    print("|---|---|---|---|---|---|---|---|")
    for n in range(5, 9):
        ideal_n = worst_n = ideal_d = 0.0
        allowed = [tw for tw in wood_feeds if tw["level"] <= A_FIRE_LEVEL]
        wt = next(tw for tw in wood_feeds if tw["tower"] == worst)
        for kind, count, hp, when in monsters_of(rows, cal, n):
            e = rows["enemies"][kind]
            ok = [w for w in (wood_per_kill(tw, e, hp, wood) for tw in allowed) if w is not None]
            if not ok:
                continue
            ww = wood_per_kill(wt, e, hp, wood)
            if when == "night":
                ideal_n += min(ok) * count
                worst_n += (ww if ww is not None else min(ok)) * count
            else:
                ideal_d += min(ok) * count
        fired = float(segs.get((n, "Night"), {}).get("firedWood", "nan"))
        fired_d = segs.get((n, "Day"), {}).get("firedWood")
        print(f"| {n} | {ideal_n:.0f} | {worst_n:.0f} | {fired:.0f} | {fired / ideal_n:.2f} | {fired / worst_n:.2f} | {ideal_d:.0f} | "
              f"{float(fired_d):.0f} |" if fired_d else f"| {n} | {ideal_n:.0f} | {worst_n:.0f} | {fired:.0f} | {fired / ideal_n:.2f} | {fired / worst_n:.2f} | {ideal_d:.0f} | run starts at dusk |")
    print()


# ----- stone: what a stone fed shot costs in wood AND stone, and what the mines and rocks make -----

# Rules about rocks and mines that live only in sim/ (read 25 Nov on the rules at c6996943). The numbers in them are filled from the rows
# when printed (rock_rules()), never typed.
def rock_rules(rows, ore_node, mine_name):
    nd = rows["nodes"].get(ore_node, {})
    mine = rows["buildings"][mine_name]
    on_map = [n for n in rows["map"].get("nodes", []) if n.get("kind") == ore_node]
    starts = sorted({n.get("amount", 100) for n in on_map})
    secs = nd.get("secondsPerItem") or mine.get("secondsPerItem", 1)
    return [
        f"A rock starts with the map's amount ({', '.join(f'{x:,g}' for x in starts) or 'none'} on this map's "
        f"{ore_node} nodes), and grows back only up to nodes.json maxAmount ({nd.get('maxAmount', 0):g}): "
        "sim/Game/Sim.cs line 222 and 230, sim/Core/World.cs line 420.",
        f"Today a rock {'never runs out: limits.json depositsUnlimited is true' if rows['limits'].get('depositsUnlimited', True) else 'runs out: limits.json depositsUnlimited is false'}"
        "; while it is true, digging takes nothing from a rock and its amount, maxAmount and "
        "regrowPerSecond change nothing: sim/Core/World.Structures.cs line 306 to 309, sim/Core/World.Belts.cs line 39, sim/Game/Content.cs line 332. "
        "Small rocks need depositsUnlimited false as well, or the sizes below are never felt.",
        "A rock grows back regrowPerSecond x World.RegrowMultiplier, the same multiplier as the trees: the season's regrowMultiplier x the "
        "green shoots tech (treeRegrowMul), once a second: sim/Core/World.Structures.cs line 860 and 861, sim/Game/Sim.cs line 679. "
        "So a season that slows the trees slows the rocks the same, and green shoots speeds them too.",
        "A mine digs ONE rock at a time: the nearest in its reach (work radius plus the rock's radius) with 1 or more left; when that one is "
        "bare it looks for the next nearest once a second: sim/Core/World.Belts.cs line 21 to 26, sim/Core/World.Structures.cs line 269 to 300. "
        "So in time it digs every rock in its reach, one after another.",
        f"Two mines can share one rock: up to limits.json minesPerDeposit ({rows['limits'].get('minesPerDeposit', 4)}) when placed, else the "
        "nearest other rock with room: sim/Core/World.Structures.cs line 128 to 133 and 326 to 364. A mine that re-picks after its rock went "
        "bare does not check that cap.",
        f"A mine digs purity / secondsPerItem (nodes.json {ore_node} {secs:g} s) a second, times the deep picks tech (mineSpeedPct) when the "
        "building's fewNodes is 0; camps (fewNodes above 0) do not get that tech: sim/Core/World.Belts.cs line 34, sim/Game/State.cs line 622. "
        f"It holds {need(mine, 'outputCap', 'buildings.json ' + mine_name)} item(s) at most (outputCap): a belt must take it away.",
    ]


def feeds_of(tws, item):
    return [tw for tw in tws if tw["item"] == item]


def per_kill(tw, e, hp):
    """{raw item: amount} for one kill, or None (cannot reach or hurt it). Whole shots, rounded up."""
    if not reaches(tw, e) or tw["cost"] is None:
        return None
    h = hit_on(tw, e)
    if h <= 0:
        return None
    items = math.ceil(hp / h - 1e-9) / tw["spi"]
    return {k: v * items for k, v in tw["cost"].items()}


def size_of(cost):
    return sum(cost.values())


def maker_level(rows, item):
    """The level of the first refiner whose recipe makes the item (0 when it is raw)."""
    if rows["items"].get(item, {}).get("raw"):
        return 0
    for b in rows["buildings"].values():
        if isinstance(b, dict) and role(b) == "refiner" and not b.get("retired"):
            if any(item in r.get("out", {}) for r in b.get("recipes", [])):
                return b.get("level", 1)
    return 99


def mine_rows(rows):
    """{name: row} of every mine: an extractor with fewNodes 0."""
    return {name: b for name, b in extractors(rows).items() if b["fewNodes"] == 0}


def mine_row(rows, ore):
    for name, b in mine_rows(rows).items():
        for nk in b.get("nodeKinds", []):
            if rows["nodes"].get(nk, {}).get("item") == ore:
                return name, b, nk
    raise SystemExit(f"no mine works a node of {ore}")


def table_s2(rows, tws, item, wood, ore):
    fe = feeds_of(tws, item)
    wf = feeds_of(tws, wood)
    iname = rows["items"].get(item, {}).get("name", item)
    print(f"## S2. Each monster: {wood} and {ore} per kill with {iname}s, beside {wood} per kill with plain {wood}\n")
    print("Life as the row says (no moon, no night growth), armour as the row says (--armour or --set changes it). Whole shots rounded up. "
          f"Each cell: {wood} + {ore}. Single target: splash and pierce do better in a crowd.\n")
    names = [rows["buildings"][tw["tower"]].get("displayName", tw["tower"]) for tw in fe]
    print("| Monster | class | life | armour | " + " | ".join(f"{n} on {iname}" for n in names) + " | " +
          " | ".join(f"{rows['buildings'][tw['tower']].get('displayName', tw['tower'])} on {wood}" for tw in wf) + " |")
    print("|" + "---|" * (4 + len(fe) + len(wf)))
    for kind, e in rows["enemies"].items():
        if e.get("retired"):
            continue
        cells = []
        for tw in fe:
            c = per_kill(tw, e, e["hp"])
            cells.append("cannot" if c is None else f"{c.get(wood, 0):.2f} + {c.get(ore, 0):.2f}")
        for tw in wf:
            c = per_kill(tw, e, e["hp"])
            cells.append("cannot" if c is None else f"{c.get(wood, 0):.2f}")
        print(f"| {e.get('displayName', kind)} | {e.get('class')} | {e['hp']:g} | {e.get('armor', 0):g} | " + " | ".join(cells) + " |")
    print()


class Rocks:
    """The rocks the mines dig. Unlimited (today's rule) or a what-if: count rocks of size, growing back to size."""

    def __init__(self, rows, tech, ore_node, spec, regrow, purity_arg, mine=None):
        nd = rows["nodes"][ore_node]
        mine = mine or next((b for b in mine_rows(rows).values() if ore_node in b.get("nodeKinds", [])), {})
        self.unlimited = spec is None and rows["limits"].get("depositsUnlimited", True)
        on_map = [n for n in rows["map"].get("nodes", []) if n.get("kind") == ore_node]
        fire = need(need(rows["map"], "hearthfire", "the map"), "pos", "the map's hearthfire")
        on_map.sort(key=lambda n: math.dist(n["pos"], fire))
        if spec:
            c, _, sz = spec.lower().partition("x")
            self.count, self.size = int(c), float(sz)
            self.max = self.size
        else:
            self.count = len(on_map)
            self.size = sum(n.get("amount", 100) for n in on_map) / max(1, len(on_map))
            self.max = nd.get("maxAmount") or self.size
        near = on_map[:self.count]
        self.purity = purity_arg if purity_arg else (sum(n.get("purity", 1.0) for n in near) / len(near) if near else 1.0)
        self.near = [n["id"] for n in near]
        self.regrow = nd.get("regrowPerSecond", 0.0) if regrow is None else regrow
        self.seconds = nd.get("secondsPerItem") or mine.get("secondsPerItem", 1.0)   # the building's when the node writes none
        tech_on = mine.get("fewNodes") == 0   # the mine speed tech works only where fewNodes is 0: sim/Core/World.Belts.cs line 34
        self.speed = 1 + (sum(e["amount"] for e in tech.get("mineSpeedPct", [])) / 100.0 if tech_on else 0.0)
        self.dig = self.purity / self.seconds * self.speed   # one mine, stone a second
        self.left = [self.size] * self.count

    def second(self, mines, mul):
        """One second: each mine takes from a rock with 1 or more (mines spread over the rocks), then the rocks grow back."""
        if self.unlimited:
            return mines * self.dig
        made = 0.0
        live = [i for i in range(self.count) if self.left[i] >= 1]
        for m in range(mines):
            if not live:
                break
            i = live[m % len(live)]
            take = min(self.dig, self.left[i])
            self.left[i] -= take
            made += take
        for i in range(self.count):
            if self.left[i] < self.max:
                self.left[i] = min(self.max, self.left[i] + self.regrow * mul)
        return made


def table_s3(rows, cal, tech, fire, trees, tws, item, wood, ore, mines, rocks, nights, worst):
    wt = next((tw for tw in feeds_of(tws, item) if tw['tower'] == worst), None)
    wname = rows['buildings'][worst].get('displayName', worst)
    fe = feeds_of(tws, item)
    wf = feeds_of(tws, wood)
    iname = rows["items"].get(item, {}).get("name", item)
    mname, mrow, _ = mine_row(rows, ore)
    item_level = max(rows["items"].get(item, {}).get("level", 1), maker_level(rows, item))
    made_wood = make_wood(rows, cal, tech, fire, trees, nights)
    print(f"## S3. Each night ({rows['map'].get('name', 'map')}): {wood} and {ore} needed on {iname}s against what camps and {mines} mines make\n")
    print(f"Need: every monster of the night and the day before killed by the {iname} feed that uses the fewest {iname}s, once the fire level "
          f"allows the tower, the {iname} (level {item_level}) and its maker; a monster no {iname} feed can hurt, and every night before that "
          f"level, is killed on plain {wood} (its cheapest wood tower). Worst: every {iname} kill by {wname}s where they can hurt it. Beside it: the same night on plain {wood} only (table 3's ideal).\n")
    if rocks.unlimited:
        print(f"Rocks: today's rule, they never run out. Each {mname} digs {rocks.dig:.3f} {ore} a second (purity {rocks.purity:g}, the mean of the "
              f"map's {rocks.count} {ore} rocks, / {rocks.seconds:g} s, tech x{rocks.speed:g}).\n")
    else:
        print(f"Rocks (what-if): {rocks.count} rocks of {rocks.size:g}, growing back {rocks.regrow:g} a second x season x green shoots, up to "
              f"{rocks.max:g}; purity {rocks.purity:g} (the {rocks.count} nearest the fire: {', '.join(rocks.near)}); each {mname} digs "
              f"{rocks.dig:.3f} a second while a rock has 1 or more. Rocks start full at the first day.\n")
    print(f"| Night | fire level | season | {mname}s | {wood} need on {iname}: ideal / worst | {ore} need: ideal / worst | {wood} need, {wood} only | {wood} made (camps) | "
          f"{wood} need over made: ideal / worst | {ore} made | {ore} need over made: ideal / worst | {ore} in the pile at dawn (worst) | rocks left at dawn | rock regrowth that covers the worst, a rock a second (nodes.json today: {rocks.regrow:g}) | kills on {wood} (no {iname} feed) |")
    print("|---" * 15 + "|")
    pile = 0.0
    rocks_mines_from = mrow.get("level", 1)
    for n in range(1, max(nights) + 1):
        m = made_wood[n]
        lvl = m["level"]
        mul = regrow_mul(rows, tech, cal.season(n))
        mines_now = mines if lvl >= rocks_mines_from else 0
        made_ore = 0.0
        window = cal.day_seconds(n) + cal.dusk + cal.night_seconds(n)
        for secs in (cal.day_seconds(n), cal.dusk, cal.night_seconds(n)):
            for _ in range(int(round(secs))):
                made_ore += rocks.second(mines_now, mul)
        allowed = [tw for tw in fe if lvl >= max(tw["level"], item_level) and in_ring(rows, tw)]
        allowed_w = [tw for tw in wf if tw["level"] <= lvl and in_ring(rows, tw)]
        need_w = need_o = only_w = worst_w = worst_o = 0.0
        on_wood = set()
        for kind, count, hp, _when in monsters_of(rows, cal, n):
            e = rows["enemies"][kind]
            ow = [c for c in (per_kill(tw, e, hp) for tw in allowed_w) if c is not None]
            best_w = min(ow, key=lambda c: c.get(wood, 0)) if ow else None
            if best_w:
                only_w += best_w.get(wood, 0) * count
            os_ = [c for c in (per_kill(tw, e, hp) for tw in allowed) if c is not None]
            best = min(os_, key=size_of) if os_ else best_w
            if best is None:
                continue
            if not os_:
                on_wood.add(kind)
            need_w += best.get(wood, 0) * count
            need_o += best.get(ore, 0) * count
            wc = (per_kill(wt, e, hp) if wt is not None and wt in allowed else None) or best
            worst_w += wc.get(wood, 0) * count
            worst_o += wc.get(ore, 0) * count
        pile += made_ore - worst_o
        mw = m["day"] + m["dusk"] + m["night"]
        if n in nights:
            cover = "-" if rocks.unlimited or not worst_o else f"{worst_o / (window * rocks.count * mul):.3f}"
            left = "never runs out" if rocks.unlimited else " / ".join(f"{x:.0f}" for x in rocks.left)
            print(f"| {n} | {lvl} | {m['season']} | {mines_now} | {need_w:,.0f} / {worst_w:,.0f} | {need_o:,.0f} / {worst_o:,.0f} | {only_w:,.0f} | {mw:,.0f} | {need_w / mw:.2f} / {worst_w / mw:.2f} | "
                  f"{made_ore:,.0f} | {(format(need_o / made_ore, '.2f') + ' / ' + format(worst_o / made_ore, '.2f')) if made_ore else '-'} | {pile:,.0f} | {left} | {cover} | {', '.join(sorted(on_wood)) or '-'} |")
    print(f"\n{ore.capitalize()} in the pile carries from night to night (start 0, the map's start pile not counted, rocks full at the start); a negative pile means "
          f"that much {ore} short so far; the pile is spent at the worst need. {wood.capitalize()} made does not carry (table 3's rule).\n")


def rocks_by_season(rows, tech, rocks, mines, ore):
    print(f"## S4. What the rocks keep up once dug down, by season ({rocks.count} rocks, {mines} mines)\n")
    print(f"| Season | regrowth, {ore} a second (all rocks) | {mines} mines dig, a second | kept up, a second | in 100 s |")
    print("|---|---|---|---|---|")
    for s in (rows["seasons"].get("order") or list(rows["seasons"]["seasons"])):
        g = rocks.count * rocks.regrow * regrow_mul(rows, tech, s)
        d = mines * rocks.dig
        k = d if rocks.unlimited else min(g, d)
        print(f"| {s} | {'unlimited' if rocks.unlimited else f'{g:.3f}'} | {d:.3f} | {k:.3f} | {k * 100:.0f} |")
    print()


def stone_report(rows, cal, tech, fire, trees, tws, item, wood, nights, a):
    cost = raw_cost(rows, item)
    if not cost:
        raise SystemExit(f"nothing makes {item}")
    ores = [k for k in cost if k != wood]
    if not ores:
        raise SystemExit(f"{item} is made of {wood} only: use the wood tables")
    ore = ores[0]
    mine_name, _, ore_node = mine_row(rows, ore)
    rocks = Rocks(rows, tech, ore_node, a.rocks, a.rock_regrow, a.rock_purity)
    print(f"One {rows['items'][item].get('name', item)} is " + " + ".join(f"{v:.3f} {k}" for k, v in sorted(cost.items())) + " (through the recipe rows).\n")
    table_s2(rows, tws, item, wood, ore)
    table_s3(rows, cal, tech, fire, trees, tws, item, wood, ore, a.mines, rocks, nights, a.worst)
    rocks_by_season(rows, tech, Rocks(rows, tech, ore_node, a.rocks, a.rock_regrow, a.rock_purity), a.mines, ore)
    print("## Rocks and mines: rules read from sim/\n")
    for ln in rock_rules(rows, ore_node, mine_name):
        print("- " + ln)
    print()



# ----- the drift cases: the calculator's own figures for four small cases the rules test plays (sim-tests EconomyDriftTests) -----

def drift(rows, seconds=60):
    """JSON of the calculator's figures, on these rows with no tech and no tier:
    hits: every tower feed on every monster a plain hit reaches (no shield, no takes, no fullUpToHp: those are left out of hit_on), at the
      row's armour, and again with one unarmoured monster given armour 3 (the floor case);
    regrow: one rock in the season that grows slowest but still grows, from 1 left, after `seconds` (depositsUnlimited false);
    mine: what a mine digs in `seconds` at purity 1 (the rules test multiplies by its rock's purity);
    belt: metres and items a second on a belt in every season."""
    out = {"seconds": seconds, "hits": [], "armour": None}
    tws = [tw for tw in towers(rows, {}, {}) if rows["buildings"][tw["tower"]].get("ring", 1) <= 3]
    plain = [k for k, e in rows["enemies"].items() if isinstance(e, dict) and not e.get("retired") and not e.get("shield")
             and not e.get("takes") and e.get("ring", 1) <= 3]
    fed = {tw["tower"]: rows["buildings"][tw["tower"]]["feeds"][tw["item"]] for tw in tws}
    tws = [tw for tw in tws if not fed[tw["tower"]].get("fullUpToHp") and not rows["buildings"][tw["tower"]]["feeds"][tw["item"]].get("fullUpToHp")]
    for tw in tws:
        for k in plain:
            out["hits"].append({"tower": tw["tower"], "item": tw["item"], "enemy": k, "hit": hit_on(tw, rows["enemies"][k])})
    bare = next((k for k in plain if not rows["enemies"][k].get("armor")), None)
    if bare:
        e = dict(rows["enemies"][bare], armor=3)
        out["armour"] = {"enemy": bare, "armor": 3, "floor": ARMOUR_MIN[0],
                         "hits": [{"tower": tw["tower"], "item": tw["item"], "hit": hit_on(tw, e)} for tw in tws]}
    seasons = rows["seasons"].get("order") or list(rows["seasons"]["seasons"])
    name, mine = next(iter(mine_rows(rows).items()))
    node = next(nk for nk in mine.get("nodeKinds", []) if nk in rows["nodes"])
    nd = rows["nodes"][node]
    growing = [x for x in seasons if season_regrow(rows, x) > 0] or seasons
    slow = min(growing, key=lambda x: season_regrow(rows, x))
    grow = nd.get("regrowPerSecond", 0) * season_regrow(rows, slow)
    out["regrow"] = {"node": node, "season": slow, "start": 1, "perSecond": grow,
                     "expected": min(max(1, nd.get("maxAmount", 0)), 1 + grow * seconds)}
    secs = nd.get("secondsPerItem") or mine.get("secondsPerItem", 1.0)
    out["mine"] = {"building": name, "node": node, "perPurity": seconds / secs}
    belt = need(rows["buildings"], "belt", "buildings.json")
    out["belt"] = [{"season": x, "metresPerSecond": need(belt, "speed", "buildings.json belt") * rows["seasons"]["seasons"][x].get("beltSpeedScale", 1.0),
                    "itemsPerSecond": belt_lane(rows, {}, x)} for x in seasons]
    return out


def night_range(rows, spec):
    """--nights 1-12, cut at the map's last night row."""
    lo, _, hi = spec.partition("-")
    last = max(r["night"] for r in rows["map"]["waves"]["nights"])
    return list(range(int(lo), min(int(hi or lo), last) + 1))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--content", default=os.path.join(ROOT, "content"))
    ap.add_argument("--map", default="abbey")
    ap.add_argument("--set", action="append", default=[])
    ap.add_argument("--tech", default="")
    ap.add_argument("--tier", default="", help="tower=tier index, comma separated (0 the base)")
    ap.add_argument("--fire", default="1,1,2,2,2,2,2,2,3", help="fire level per night from night 1; the last repeats")
    ap.add_argument("--trees", type=int, default=6, help="trees in a camp's reach (not a row: a map thing)")
    ap.add_argument("--tail", type=float, default=10, help="seconds a night lasts after its last group comes out (not a row)")
    ap.add_argument("--nights", default="1-12")
    ap.add_argument("--worst", default="arrow_tower")
    ap.add_argument("--item", default="wood", help="the feed to count: wood, or a made item such as stone_arrow (wood AND stone tables)")
    ap.add_argument("--mines", type=int, default=2, help="mines on the stone (from the mine's fire level)")
    ap.add_argument("--rocks", default=None, help="what-if COUNTxSIZE, e.g. 2x150: finite rocks growing back to SIZE (default: today's rule)")
    ap.add_argument("--rock-regrow", type=float, default=None, help="what-if regrowth of a rock, a second (default nodes.json)")
    ap.add_argument("--rock-purity", type=float, default=None, help="what-if purity (default: the mean of the rocks nearest the fire)")
    ap.add_argument("--armour", action="append", default=[], help="CLASS=N: armour N on every monster of that class (armoured=3)")
    ap.add_argument("--base", default="arrow_tower=29,volley_tower=19,ballista_mast=15,camps=7,unloaders=0,belts=0")
    ap.add_argument("--share", default="0.25,0.5,1")
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--drift", action="store_true", help="JSON of the four drift cases the rules test compares with (sim-tests EconomyDriftTests)")
    ap.add_argument("--self-check", action="store_true", help="defaults are the rules' own, and a row changed in a copy moves the tables")
    a = ap.parse_args()
    folder = a.content if os.path.isabs(a.content) else os.path.join(ROOT, a.content)
    if a.self_check:
        bad = self_check(folder, a.map)
        print("self-check: " + ("all good" if not bad else f"{bad} problem(s)"))
        return 1 if bad else 0
    rows = load_rows(folder, a.map)
    for s in a.set:
        set_path(rows, s)
    ready(rows)
    for spec in a.armour:
        cls, _, n = spec.partition("=")
        for e in rows["enemies"].values():
            if isinstance(e, dict) and e.get("class") == cls:
                e["armor"] = float(n)
    if a.drift:
        print(json.dumps(drift(rows)))
        return
    tech = tech_effects(rows, [t for t in a.tech.split(",") if t])
    tiers = {k: int(v) for k, v in (p.split("=") for p in a.tier.split(",") if p)}
    tws = towers(rows, tech, tiers)
    wood = rows["nodes"][tree_row(rows, camp_row(rows)[1])[0]]["item"]   # the camps' item; --item picks the feed
    wood_feeds = [tw for tw in tws if tw["item"] == wood]
    classes = sorted({e.get("class") for e in rows["enemies"].values() if e.get("class")})
    nights = night_range(rows, a.nights)
    fire = [int(x) for x in a.fire.split(",")]
    cal = Calendar(rows, a.tail)
    print(f"# Economy tables: rows from {os.path.relpath(folder, ROOT)}, map {a.map}" + (f", changes: {'; '.join(a.set)}" if a.set else "") +
          (f", tech: {a.tech}" if a.tech else "") + (f", armour: {'; '.join(a.armour)}" if a.armour else "") + "\n")
    if a.check:
        check(rows, cal, tws, wood, wood_feeds, a.worst, a.trees)
        return
    table1(rows, tws, wood, classes)
    if a.item != wood:
        stone_report(rows, cal, tech, fire, a.trees, tws, a.item, wood, nights, a)
        return
    table2(rows, tws, wood, wood_feeds)
    table3(rows, cal, tech, fire, a.trees, wood_feeds, wood, a.worst, nights)
    base = {k: int(v) for k, v in (p.split("=") for p in a.base.split(",") if p)}
    table4(rows, tws, tech, base, [float(x) for x in a.share.split(",")], a.trees, wood)
    print("## Not a row (rules read from sim/)\n")
    for ln in NOT_A_ROW:
        print("- " + ln)
    print("\n## Left out\n")
    for ln in LEFT_OUT:
        print("- " + ln)


if __name__ == "__main__":
    sys.exit(main())
