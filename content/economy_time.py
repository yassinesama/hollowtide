"""The calculator gets a clock (25 Nov, card calculator-time; his words at the end of docs/DESIGN.md: "I want the calculator to take these
also into account so that we can also tweak ... we could have faster waves").

Per night, from the rows: each wave row's count, delaySeconds, secondsApart and follows, the road from each rift (one number per rift,
read from the map the way content/road_time.py reads it) and each monster's speed give when it reaches the towers. Three answers per
night, each a share where 1.0 is the limit:
  1. Pay: wood (and stone) needed over made, economy.py's table 3, on this base's camps.
  2. Kill: the most life reaching the towers in any 20 s against what the base takes off in 20 s at full fire.
  3. Deliver: second by second, each tower kind's stock, minus what it fires, plus its share of the belts. The share is the peak of
     (stock used + shots it wanted and could not fire) over its full stock: 1.0 is the second it runs dry.
Then one table of choices at today's prices (one more tower, a tier, a camp, a mine), and what each adds to the three answers.

Every number comes from the rows; none is typed here. Rules that are not a row are named with their sim/ file in RULES below. A field the
game needs is needed here too, and a field the game reads with a default gets that default (economy.py, RULE_DEFAULTS).

Usage (from the repo root):
  python3 -I content/economy_time.py --content unity/build/content-export/content-1ac41246 --run ~/Library/Logs/hollowtide/runs/<run>.jsonl
  python3 -I content/economy_time.py --base arrow_tower=20,volley_tower=12,ballista_mast=8,camps=6,belt_camps=4,unloaders=1
  python3 -I content/economy_time.py --base ... --tier arrow_tower=1 --item arrow_tower=stone_arrow --night 8
  python3 -I content/economy_time.py ... --tempo 0.5 --count 1.5 (or --count 7:1.2,8:1.5) --cut-from 60 --cut-for 40 --set enemies.runner.speed=5
A base key kind@T is T towers of that kind at tier T (arrow_tower@1=2: two braced arrow towers). camps: lumber camps; belt_camps: the
camps whose belt passes the towers (the rest feed the pile only); unloaders: unloaders putting wood from the pile on the tower belt.
"""
import argparse
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import economy as E  # noqa: E402

BREAK_OFF_TILES = 10   # a "with" row that writes no breakOffTiles: the rules' own constant, sim/Game/GameSettings.cs line 64 (WaveEntry.DefaultBreakOffTiles)
BUILDING_ID_BASE = (1 << 20) | (4 << 16)   # the first building's id, generation 1, kind building (4): sim/Core/Basics.cs line 103 and 112
TICKS_PER_SECOND = 20  # sim/Core/Basics.cs line 50 (SimTime.TicksPerSecond)
UNLOADS = "unloaders:"
# a base key unloaders:<item> is that many unloaders giving out that item (a bare "unloaders" gives out wood)
REFINED = "refined:"  # a base key refined:<refiner>:count is that many refiners whose output reaches the towers; refined:<refiner>:<item> the gatherers of that item feeding them
STORES = "store:"     # a base key store:<store kind> is that many stores (role store) whose stock goes out on a belt to the towers

RULES = [
    "A wave row sends count monsters in groups, group g leaving delaySeconds + g x secondsApart after nightfall: sim/Game/Sim.cs line 1170 "
    "to 1186, sim/Core/World.cs line 1033 to 1040. The time a group takes to walk out of the rift is left out.",
    f"A row that follows a kind keeps pace with one of that kind until breakOffTiles from the base (\"with\", default {BREAK_OFF_TILES} tiles; no leaves word: "
    "0, the whole road), or waits for one to attack and only then sets off (\"after\"): sim/Core/World.Pace.cs line 23 to 25, "
    "sim/Game/GameSettings.cs line 64, sim/Game/Sim.cs line 1181.",
    "Bosses (the night's \"bosses\") leave at nightfall: sim/Game/Sim.cs line 1192 to 1198.",
    "The road is the cells from the rift to limits.json wallLine nearFrom metres from the fire, as the map check counts it (content/road_time.py, check.check_breach); a "
    "monster walks it at its row's speed. Towers standing ahead of that line meet it earlier.",
    "A tier changes damage, rate, range and life (tiers[].damageScale, rateScale, rangeScale, hp), and the store of a store feed only when "
    "the step writes stockScale (storeMax x stockScale, rounded down): sim/Game/Content.cs line 686 to 691, sim/Core/World.TierStock.cs line 14 to 22.",
    "A belt carries speed x season beltSpeedScale / spacing items a second (economy.py, sim/Core/World.Belts.cs line 316); an unloader "
    "puts itemsPerSecond on its belt while the pile has the item, and nothing until an item is picked for it (UnloaderItem -1): "
    "sim/Core/World.StoreStock.cs line 101 to 107, sim/Core/World.Structures.cs line 209.",
    "His run: an UpgradeBuilding order the rules took is one step up (refused ones are in the run's .refused.jsonl); a SetUnloaderItem "
    "order's Item is the item's place in items.json (sim/Game/Sim.Orders.cs line 121 to 127).",
    "A tower shoots the first item of its feedPriority that its belt brings, and eats every item it has a feed for: "
    "buildings.json feedPriority, sim/Core/World.Towers.cs.",
]

WEAK = [
    "a splash lands on as many of one wave group as fit in its circle at the rank spacing, the group packed as it came out (a spread "
    "crowd takes fewer); a pierce bolt is one target",
    "a wall holds the monsters on foot of a road it crosses for one piece's life over their hits (at most maxAttackersPerEdge at once); "
    "climbers, pile climbers and flyers pass; a wall he took down still counts, and mending is left out",
    "the hero shoots his bow every night, never dead, at full rate",
    "every tower sees every monster: range, placement and which road a tower watches are left out; a tower that cannot reach a fight still counts",
    "a monster that reaches the towers is shot until dead; it breaks nothing, so lost towers and a burnt belt only come in through --base and --cut-from",
    "every tower of a kind gets the same share of the belts, in proportion to how many towers of that kind there are; a belt that "
    "passes the arrow towers first feeds them first in the game",
    "camps on the tower belt give the night's average cut a camp (economy.py's pooled trees); the pile behind an unloader never runs out",
    "the day's trickle is left out of answers 2 and 3 (towers fill up again by day); answer 1 counts it",
    "a tower that eats two items on its belt (stone arrows and wood) is fed by both but hits as with the better one all night",
    "a tower whose belt brings nothing it eats (a lightning tower with no copper on the tower belt) is left out, shown under the table; "
    "the hero, soldiers, walls and traps are left out too",
    "a ruin rebuilt keeps its step",
    "a store on the tower belt starts the night full of the camps' wood (storeMax, or the belt camps' cut over the day when smaller) and gives it "
    "out evenly over the night, at most itemsPerSecond; a step's own storeMax is left out",
]


# ----- the base -----

def parse_base(spec):
    base = {}
    for p in (spec or "").split(","):
        if p:
            k, _, v = p.partition("=")
            base[k.strip()] = float(v)
    return base


def step_of(row, step):
    """The row's upgrade step (1 the first of tiers), {} for none."""
    return row.get("tiers", [])[step - 1] if step > 0 else {}


def tower_keys(rows, base):
    """[(key, tower name, tier, count)] for every tower in the base."""
    out = []
    for k, n in base.items():
        name, _, t = k.partition("@")
        if name in rows["buildings"] and E.role(rows["buildings"][name]) == "tower" and n > 0:
            out.append((k, name, int(t or 0), n))
    return out


def belt_items(rows, base, per_camp, wood, seconds=None, day_seconds=None):
    """{item: items a second} the tower belt brings: the camps on it (wood), and each unloader its picked item. With seconds (the night's
    length), the hero's hand loads into towers (base key hand_loads) too: each up to his stack (hero.json stackMax) of wood, over the night;
    and the stores on the tower belt (base keys store:<kind>): each starts the night with storeMax wood (less when the belt camps cut less
    over day_seconds) and gives it out over the night, at most itemsPerSecond (sim/Core/World.StoreStock.cs line 7 to 12)."""
    out = {wood: base.get("belt_camps", base.get("camps", 0)) * per_camp}
    if seconds and base.get("hand_loads"):
        out[wood] += base["hand_loads"] * rows["hero"].get("stackMax", 10) / seconds
    for k, n in base.items():
        if seconds and k.startswith(STORES) and n > 0:
            row = rows["buildings"][k[len(STORES):]]
            stored = n * E.need(row, "storeMax", "buildings.json " + k[len(STORES):])
            if day_seconds is not None:
                stored = min(stored, base.get("belt_camps", base.get("camps", 0)) * per_camp * day_seconds)
            out[wood] += min(stored / seconds, n * E.need(row, "itemsPerSecond", "buildings.json " + k[len(STORES):]))
    for rk, made in refined_rates(rows, base, per_camp, wood).items():
        for it, v in made.items():
            out[it] = out.get(it, 0) + v
    for k, v in base.items():
        if k == "unloaders" or k.startswith(UNLOADS):
            it = k[len(UNLOADS):] if k.startswith(UNLOADS) else wood
            out[it] = out.get(it, 0) + v * E.unloader_rate(rows, v)   # unloader_rate is one unloader's
    return {k: v for k, v in out.items() if v > 0}


def refined_rates(rows, base, per_camp, wood):
    """{refiner kind: {item: a second}} the refiners on the tower belt make from what their gatherers bring (base keys refined:...): a camp
    brings per_camp wood a second, a mine one item every secondsPerItem of its node (its row's when the node writes none). The first recipe
    whose every input comes in is the one made, as fast as its scarcest input allows and no faster than count x out / seconds x the step's
    rateScale (refined:<refiner>@<step>:...; sim/Core/World.StepWork.cs MakerSpeed, rules 141)."""
    by = {}
    for k, v in base.items():
        if k.startswith(REFINED):
            rk, _, it = k[len(REFINED):].partition(":")
            by.setdefault(rk, {})[it] = v
    out = {}
    for rk, ins in by.items():
        name, _, step = rk.partition("@")
        row = rows["buildings"].get(name, {})
        speed = step_of(row, int(step or 0)).get("rateScale", 1)
        rate = {}
        for it, n in ins.items():
            if it == "count":
                continue
            if it == wood:
                rate[it] = n * per_camp
                continue
            try:
                _name, mrow, nk = E.mine_row(rows, it)
            except SystemExit:
                continue
            rate[it] = n / max(0.01, rows["nodes"][nk].get("secondsPerItem") or mrow.get("secondsPerItem", 1))
        for rec in row.get("recipes", []):
            if all(rate.get(i, 0) > 0 for i in rec["in"]):
                runs = min(rate[i] / q for i, q in rec["in"].items())
                runs = min(runs, ins.get("count", 1) * speed / max(0.01, rec.get("seconds", 1)))
                out[rk] = {i: runs * q for i, q in rec["out"].items()}
                break
    return out


def feeds_for(rows, tech, base, items, have):
    """({key: the feed entry (economy.towers) the tower of that key shoots}, [keys whose belt brings nothing they eat]).
    --item picks the feed; else the first of the tower's feedPriority that the belt brings (have), else its first feed."""
    out, idle = {}, []
    for key, name, tier, _n in tower_keys(rows, base):
        row = rows["buildings"][name]
        eats = [i for i in row.get("feedPriority", []) if i in row.get("feeds", {})] + [i for i in row.get("feeds", {}) if i not in row.get("feedPriority", [])]
        item = items.get(key) or items.get(name) or next((i for i in eats if i in have), None)
        if item is None:   # its belt brings nothing it eats: it shoots its own full store and no more (a tower starts full)
            idle.append(key)
            camp_item = rows["nodes"][E.tree_row(rows, E.camp_row(rows)[1])[0]]["item"]   # filled by hand or at the start: plain wood when it eats it
            item = camp_item if camp_item in eats else next((i for i in eats if not rows["items"].get(i, {}).get("retired")), None)
            if item is None:
                continue
        tws = [tw for tw in E.towers(rows, tech, {name: tier}) if tw["tower"] == name and tw["item"] == item]
        if not tws:
            raise SystemExit(f"--item: {name} has no feed {item}")
        out[key] = tws[0]
    return out, idle


def fed_shots(rows, base, feeds, supply):
    """{key: shots a second the belt brings that kind}: each item shared by the towers that eat it, in proportion to their count."""
    counts = {k: n for k, _name, _t, n in tower_keys(rows, base) if k in feeds}

    def eats(k, item):
        return rows["buildings"][k.partition("@")[0]].get("feeds", {}).get(item)

    out = {k: 0.0 for k in feeds}
    for item, rate in supply.items():
        eaters = sum(n for k, n in counts.items() if eats(k, item))
        for k, n in counts.items():
            f = eats(k, item)
            if f and eaters:
                out[k] += rate * n / eaters * max(1, int(f.get("shotsPerItem", 1)))
    return out


# ----- the clock: when each monster reaches the towers -----

def roads(rows, folder, overrides, paths=None):
    """{rift id: cells from the rift to the wall}. From the map like content/road_time.py, unless --road gives it. paths, when given, gets
    each read road's whole way from the rift to the fire (the walls on it, wall_holds)."""
    out = dict(overrides)
    need = [r["id"] for r in rows["map"]["rifts"] if r["id"] not in out]
    if not need:
        return out
    sys.path.insert(0, folder)
    try:
        import check  # the content folder's own map check, so the road matches the rows' map
    except ImportError:
        raise SystemExit("no check.py in the content folder to read the road: give --road rift=cells")
    m = rows["map"]
    ends = rows["limits"]["wallLine"]["nearFrom"]   # the road ends this far from the fire: the map check's line, one number in limits.json
    T = check.TERRAIN.Terrain(m)
    fire = m["hearthfire"]["pos"]
    seen = T.flood(fire, "summer")
    for r in m["rifts"]:
        if r["id"] not in need:
            continue
        cells = T.path(seen, r["pos"]) or []
        if cells and math.dist(cells[0], fire) < math.dist(cells[-1], fire):
            cells = cells[::-1]
        if paths is not None:
            paths[r["id"]] = cells
        out[r["id"]] = next((i for i, c in enumerate(cells) if math.dist(c, fire) <= ends), len(cells))
    return out


def count_mul(spec, n):
    if not spec:
        return 1.0
    if ":" not in spec:
        return float(spec)
    for p in spec.split(","):
        k, _, v = p.partition(":")
        if int(k) == n:
            return float(v)
    return 1.0


def arrivals(rows, n, road, tempo, cmul):
    """[(second it reaches the towers, kind, life)] for night n, kin of a death included (they come where the parent died). cmul: every
    row's count times it (at least one); the bosses stay as written (FTT-361: his accepted boss lives)."""
    night = E.night_row(rows, n) or {}
    en = rows["enemies"]
    tile = E.need(rows["map"], "tileMetres", "the map")
    strength = E.strength_of(rows, n)
    hp_knob = E.need(rows["limits"], "enemyHpScale", "limits.json") * E.moon_hp(rows, n)
    first = {}   # kind: (leaves at, walks) of its first one out, for the rows that follow it
    plan = []
    for rift, rs in night.get("byRift", {}).items():
        for r in rs:
            plan.append((rift, r))
    for b in night.get("bosses", []):
        plan.append((b.get("rift") or next(iter(night.get("byRift", {})), None), {"enemy": b["enemy"], "count": 1, "hpScale": b.get("hpScale", 1.0), "boss": True}))
    out = []

    def speed(kind):
        return max(0.1, en[kind].get("speed", 3))   # sim/Game/Content.cs line 358: 3 when not written

    def walk(kind, rift):
        return road[rift] * tile / speed(kind)

    for rift, r in plan:
        if not r.get("follows"):
            first.setdefault(r["enemy"], (r.get("delaySeconds", 0) * tempo, walk(r["enemy"], rift)))
    for rift, r in plan:
        kind = r["enemy"]
        count = E.wave_count(rows, r.get("count", 0))
        if not r.get("boss") and count and cmul != 1:   # a row scaled keeps at least one, as the abbey's maker does; a boss keeps its life
            count = max(1, round(count * cmul))
        groups = max(1, int(r.get("groups", 1)))
        per = [count // groups + (1 if g < count % groups else 0) for g in range(groups)]
        life = E.hp_of(en[kind]) * strength * hp_knob * r.get("hpScale", 1.0)
        dist = road[rift] * tile
        v = speed(kind)
        apart = en[kind].get("keepApartTiles", 0) * tile / v   # rules 144: one of a kind that keeps apart waits for the one ahead
        for g, c in enumerate(per):
            leave = (r.get("delaySeconds", 0) + g * r.get("secondsApart", 0)) * tempo
            at = leave + dist / v
            f = r.get("follows")
            if f and f in first:
                fl, fw = first[f]
                if r.get("leaves") == "after":
                    at = max(leave, fl + fw) + dist / v
                else:
                    bo = min(dist, (r.get("breakOffTiles", BREAK_OFF_TILES) if r.get("leaves") == "with" else 0) * tile)
                    fv = dist / fw if fw else v
                    at = max(leave + (dist - bo) / v, fl + (dist - bo) / fv) + bo / v
            for j in range(c):
                out.append((at + j * apart, kind, life, rift))
                kin = en[kind].get("onDeath")
                if kin:
                    kl = E.hp_of(en[kin["enemy"]]) * strength * hp_knob
                    for _ in range(kin.get("count", 1)):
                        out.append((at + j * apart, kin["enemy"], kl, rift))
    out.sort()
    return shelter(rows, out, tile)


def shelter(rows, arr, tile):
    """[(second, kind, life, holder, id, rift)]: id names the arrival, holder the id of the dome it shelters under (its own for a dome holder),
    -1 none; rift the one it came out of.
    A monster with a dome (domeRadiusTiles, domeCapacity) takes in up to its capacity of those on foot, not bosses, that reach the towers
    within domeGatherTiles of it (counted at its own speed); they keep inside and come with it, never before it."""
    en = rows["enemies"]
    out = [[at, kind, life, -1, i, rift] for i, (at, kind, life, rift) in enumerate(arr)]
    holders = [i for i, a in enumerate(out) if en[a[1]].get("domeRadiusTiles", 0) > 0 and en[a[1]].get("domeCapacity", 0) > 0]
    for h in holders:
        out[h][3] = h
    for h in holders:
        row = en[out[h][1]]
        gather = row.get("domeGatherTiles", 0) or row["domeRadiusTiles"] * 3   # sim/Game/Content.cs line 385
        window = gather * tile / max(0.1, row.get("speed", 3))
        near = sorted((abs(a[0] - out[h][0]), i) for i, a in enumerate(out)
                      if a[3] < 0 and abs(a[0] - out[h][0]) <= window and not en[a[1]].get("flies") and not en[a[1]].get("boss"))
        for _d, i in near[:int(row["domeCapacity"])]:
            out[i][3] = h
            out[i][0] = max(out[i][0], out[h][0])
    out.sort(key=lambda a: a[0])
    return [tuple(a) for a in out]


def domed(a, alive=None):
    """Arrival a shelters under a dome still standing (alive: holder id to True while it lives; None, a window count: every dome stands)."""
    return a[3] >= 0 and (alive is None or alive.get(a[3], True))


def hurts(rows, tw, a, under_dome):
    """One hit of this feed (or soldier) on arrival a: 0 inside a standing dome unless it goes through domes."""
    e = rows["enemies"][a[1]]
    if not E.reaches(tw, e) or (under_dome and not tw["dome"]):
        return 0.0
    return E.hit_on(tw, e, tw.get("by", "towers"))


# ----- the garrison: soldiers out at night -----

def garrison(rows, base, fire_level):
    """[(shooter, count)] of the soldiers the base's barracks have out at night, each shooter a feed like dict (economy.towers) for the
    soldier's own hit. A barracks makes its garrison rows open at the fire's level (fromLevel), up to each row's max, in the list's order;
    a fed barracks has out only fed item x soldiersPerItem of them, the fed item counted over its windowSeconds from the base's
    extractors on that item (sim/Core/World.Garrison.Fed.cs). A base key "arms" (1) gives the ironArms unit instead of the one it names
    (sim/Core/World.Garrison.Arms.cs): the iron on the belt is a base fact, not a row."""
    units = rows.get("units") or {}
    out = {}
    fed_left = None
    for name, b in rows["buildings"].items():
        have = sum(v for k, v in base.items() if k.partition("@")[0] == name)   # every step of it (a step makes soldiers faster, not more)
        if not isinstance(b, dict) or not b.get("garrison") or not have:
            continue
        cap = b.get("maxByLevel")
        n = int(min(have, cap[min(fire_level, len(cap)) - 1])) if cap else int(have)
        if n <= 0:
            continue
        fed = b.get("fed")
        if fed is not None:
            if fed_left is None:
                fed_left = math.floor(fed_items(rows, base, fed["item"]) * fed["windowSeconds"]) * fed["soldiersPerItem"]
        arms = b.get("ironArms") if base.get("arms") else None
        for _ in range(n):
            for g in b["garrison"]:
                if g.get("fromLevel", 0) > fire_level:
                    continue
                want = int(g["max"])
                if fed is not None:
                    want = min(want, fed_left)
                    fed_left -= want
                unit = arms["unit"] if arms and arms["instead"] == g["unit"] else g["unit"]
                if want > 0:
                    out[unit] = out.get(unit, 0) + want
    return [(soldier(units, u), c) for u, c in out.items()]


def hero_shooter(rows):
    """The hero's bow as a feed like dict (he fights every night beside the towers; sim/Game/Content.cs line 551 and 568: it hits flyers)."""
    h = rows["hero"]
    return {"tower": "hero", "item": None, "label": "hero", "damage": h.get("bowDamage", 10), "kind": E.need(h, "bowDamageKind", "hero.json"),
            "pierce": False, "vs": h.get("vs", {}), "rate": h.get("bowShotsPerSecond", 1), "spi": 1, "store": float("inf"),
            "air": True, "ground": True, "water": False, "dome": True, "by": "hero", "splash": 0, "chain": 0}


def targets(rows, tw, a, bunch):
    """Monsters one shot of tw hits when it lands on arrival a: a splash takes in as many of a's group (bunch: those that came out with it)
    as stand in its circle, the crowd laid out a rank spacing apart (size x 1.15 x crowdSpacing, sim/Core/World.cs line 877); a chain
    jumps on to chain more of them. Else one."""
    if tw.get("splash"):
        e = rows["enemies"][a[1]]
        d = e.get("size", 0.8) * 1.15 * max(0.5, E.need(rows["limits"], "crowdSpacing", "limits.json"))
        return max(1.0, min(bunch, math.pi * tw["splash"] ** 2 / (d * d)))
    if tw.get("chain"):
        return min(bunch, 1 + tw["chain"])
    return 1.0


def bunches(arr):
    """{(second, rift): how many came out together}: a wave group, the crowd a splash lands in."""
    out = {}
    for a in arr:
        k = (round(a[0], 1), a[5])
        out[k] = out.get(k, 0) + 1
    return out


def walled(ctx, n):
    """{rift: wall row} of the rifts whose road his walls cross before night n (the strongest wall on it). His walls from his run."""
    rows = ctx["rows"]
    rows_w = rows["buildings"].get("walls", {})
    out = {}
    for k, p0, p1 in (ctx.get("walls") or {}).get(n, []):
        w = rows_w.get(k)
        if not w:
            continue
        for rift, cells in (ctx.get("paths") or {}).items():
            if any(seg_dist(c, p0, p1) <= 1.0 for c in cells):
                if rift not in out or w.get("hp", 100) > out[rift].get("hp", 100):
                    out[rift] = w
    return out


def seg_dist(c, a, b):
    ax, ay, bx, by = a[0], a[1], b[0], b[1]
    dx, dy = bx - ax, by - ay
    ln = dx * dx + dy * dy
    t = 0 if not ln else max(0, min(1, ((c[0] - ax) * dx + (c[1] - ay) * dy) / ln))
    return math.dist(c, (ax + dx * t, ay + dy * t))


def wall_hold(rows, wall, held):
    """Seconds a wall piece holds these monsters on foot: its life over what they take off it a second, at most maxAttackersPerEdge at once
    (0 no limit). One that climbs, or piles and climbs, or flies, is not held (those are left out of held by the caller)."""
    if not held:
        return 0.0
    en = rows["enemies"]
    dps = sorted((en[a[1]].get("damage", 1) * en[a[1]].get("attacksPerSecond", 1) for a in held), reverse=True)
    m = wall.get("maxAttackersPerEdge", 0) or len(dps)
    hit = sum(dps[:m])
    return wall.get("hp", 100) / hit if hit else 0.0


def held_by_wall(rows, a):
    e = rows["enemies"][a[1]]
    return not (e.get("flies") or e.get("climbs") or e.get("pileClimbs"))


def soldier(units, name):
    """A soldier's hit as a feed like dict, so the tower readers (economy.hit_on, reaches) take it; a dome does not stop it."""
    u = units[name]
    return {"tower": name, "item": None, "label": u.get("displayName", name), "damage": u.get("damage", 5),
            "kind": u.get("damageKind", "physical"), "pierce": False, "vs": u.get("vs", {}), "rate": u.get("attacksPerSecond", 1),
            "spi": 1, "store": float("inf"), "air": bool(u.get("hitsAir")), "ground": True, "water": False, "dome": True, "by": "units",
            "splash": 0, "chain": 0}


def fed_items(rows, base, item):
    """Items a second of this item from the base's extractors on it: count x step rateScale / the node's secondsPerItem (its building's when
    the node writes none; sim/Core/World.StoreStock.cs line 133, the step's rate from sim/Core/World.StepWork.cs)."""
    total = 0.0
    for key, n in base.items():
        name, _, t = key.partition("@")
        b = rows["buildings"].get(name)
        if not isinstance(b, dict) or E.role(b) != "gatherer":
            continue
        for nk in b.get("nodeKinds", []):
            node = rows["nodes"].get(nk, {})
            if node.get("item") != item:
                continue
            tier = b.get("tiers", [])[int(t) - 1] if t and int(t) > 0 else {}
            total += n * tier.get("rateScale", 1) / max(0.01, node.get("secondsPerItem") or b.get("secondsPerItem", 1))
            break
    return total


# ----- answer 2: kill -----

def kill_share(rows, arr, feeds, base, window=20.0, soldiers=(), walls=None):
    """Max over windows of [t, t + window) of life reaching the towers over what the base takes off in the window at full fire: its towers
    (nothing into a dome, unless the feed goes through domes; a splash or a chain hits more of a group, targets) and the soldiers and the
    hero (soldiers). walls ({rift: wall row}, walled): the monsters on foot of a walled road stand at its wall for wall_hold seconds, so the
    towers have the window and that hold to kill them."""
    counts = {k: n for k, _name, _t, n in tower_keys(rows, base)}
    shooters = [(tw, counts[k]) for k, tw in feeds.items()] + list(soldiers)
    group = bunches(arr)
    best = (0.0, 0.0, 0.0, 0.0)
    times = sorted({a[0] for a in arr})
    for t0 in times:
        inside = [a for a in arr if t0 <= a[0] < t0 + window]
        life = 0.0
        for rift in {a[5] for a in inside}:
            here = [a for a in inside if a[5] == rift]
            held = [a for a in here if walls and rift in walls and held_by_wall(rows, a)]
            hold = wall_hold(rows, walls[rift], held) if held else 0.0
            life += sum(a[2] for a in here if a not in held) + sum(a[2] for a in held) * window / (window + hold)
        cap = 0.0
        for tw, n in shooters:
            hits = [(hurts(rows, tw, a, domed(a)) * targets(rows, tw, a, group[(round(a[0], 1), a[5])]), a[2]) for a in inside]
            w = sum(l for h, l in hits if h > 0)
            if w:
                cap += n * tw["rate"] * window * sum(h * l for h, l in hits) / w
        share = life / cap if cap else float("inf")
        if share > best[0]:
            best = (share, t0, life, cap)
    return best


# ----- answer 3: deliver -----

def deliver(rows, arr, feeds, base, fed, cut, cap_s, step=1.0, soldiers=()):
    """Second by second: monsters wait in arrival order; each tower kind shoots the first one it can reach and hurt, from its stock;
    the belts bring each kind fed[kind] shots a second (fed_shots); the garrison's soldiers (garrison) hit too, with no stock. A dome's
    holder and those under it take nothing from a feed that does not go through domes until the holder dies. Returns per kind: share,
    first dry second, seconds dry, and a trace every 10 s."""
    counts = {k: n for k, _name, _t, n in tower_keys(rows, base)}
    full = {k: counts[k] * tw["store"] for k, tw in feeds.items()}
    stock = dict(full)
    used_peak = {k: 0.0 for k in feeds}
    unmet = {k: 0.0 for k in feeds}
    first_dry = {k: None for k in feeds}
    dry = {k: 0.0 for k in feeds}
    queue = []   # [second, kind, life left, holder, id, rift]: an arrival, its life going down
    group = bunches(arr)
    alive = {}   # dome holder id: True while it lives
    i, t = 0, 0.0
    trace = []
    killed_at = None

    def fire(tw, shots):
        """shots of tw into the queue: the first it can hurt, the damage running on to the next (no overkill lost: a stand in)."""
        hit = lambda q: hurts(rows, tw, q, domed(q, alive))
        target = next((q for q in queue if q[2] > 0 and hit(q) > 0), None)
        if target is None or shots <= 0:
            return
        first = hit(target)
        dmg = shots * first * targets(rows, tw, target, group[(round(target[0], 1), target[5])])
        for q in queue:
            if dmg <= 0:
                break
            hq = hit(q) if q[2] > 0 else 0
            if hq > 0:
                take = min(q[2], dmg * hq / first)
                q[2] -= take
                dmg -= take * first / hq
                if q[2] <= 1e-6 and q[4] in alive:
                    alive[q[4]] = False   # its dome falls: those under it can be shot

    while t < cap_s:
        while i < len(arr) and arr[i][0] <= t:
            queue.append(list(arr[i]))
            if arr[i][3] == arr[i][4]:
                alive[arr[i][4]] = True
            i += 1
        feeding = not (cut[0] is not None and cut[0] <= t < cut[0] + cut[1])
        for k, tw in feeds.items():
            if feeding:
                stock[k] = min(full[k], stock[k] + fed[k] * step)
            if not any(q[2] > 0 and hurts(rows, tw, q, domed(q, alive)) > 0 for q in queue):
                continue
            want = counts[k] * tw["rate"] * step
            shot = min(want, stock[k])
            stock[k] -= shot
            if shot < want - 1e-9:
                unmet[k] += want - shot
                dry[k] += step * (1 - shot / want)
                if first_dry[k] is None:
                    first_dry[k] = t
            used_peak[k] = max(used_peak[k], (full[k] - stock[k] + unmet[k]) / full[k] if full[k] else 0)
            fire(tw, shot)
        for sw, n in soldiers:
            fire(sw, n * sw["rate"] * step)
        queue = [q for q in queue if q[2] > 1e-6]
        if int(t) % 10 == 0:
            trace.append((t, {k: stock[k] / full[k] if full[k] else 0 for k in feeds}, sum(q[2] for q in queue)))
        t += step
        if i >= len(arr) and not queue:
            killed_at = t
            break
    left = sum(q[2] for q in queue)
    return {"share": used_peak, "first_dry": first_dry, "dry": dry, "trace": trace, "ends": killed_at, "left": left}


# ----- answer 1: pay -----

def pay(rows, cal, tech, fire, trees, n, base, feeds, wood, made_wood, mines, rocks_spec, cmul=1.0):
    """Wood (and stone) needed over made for night n: every monster of the night (its rows' counts times cmul) and the day before killed
    by the base feed that costs the least (economy.py's ideal), made by this base's camps (all of them, pile and towers)."""
    m = made_wood[n]
    camps = base.get("camps", m["camps"])
    made = (m["day"] + m["dusk"] + m["night"]) * (camps / m["camps"] if m["camps"] else 0)
    tws = list(feeds.values())
    need = {}
    bosses = {b["enemy"] for b in (E.night_row(rows, n) or {}).get("bosses", [])}
    for kind, count, hp, when in E.monsters_of(rows, cal, n):
        count *= cmul if when == "night" and not (count == 1 and kind in bosses) else 1
        e = rows["enemies"][kind]
        ok = [c for c in (E.per_kill(tw, e, hp) for tw in tws) if c is not None]
        if not ok:
            continue
        best = min(ok, key=E.size_of)
        for k, v in best.items():
            need[k] = need.get(k, 0) + v * count
    shares = {wood: need.get(wood, 0) / made if made else float("inf")}
    ores = [k for k in need if k != wood]
    for ore in ores:
        try:
            _name, mrow, node = E.mine_row(rows, ore)
        except SystemExit:
            continue
        n_mines = mines_cap(rows, mrow, node, fire[min(n, len(fire)) - 1], int(base.get("mines", mines)))
        r = E.Rocks(rows, tech, node, rocks_spec, None, None)
        window = cal.day_seconds(n) + cal.dusk + cal.night_seconds(n)
        made_o = sum(r.second(n_mines, E.regrow_mul(rows, tech, cal.season(n))) for _ in range(int(window)))
        shares[ore] = need[ore] / made_o if made_o else float("inf")
    return max(shares.values()), shares, need, made


# ----- one night, all three answers -----

def capped(rows, base, fire_level):
    """(the base with its camps cut to the camp row's maxByLevel at this fire level, {key: (asked, allowed)} for what was cut): no more camps
    may stand than the rules let build (sim/Game/Sim.Bills.cs line 77 to 89). The mines' cap is in pay(), by the ore's node."""
    _name, camp = E.camp_row(rows)
    cap = E.gather_cap(camp, fire_level)
    if cap is None or base.get("camps", 0) <= cap:
        return base, {}
    out = dict(base, camps=cap)
    if "belt_camps" in base:
        out["belt_camps"] = min(base["belt_camps"], cap)
    return out, {"camps": (base["camps"], cap)}


def mines_cap(rows, mrow, nk, fire_level, mines):
    """The mines that may work this node kind at this fire level: maxByLevel, counted only on the kinds maxByLevelOn names (all when it names
    none): sim/Game/Sim.Bills.cs line 102 to 108 (rules 121)."""
    cap = E.gather_cap(mrow, fire_level)
    if cap is None or (mrow.get("maxByLevelOn") and nk not in mrow["maxByLevelOn"]):
        return mines
    return min(mines, cap)


class Night:
    def __init__(self, ctx, n, base, items, tiers_extra=None, count=None):
        """count: every night row's count times this (else --count's for night n)."""
        rows, a = ctx["rows"], ctx["a"]
        self.n = n
        mw = ctx["made"][n]
        fire_level = ctx["fire"][min(n, len(ctx["fire"])) - 1]
        base, self.capped = capped(rows, base, fire_level)
        self.base = base
        per_camp = mw["night"] / ctx["cal"].night_seconds(n) / mw["camps"] if mw["camps"] else 0
        supply = belt_items(rows, base, per_camp, ctx["wood"], (ctx.get("his_night") or {}).get(n) or ctx["cal"].night_seconds(n),
                            ctx["cal"].day_seconds(n))
        lanes = base.get("lanes", 0)
        lane = E.belt_lane(rows, ctx["tech"], ctx["cal"].season(n))
        raw = sum(supply.values())
        if lanes and raw > lanes * lane:
            supply = {k: v * lanes * lane / raw for k, v in supply.items()}
        self.supply = supply
        self.per_camp = per_camp
        feeds, self.idle = feeds_for(rows, ctx["tech"], base, items, set(supply))
        self.feeds = feeds
        cmul = count_mul(a.count, n) if count is None else count
        arr = arrivals(rows, n, ctx["road"], a.tempo, cmul)
        self.arr = arr
        self.soldiers = garrison(rows, base, fire_level)
        if base["hero"] if "hero" in base else rows.get("hero"):   # a base key hero=0 leaves him out
            self.soldiers.append((hero_shooter(rows), 1))
        self.walls = walled(ctx, n)
        self.kill = kill_share(rows, arr, feeds, base, soldiers=self.soldiers, walls=self.walls) if arr else (0, 0, 0, 0)
        cap = ctx["cal"].cap
        self.dl = deliver(rows, arr, feeds, base, fed_shots(rows, base, feeds, supply), (a.cut_from, a.cut_for), cap, soldiers=self.soldiers)
        self.pay, self.pay_by, self.need, self.made = pay(rows, ctx["cal"], ctx["tech"], ctx["fire"], a.trees, n, base, feeds, ctx["wood"],
                                                          ctx["made"], a.mines, a.rocks, cmul)

    def worst(self):
        return max(self.pay, self.kill[0], self.deliver_share())

    def deliver_share(self):
        return max(self.dl["share"].values() or [0])


def name_of(rows, key):
    name, _, t = key.partition("@")
    b = rows["buildings"].get(name, {})
    dn = b.get("displayName", name)
    if t:
        dn += f" ({b['tiers'][int(t) - 1].get('name', 'tier ' + t)})"
    return dn


def unloaders_text(rows, base):
    parts = [f"{int(v)} {rows['items'].get(k[len(UNLOADS):], {}).get('name', k[len(UNLOADS):]).lower()}" for k, v in base.items() if k.startswith(UNLOADS)]
    if base.get("unloaders"):
        parts.append(f"{int(base['unloaders'])} wood")
    if base.get("unloaders_idle"):
        parts.append(f"{int(base['unloaders_idle'])} with nothing picked")
    return ", ".join(parts) or "0"


def supply_text(rows, supply):
    return ", ".join(f"{v:.2f} {rows['items'].get(k, {}).get('name', k).lower()}" for k, v in supply.items()) or "nothing"


def fmt_share(x):
    if x == float("inf"):
        return "cannot"
    mark = " (over)" if x >= 1 else ""
    return f"{x:.2f}{mark}"


def table_nights(ctx, nights_):
    rows = ctx["rows"]
    print("## A. Each night: the three answers (1.0 is the limit)\n")
    print("Pay: wood (and stone) needed over made by the base's camps. Kill: the hardest 20 s, life reaching the towers over what the "
          "towers take off at full fire. Deliver: the tower kind closest to running dry; 1.0 or more means it ran dry.\n")
    keys = sorted({k for nt in nights_ for k in nt.feeds}, key=lambda k: name_of(rows, k))
    his = ctx.get("his_night", {})
    print("| Night | base | pay | kill (hardest 20 s from second) | deliver | " + " | ".join(f"{name_of(rows, k)}: dry from second, for s" for k in keys) +
          " | belts bring, a second | night over at second |" + (" his night lasted, s |" if his else ""))
    print("|" + "---|" * (7 + len(keys) + (1 if his else 0)))
    for nt in nights_:
        cells = []
        for k in keys:
            if k not in nt.feeds:
                cells.append("-")
                continue
            fd = nt.dl["first_dry"][k]
            cells.append("never" if fd is None else f"{fd:.0f}, {nt.dl['dry'][k]:.0f}")
        tw = ", ".join(f"{int(n)} {name_of(rows, k).lower()}" for k, _nm, _t, n in tower_keys(rows, nt.base))
        ends = f"{nt.dl['ends']:.0f}" if nt.dl["ends"] else f"not cleared ({nt.dl['left']:,.0f} life left)"
        print(f"| {nt.n} | {tw}; {int(nt.base.get('camps', 0))} camps ({int(nt.base.get('belt_camps', nt.base.get('camps', 0)))} on the tower belt), "
              f"unloaders: {unloaders_text(rows, nt.base)} | {fmt_share(nt.pay)} | {fmt_share(nt.kill[0])} ({nt.kill[1]:.0f}) | "
              f"{fmt_share(nt.deliver_share())} | " + " | ".join(cells) + f" | {supply_text(rows, nt.supply)} | {ends} |" +
              (f" {his[nt.n]:.0f} |" if his and nt.n in his else " - |" if his else ""))
    print()
    for nt in nights_:
        if nt.idle:
            print(f"- Night {nt.n}: the tower belt brings nothing they eat, they shoot only their own full store: " + ", ".join(name_of(rows, k).lower() for k in nt.idle))
    if any(nt.idle for nt in nights_):
        print()


def table_clock(ctx, nt):
    rows = ctx["rows"]
    print(f"## B. Night {nt.n}, every 10 s: life waiting at the towers and each kind's stock (share of full)\n")
    keys = list(nt.feeds)
    print("| Second | life reaching the towers in these 10 s | life waiting | " + " | ".join(name_of(rows, k) for k in keys) + " |")
    print("|" + "---|" * (3 + len(keys)))
    for t, st, waiting in nt.dl["trace"]:
        come = sum(a[2] for a in nt.arr if t <= a[0] < t + 10)
        print(f"| {t:.0f} | {come:,.0f} | {waiting:,.0f} | " + " | ".join(f"{st[k]:.2f}" for k in keys) + " |")
    print()


def price(rows, cost):
    """{raw: amount} of a price (wood 40, plank 8) through the recipes."""
    out = {}
    for item, n in (cost or {}).items():
        for k, v in (E.raw_cost(rows, item) or {item: 1.0}).items():
            out[k] = out.get(k, 0) + v * n
    return out


def table_choices(ctx, n, base, items):
    rows = ctx["rows"]
    now = Night(ctx, n, base, items)
    print(f"## C. Night {n}: what one more thing adds, at today's prices\n")
    print(f"Today on night {n}: pay {fmt_share(now.pay)}, kill {fmt_share(now.kill[0])}, deliver {fmt_share(now.deliver_share())}. "
          "Each line adds one thing to the base and gives the three answers again (lower is better). A tier is one tower of that kind "
          "taken to that tier (its price only; the tower stays). Pay kills each monster with the cheapest tower kind in the base, so one "
          "cheaper tower moves pay as if it did all those kills: read pay's change as a direction, kill and deliver as amounts.\n")
    print("| Choice | cost, wood | cost, other | pay | kill | deliver | what changes |")
    print("|---|---|---|---|---|---|---|")
    wood = ctx["wood"]
    lines = []
    for key, name, tier, cnt in tower_keys(rows, base):
        b = rows["buildings"][name]
        lines.append((f"one more {name_of(rows, key).lower()}", price(rows, b.get("cost")) if tier == 0 else
                      {k: v for k, v in price(rows, b.get("cost")).items()}, {**base, key: cnt + 1}, ""))
        for ti, tr in enumerate(b.get("tiers", []), start=1):
            if ti <= tier:
                continue
            nb = dict(base)
            nb[key] = cnt - 1
            nk = f"{name}@{ti}"
            nb[nk] = nb.get(nk, 0) + 1
            what = ", ".join(f"{w} x{tr[f]:g}" for w, f in (("damage", "damageScale"), ("rate", "rateScale"), ("range", "rangeScale")) if tr.get(f, 1) != 1)
            lines.append((f"one {name_of(rows, name).lower()} to {tr.get('name', 'tier')}", price(rows, tr.get("price") or tr.get("cost")), nb,
                          (what or "life only") + "; stock the same"))
    camp_name, camp = E.camp_row(rows)
    lines.append(("one more lumber camp on the tower belt", price(rows, camp.get("cost")),
                  {**base, "camps": base.get("camps", 0) + 1, "belt_camps": base.get("belt_camps", base.get("camps", 0)) + 1},
                  f"+{now.per_camp:.2f} wood a second on the belt (the night's average a camp)"))
    for mname, mrow in E.mine_rows(rows).items():
        lines.append((f"one more {mrow.get('displayName', mname).lower()}", price(rows, mrow.get("cost")),
                      {**base, "mines": base.get("mines", ctx["a"].mines) + 1},
                      "what it digs only: changes pay when a tower shoots a feed made of it"))
    for label, cost, nb, what in lines:
        items2 = dict(items)
        for k in nb:
            if "@" in k and k.split("@")[0] in items:
                items2.setdefault(k, items[k.split("@")[0]])
        nt = Night(ctx, n, nb, items2)
        other = ", ".join(f"{v:.0f} {rows['items'].get(k, {}).get('name', k).lower()}" for k, v in sorted(cost.items()) if k != wood) or "-"
        print(f"| {label} | {cost.get(wood, 0):.0f} | {other} | {fmt_share(nt.pay)} | {fmt_share(nt.kill[0])} | "
              f"{fmt_share(nt.deliver_share())} | {what} |")
    print()


# ----- his game: the base at each dusk from his orders -----

def base_from_run(path, rows, perf=None, states=None):
    """{night: base} from a run's orders (.jsonl): what he placed and removed before each nightfall, the camps whose first belt runs past
    the towers instead of straight into the storehouse, the unloaders. Nightfall ticks come from the run's .perf.jsonl (day and phase per
    sample). A RetryNight takes the game back to the last .state save before the next order: orders after that tick are dropped."""
    lines = [json.loads(x) for x in open(path)]
    head, cmds = lines[0], lines[1:]
    stem = path[:-len(".jsonl")]
    perf = perf or stem + ".perf.jsonl"
    saves = sorted(int(f.rsplit(".", 2)[-2]) for f in os.listdir(os.path.dirname(path)) if f.startswith(os.path.basename(stem) + ".") and f.endswith(".state"))
    refused = set()
    rp = stem + ".refused.jsonl"
    if os.path.exists(rp):
        for x in open(rp):
            r = json.loads(x)
            if r.get("from") == "sim" and r.get("tried") == "PlaceBuilding":
                refused.add((r["tick"], r.get("kind")))
            elif r.get("from") == "sim" and r.get("tried") in ("UpgradeBuilding", "SetUnloaderItem"):
                refused.add((r["tick"], r["args"]["Id"]))
            elif r.get("from") == "sim" and r.get("tried") == "HeroUnload":
                refused.add((r["tick"], r["args"].get("TargetId")))
    kept = []
    for i, c in enumerate(cmds):
        if c["cmd"] == "RetryNight":
            nxt = next((d["tick"] for d in cmds[i + 1:]), c["tick"])
            back = max([s for s in saves if s <= nxt] or [0])
            kept = [d for d in kept if d["tick"] <= back]
            continue
        kept.append(c)
    nightfall, dawn = {}, {}
    for x in open(perf):
        r = json.loads(x)
        if r.get("kind") == "sample" and r.get("phase") == 2:
            nightfall.setdefault(r["day"], r["tick"])
        elif r.get("kind") == "sample" and r.get("phase") == 0:
            dawn.setdefault(r["day"], r["tick"])
    lasted = {n: (dawn[n + 1] - t) / TICKS_PER_SECOND for n, t in nightfall.items() if n + 1 in dawn}
    # Ids: the map's buildings first (the fire is the first id), then each placement that the rules took, in order.
    first_id = None
    for c in kept:
        for key in ("ReleasedOn", "TargetId"):
            v = c["args"].get(key)
            if v and (first_id is None or v < first_id) and v >= BUILDING_ID_BASE and v < BUILDING_ID_BASE + 4096:
                first_id = v
    first_id = BUILDING_ID_BASE if first_id is None else first_id
    # The first id is the fire (the goal, sim/Game/Sim.cs places it first), then the map's prebuilt buildings.
    goal = next((k for k, b in rows["buildings"].items() if isinstance(b, dict) and E.role(b) == "fire"), None)
    pre = [{"kind": goal, "pos": rows["map"]["hearthfire"]["pos"]}] + rows["map"].get("prebuilt", {}).get("buildings", [])
    ids = {first_id + i: (b["kind"], 0, b.get("pos")) for i, b in enumerate(pre)}
    nid = first_id + len(pre)
    placed = []
    for c in sorted(kept, key=lambda d: d["tick"]):
        if c["cmd"] == "PlaceBuilding":
            k = c["args"]["Kind"]
            if (c["tick"], k) in refused:
                continue
            ids[nid] = (k, c["tick"], [c["args"]["Pos"]["x"], c["args"]["Pos"]["y"]])
            placed.append((c["tick"], nid))
            nid += 1
    removed = {c["args"]["Id"]: c["tick"] for c in kept if c["cmd"] == "Remove" and c["args"]["Id"] in ids}
    rebuilt = []
    for c in kept:
        if c["cmd"] in ("Rebuild", "RebuildAll"):
            for i in c["args"].get("Ids", [c["args"].get("Id")]):
                if i in ids:
                    rebuilt.append((c["tick"], ids[i][0]))
    # Where each building stands at a tick: his MoveBuilding orders move it (FTT-342: his towers moved beside a new belt).
    moves = sorted((c["tick"], c["args"]["Id"], [c["args"]["Pos"]["x"], c["args"]["Pos"]["y"]]) for c in kept if c["cmd"] == "MoveBuilding")
    belts = [(c["tick"], c["args"]["Points"]) for c in kept if c["cmd"] == "PlaceBelt"]
    belts += [(c["tick"], [c["args"]["Pos"], c["args"]["Pos"]]) for c in kept if c["cmd"] == "PlaceBeltPiece"]
    belts += [(0, [{"x": p[0], "y": p[1]} for p in b]) for b in rows["map"].get("prebuilt", {}).get("belts", [])]

    def standing(tick):
        out = {}
        for i, (k, t, p) in ids.items():
            if t > tick or (i in removed and removed[i] <= tick) or p is None:
                continue
            for t2, j, q in moves:
                if j == i and t2 <= tick:
                    p = q
            out[i] = (k, p)
        return out

    def camps_on_towers(tick):
        return fed_by_belts(rows, standing(tick), [pts for t, pts in belts if t < tick], camp_name)
    ups = [(c["tick"], c["args"]["Id"]) for c in kept if c["cmd"] == "UpgradeBuilding" and (c["tick"], c["args"]["Id"]) not in refused]
    picks = sorted((c["tick"], c["args"]["Id"], c["args"]["Item"]) for c in kept if c["cmd"] == "SetUnloaderItem" and (c["tick"], c["args"]["Id"]) not in refused)
    item_names = list(rows["items"])
    camp_name = E.camp_row(rows)[0]
    mines = E.mine_rows(rows)
    out = {}
    for n, tick in sorted(nightfall.items()):
        base = {}
        on_towers, refined, stores = camps_on_towers(tick)
        for _j, sk in stores.items():   # a store on the camps' way to the towers: its stock goes out to them by night
            base[STORES + sk] = base.get(STORES + sk, 0) + 1
        for rk, r in refined.items():   # a refiner whose output reaches the towers: how many, and the gatherers of each item it takes in
            for it, v in r.items():
                base[f"{REFINED}{rk}:{it}"] = v
        for i, (k, t, _p) in ids.items():
            if t > tick or (i in removed and removed[i] <= tick):
                continue
            b = rows["buildings"].get(k, {})
            step = min(len(b.get("tiers", [])), sum(1 for t2, j in ups if j == i and t2 <= tick))
            if E.role(b) in ("tower", "barracks"):
                key = f"{k}@{step}" if step else k
                base[key] = base.get(key, 0) + 1
            elif k == camp_name:
                # a camp at a step works at the step's rateScale (sim/Core/World.StepWork.cs): it counts as that share of a camp
                rate = b["tiers"][step - 1].get("rateScale", 1) if step else 1
                base["camps"] = base.get("camps", 0) + rate
                if i in on_towers:
                    base["belt_camps"] = base.get("belt_camps", 0) + rate
            elif E.role(b) == "unloader":
                pick = next((it for t2, j, it in reversed(picks) if j == i and t2 <= tick), -1)
                key = UNLOADS + item_names[pick] if 0 <= pick < len(item_names) else "unloaders_idle"
                base[key] = base.get(key, 0) + 1
            elif k in mines:
                rate = b["tiers"][step - 1].get("rateScale", 1) if step else 1
                base["mines"] = base.get("mines", 0) + rate
            elif E.role(b) == "gatherer":   # any other gatherer (the fishing machine): by its name and step, for garrison()
                key = f"{k}@{step}" if step else k
                base[key] = base.get(key, 0) + 1
        # The hero's loads into a tower during this night (HeroUnload orders the rules took): each hands over up to his stack.
        loads = sum(1 for c in kept if c["cmd"] == "HeroUnload" and tick <= c["tick"] < dawn.get(n + 1, 10 ** 9)
                    and (c["tick"], c["args"].get("TargetId")) not in refused and c["args"].get("TargetId") in ids
                    and E.role(rows["buildings"].get(ids[c["args"]["TargetId"]][0])) == "tower")
        if loads:
            base["hand_loads"] = loads
        base.setdefault("belt_camps", 0)
        out[n] = base
    grows = sorted(c["tick"] for c in kept if c["cmd"] == "GrowHearthfire")
    fire = {n: 1 + sum(1 for g in grows if g < tick) for n, tick in nightfall.items()}
    # His walls at each nightfall: [(kind, (x0, y0), (x1, y1))] of every wall he drew (a wall he took down or lost is still counted).
    drawn = [(c["tick"], c["args"]["Kind"], c["args"]["Points"]) for c in kept if c["cmd"] == "PlaceWall"]
    walls = {n: [(k, (a["x"], a["y"]), (b["x"], b["y"])) for t, k, pts in drawn if t < tick for a, b in zip(pts, pts[1:])]
             for n, tick in nightfall.items()}
    return out, nightfall, rebuilt, fire, head, lasted, walls


def belt_cells(pts):
    """The tile centres a belt drawn through these points lies on, in its direction."""
    out = []
    for a, b in zip(pts, pts[1:]):
        x0, y0, x1, y1 = a["x"], a["y"], b["x"], b["y"]
        steps = int(max(abs(x1 - x0), abs(y1 - y0))) or 1
        for s in range(steps + 1):
            c = (round(x0 + (x1 - x0) * s / steps, 1), round(y0 + (y1 - y0) * s / steps, 1))
            if not out or out[-1] != c:
                out.append(c)
    return out


def beside(cell, pos, tiles):
    """This belt tile touches the building of this many tiles standing at pos (its footprint and the ring of tiles round it)."""
    reach = tiles / 2 + 0.5   # a belt tile's centre is half a tile out from the footprint's edge
    return abs(cell[0] - pos[0]) <= reach + 0.01 and abs(cell[1] - pos[1]) <= reach + 0.01


def fed_by_belts(rows, standing, belts, camp_name):
    """What his belts bring to his towers: ({camp id} of the camps whose wood reaches a tower as it is, {refiner kind: {"count": refiners,
    item: gatherers of it}} for the refiners whose output reaches a tower, with the gatherers whose items go into them, {store id: kind} of
    the stores that wood runs through on its way).
    A gatherer's belt is followed tile by tile: on through a belt that starts on or beside the tile where another ends, on through a
    junction (a row with shape junction) standing on a tile of the chain to every belt that starts on or beside it, and on out of a store
    that keeps its own stock (storeMax: it gives out on any belt drawn out of it, sim/Core/World.StoreStock.cs line 7 to 12). A refiner it
    runs into takes it in and its own belts out are followed the same way. A tower beside a tile of the chain takes from it (rules 23,
    sim/Core/World.Belts.cs line 511 to 514). A mine's item is the item of the map node nearest it. standing: {id: (kind, pos)}; belts:
    [points]."""
    B = rows["buildings"]
    lines = [cs for cs in (belt_cells(pts) for pts in belts) if cs]
    tiles = lambda k: B.get(k, {}).get("tiles", 1)
    towers = [(p, tiles(k)) for k, p in standing.values() if E.role(B.get(k)) == "tower"]
    stores = {i: (k, p) for i, (k, p) in standing.items() if E.role(B.get(k)) == "store"}
    refiners = {i: (k, p) for i, (k, p) in standing.items() if E.role(B.get(k)) == "refiner"}
    joins = [p for k, p in standing.values() if E.role(B.get(k)) == "belt piece"]
    out_of = lambda pos, t: [cs for cs in lines if beside(cs[0], pos, t)]

    def follow(start_lines):
        """(a tower takes from the chain, {refiner id} the chain runs into, {store id} it runs through)."""
        seen, seen_stores, todo, into, hits = set(), set(), list(start_lines), set(), False
        while todo:
            cs = todo.pop()
            if id(cs) in seen:
                continue
            seen.add(id(cs))
            hits = hits or any(beside(c, p, t) for c in cs[1:] for p, t in towers)
            end = cs[-1]
            todo += [o for o in lines if math.dist(o[0], end) <= 1.01]
            for j in joins:
                if any(math.dist(c, j) <= 1.01 for c in cs):
                    todo += [o for o in lines if math.dist(o[0], j) <= 1.01]
            for j, (k, p) in stores.items():
                if j not in seen_stores and beside(end, p, tiles(k)):
                    seen_stores.add(j)
                    todo += out_of(p, tiles(k))
            into |= {j for j, (k, p) in refiners.items() if beside(end, p, tiles(k))}
        return hits, into, seen_stores

    def item_of(k, p):
        if k == camp_name:
            return rows["nodes"][E.tree_row(rows, E.camp_row(rows)[1])[0]]["item"]
        near = min(rows["map"].get("nodes", []), key=lambda n: math.dist(n["pos"], p), default=None)
        return rows["nodes"].get(near["kind"], {}).get("item") if near else None

    camps, fed, through = set(), {}, set()
    for i, (k, p) in standing.items():
        if E.role(B.get(k)) != "gatherer":
            continue
        hits, into, held = follow(out_of(p, tiles(k)))
        if k == camp_name and hits and not into:
            camps.add(i)
            through |= held
        for j in into:
            fed.setdefault(j, {}).setdefault(item_of(k, p), 0)
            fed[j][item_of(k, p)] += 1
    refined = {}
    for j, inputs in fed.items():
        k, p = refiners[j]
        if follow(out_of(p, tiles(k)))[0]:
            r = refined.setdefault(k, {"count": 0})
            r["count"] += 1
            for it, n in inputs.items():
                r[it] = r.get(it, 0) + n
    return camps, refined, {j: stores[j][0] for j in through}


def parser():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--content", default=os.path.join(E.ROOT, "content"))
    ap.add_argument("--map", default="abbey")
    ap.add_argument("--set", action="append", default=[])
    ap.add_argument("--tech", default="")
    ap.add_argument("--fire", default="1,1,2,2,2,2,2,2,3")
    ap.add_argument("--trees", type=int, default=6)
    ap.add_argument("--tail", type=float, default=10)
    ap.add_argument("--nights", default="1-9")
    ap.add_argument("--base", default="arrow_tower=20,volley_tower=12,ballista_mast=8,camps=6,belt_camps=4,unloaders=1")
    ap.add_argument("--tier", default="", help="kind=T: every tower of that kind at tier T (a base key kind@T says it for some)")
    ap.add_argument("--item", default="", help="kind=item: what that tower kind shoots (default the camps' wood)")
    ap.add_argument("--mines", type=int, default=2)
    ap.add_argument("--rocks", default=None)
    ap.add_argument("--tempo", type=float, default=1.0, help="every delaySeconds and secondsApart times this (0.5: waves twice as fast)")
    ap.add_argument("--count", default="", help="every row's count times this, or per night 7:1.2,8:1.5")
    ap.add_argument("--road", default="", help="rift=cells, comma separated (default: read from the map)")
    ap.add_argument("--cut-from", type=float, default=None, help="second of the night the feed is cut (a burnt belt)")
    ap.add_argument("--cut-for", type=float, default=0, help="seconds the feed stays cut")
    ap.add_argument("--run", default=None, help="his run's orders (.jsonl): the base at each nightfall comes from it")
    ap.add_argument("--night", type=int, default=None, help="the night for the clock and the choices (default: the first that runs dry)")
    return ap


def prepare(a, rows=None):
    """The folder, the rows and the context every table reads. rows: given by a caller that has its own map (the map sheet tool), else
    read from the content folder's map a.map."""
    folder = a.content if os.path.isabs(a.content) else os.path.join(E.ROOT, a.content)
    if rows is None:
        rows = E.load_rows(folder, a.map)
    for s in a.set:
        E.set_path(rows, s)
    E.ready(rows)
    tech = E.tech_effects(rows, [t for t in a.tech.split(",") if t])
    wood = rows["nodes"][E.tree_row(rows, E.camp_row(rows)[1])[0]]["item"]
    nights = E.night_range(rows, a.nights)
    cal = E.Calendar(rows, a.tail)
    paths = {}
    road = roads(rows, folder, {k: float(v) for k, v in (p.split("=") for p in a.road.split(",") if p)}, paths)
    items = {k: v for k, v in (p.split("=") for p in a.item.split(",") if p)}
    run = None
    fire = [int(x) for x in a.fire.split(",")]
    if a.run:
        run = base_from_run(os.path.expanduser(a.run), rows)
        fire = [run[3].get(n, fire[-1]) for n in range(1, max(nights) + 1)]
    ctx = {"rows": rows, "a": a, "tech": tech, "wood": wood, "cal": cal, "road": road, "fire": fire,
           "made": E.make_wood(rows, cal, tech, fire, a.trees, nights), "his_night": run[5] if run else {},
           "paths": paths, "walls": run[6] if run else {}}
    return folder, rows, ctx, nights, items, run


def main():
    a = parser().parse_args()
    folder, rows, ctx, nights, items, run = prepare(a)
    road, fire = ctx["road"], ctx["fire"]
    tiers = {k: v for k, v in (p.split("=") for p in a.tier.split(",") if p)}

    def with_tiers(base):
        out = {}
        for k, v in base.items():
            if k in tiers and "@" not in k and int(tiers[k]):
                out[f"{k}@{tiers[k]}"] = out.get(f"{k}@{tiers[k]}", 0) + v
            else:
                out[k] = out.get(k, 0) + v
        return out

    print(f"# Economy with a clock: rows from {os.path.relpath(folder, E.ROOT)}, map {a.map}" + (f", changes: {'; '.join(a.set)}" if a.set else "") +
          (f", tempo x{a.tempo:g}" if a.tempo != 1 else "") + (f", count x{a.count}" if a.count else "") +
          (f", feed cut from second {a.cut_from:g} for {a.cut_for:g} s" if a.cut_from is not None else "") +
          (f", items: {a.item}" if a.item else "") + (f", tiers: {a.tier}" if a.tier else "") + "\n")
    # Walk times of the kinds the shown nights send, fastest first (no kind named here).
    sent = []
    for n in nights:
        for r in [r for rs in (E.night_row(rows, n) or {}).get("byRift", {}).values() for r in rs]:
            if r["enemy"] not in sent:
                sent.append(r["enemy"])
    sent.sort(key=lambda k: (-rows["enemies"][k].get("speed", 3), k))
    print("Road to the towers, cells: " + ", ".join(f"{k} {v:g}" for k, v in road.items()) + ". Walk times on the longest road: " +
          ", ".join(f"{rows['enemies'][k].get('displayName', k)} {max(road.values()) * E.need(rows['map'], 'tileMetres', 'the map') / max(0.1, rows['enemies'][k].get('speed', 3)):.0f} s"
                    for k in sent) + ".\n")
    if run:
        bases, falls, rebuilt, _fire, head, lasted = run[:6]
        print(f"His run: {os.path.basename(a.run)}, content {head.get('content')}, seed {head.get('seed')}. Base at each nightfall read "
              "from his orders (towers with their step from his UpgradeBuilding orders, each unloader with the item he picked for it); "
              "the fire level from his GrowHearthfire orders.\n")
        print("| Night | nightfall tick | his night lasted, s | fire level | towers | camps (on the tower belt) | unloaders | rebuilt after it (lost that night or before) |")
        print("|---|---|---|---|---|---|---|---|")
        for n in nights:
            if n not in bases:
                continue
            b = bases[n]
            nxt = falls.get(n + 1, 10 ** 9)
            reb = [k for t, k in rebuilt if falls[n] <= t < nxt]
            rc = {}
            for k in reb:
                rc[k] = rc.get(k, 0) + 1
            tw = ", ".join(f"{int(v)} {name_of(rows, k).lower()}" for k, v in b.items() if k.partition("@")[0] in rows["buildings"])
            print(f"| {n} | {falls[n]} | {lasted.get(n, 0):.0f} | {fire[n - 1]} | {tw} | {int(b.get('camps', 0))} ({int(b.get('belt_camps', 0))}) | {unloaders_text(rows, b)} | "
                  f"{', '.join(f'{v} {k}' for k, v in rc.items()) or '-'} |")
        print()
    bases_by_night = {n: with_tiers(run[0][n] if run and n in run[0] else parse_base(a.base)) for n in nights}
    nts = [Night(ctx, n, bases_by_night[n], items) for n in nights]
    table_nights(ctx, nts)
    pick = a.night or next((nt.n for nt in nts if nt.deliver_share() >= 1), nights[-1])
    nt = next(x for x in nts if x.n == pick)
    table_clock(ctx, nt)
    table_choices(ctx, pick, bases_by_night[pick], items)
    print("## Rules read from sim/ (not a row)\n")
    for ln in RULES:
        print("- " + ln)
    print("\n## Where this model is weak\n")
    for ln in WEAK:
        print("- " + ln)


if __name__ == "__main__":
    sys.exit(main())
