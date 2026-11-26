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
UNLOADS = "unloaders:"  # a base key unloaders:<item> is that many unloaders giving out that item (a bare "unloaders" gives out wood)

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
    "single target: a volley's splash and a pierce bolt do better in a crowd than shown here, so the volley tower is under counted most",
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
]


# ----- the base -----

def parse_base(spec):
    base = {}
    for p in (spec or "").split(","):
        if p:
            k, _, v = p.partition("=")
            base[k.strip()] = float(v)
    return base


def tower_keys(rows, base):
    """[(key, tower name, tier, count)] for every tower in the base."""
    out = []
    for k, n in base.items():
        name, _, t = k.partition("@")
        if name in rows["buildings"] and rows["buildings"][name].get("kind") == "tower" and n > 0:
            out.append((k, name, int(t or 0), n))
    return out


def belt_items(rows, base, per_camp, wood):
    """{item: items a second} the tower belt brings: the camps on it (wood), and each unloader its picked item."""
    out = {wood: base.get("belt_camps", base.get("camps", 0)) * per_camp}
    for k, v in base.items():
        if k == "unloaders" or k.startswith(UNLOADS):
            it = k[len(UNLOADS):] if k.startswith(UNLOADS) else wood
            out[it] = out.get(it, 0) + v * E.unloader_rate(rows, v)   # unloader_rate is one unloader's
    return {k: v for k, v in out.items() if v > 0}


def feeds_for(rows, tech, base, items, have):
    """({key: the feed entry (economy.towers) the tower of that key shoots}, [keys whose belt brings nothing they eat]).
    --item picks the feed; else the first of the tower's feedPriority that the belt brings (have), else its first feed."""
    out, idle = {}, []
    for key, name, tier, _n in tower_keys(rows, base):
        row = rows["buildings"][name]
        eats = [i for i in row.get("feedPriority", []) if i in row.get("feeds", {})] + [i for i in row.get("feeds", {}) if i not in row.get("feedPriority", [])]
        item = items.get(key) or items.get(name) or next((i for i in eats if i in have), None)
        if item is None:
            idle.append(key)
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

def roads(rows, folder, overrides):
    """{rift id: cells from the rift to the wall}. From the map like content/road_time.py, unless --road gives it."""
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
    """[(second it reaches the towers, kind, life)] for night n, kin of a death included (they come where the parent died)."""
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
        plan.append((b.get("rift") or next(iter(night.get("byRift", {})), None), {"enemy": b["enemy"], "count": 1, "hpScale": b.get("hpScale", 1.0)}))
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
        count = round(E.wave_count(rows, r.get("count", 0)) * cmul)
        groups = max(1, int(r.get("groups", 1)))
        per = [count // groups + (1 if g < count % groups else 0) for g in range(groups)]
        life = E.hp_of(en[kind]) * strength * hp_knob * r.get("hpScale", 1.0)
        dist = road[rift] * tile
        v = speed(kind)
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
            for _ in range(c):
                out.append((at, kind, life))
                kin = en[kind].get("onDeath")
                if kin:
                    kl = E.hp_of(en[kin["enemy"]]) * strength * hp_knob
                    for _ in range(kin.get("count", 1)):
                        out.append((at, kin["enemy"], kl))
    out.sort()
    return out


# ----- answer 2: kill -----

def kill_share(rows, arr, feeds, base, window=20.0):
    """Max over windows of [t, t + window) of life reaching the towers over what the base takes off in the window at full fire."""
    en = rows["enemies"]
    counts = {k: n for k, _name, _t, n in tower_keys(rows, base)}
    best = (0.0, 0.0, 0.0, 0.0)
    times = sorted({a[0] for a in arr})
    for t0 in times:
        inside = [a for a in arr if t0 <= a[0] < t0 + window]
        life = sum(a[2] for a in inside)
        cap = 0.0
        for k, tw in feeds.items():
            hits = [(E.hit_on(tw, en[kind]), l) for _, kind, l in inside if E.reaches(tw, en[kind])]
            w = sum(l for _, l in hits)
            if w:
                cap += counts[k] * tw["rate"] * window * sum(h * l for h, l in hits) / w
        share = life / cap if cap else float("inf")
        if share > best[0]:
            best = (share, t0, life, cap)
    return best


# ----- answer 3: deliver -----

def deliver(rows, arr, feeds, base, fed, cut, cap_s, step=1.0):
    """Second by second: monsters wait in arrival order; each tower kind shoots the first one it can reach and hurt, from its stock;
    the belts bring each kind fed[kind] shots a second (fed_shots). Returns per kind: share, first dry second,
    seconds dry, and a trace every 10 s."""
    en = rows["enemies"]
    counts = {k: n for k, _name, _t, n in tower_keys(rows, base)}
    full = {k: counts[k] * tw["store"] for k, tw in feeds.items()}
    stock = dict(full)
    used_peak = {k: 0.0 for k in feeds}
    unmet = {k: 0.0 for k in feeds}
    first_dry = {k: None for k in feeds}
    dry = {k: 0.0 for k in feeds}
    queue = []   # [kind, life left]
    i, t = 0, 0.0
    trace = []
    killed_at = None
    while t < cap_s:
        while i < len(arr) and arr[i][0] <= t:
            queue.append([arr[i][1], arr[i][2]])
            i += 1
        feeding = not (cut[0] is not None and cut[0] <= t < cut[0] + cut[1])
        for k, tw in feeds.items():
            if feeding:
                stock[k] = min(full[k], stock[k] + fed[k] * step)
            target = next((q for q in queue if q[1] > 0 and E.reaches(tw, en[q[0]]) and E.hit_on(tw, en[q[0]]) > 0), None)
            if target is None:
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
            dmg = shot * E.hit_on(tw, en[target[0]])
            for q in queue:   # the damage runs on to the next one it can hurt (no overkill lost: a stand in)
                if dmg <= 0:
                    break
                if q[1] > 0 and E.reaches(tw, en[q[0]]) and E.hit_on(tw, en[q[0]]) > 0:
                    h = E.hit_on(tw, en[q[0]]) / E.hit_on(tw, en[target[0]])
                    take = min(q[1], dmg * h)
                    q[1] -= take
                    dmg -= take / h
        queue = [q for q in queue if q[1] > 1e-6]
        if int(t) % 10 == 0:
            trace.append((t, {k: stock[k] / full[k] if full[k] else 0 for k in feeds}, sum(q[1] for q in queue)))
        t += step
        if i >= len(arr) and not queue:
            killed_at = t
            break
    left = sum(q[1] for q in queue)
    return {"share": used_peak, "first_dry": first_dry, "dry": dry, "trace": trace, "ends": killed_at, "left": left}


# ----- answer 1: pay -----

def pay(rows, cal, tech, fire, trees, n, base, feeds, wood, made_wood, mines, rocks_spec):
    """Wood (and stone) needed over made for night n: every monster of the night and the day before killed by the base feed that costs
    the least (economy.py's ideal), made by this base's camps (all of them, pile and towers)."""
    m = made_wood[n]
    camps = base.get("camps", m["camps"])
    made = (m["day"] + m["dusk"] + m["night"]) * (camps / m["camps"] if m["camps"] else 0)
    tws = list(feeds.values())
    need = {}
    for kind, count, hp, _when in E.monsters_of(rows, cal, n):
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
            _name, _row, node = E.mine_row(rows, ore)
        except SystemExit:
            continue
        r = E.Rocks(rows, tech, node, rocks_spec, None, None)
        window = cal.day_seconds(n) + cal.dusk + cal.night_seconds(n)
        made_o = sum(r.second(int(base.get("mines", mines)), E.regrow_mul(rows, tech, cal.season(n))) for _ in range(int(window)))
        shares[ore] = need[ore] / made_o if made_o else float("inf")
    return max(shares.values()), shares, need, made


# ----- one night, all three answers -----

class Night:
    def __init__(self, ctx, n, base, items, tiers_extra=None):
        rows, a = ctx["rows"], ctx["a"]
        self.n = n
        self.base = base
        mw = ctx["made"][n]
        per_camp = mw["night"] / ctx["cal"].night_seconds(n) / mw["camps"] if mw["camps"] else 0
        supply = belt_items(rows, base, per_camp, ctx["wood"])
        lanes = base.get("lanes", 0)
        lane = E.belt_lane(rows, ctx["tech"], ctx["cal"].season(n))
        raw = sum(supply.values())
        if lanes and raw > lanes * lane:
            supply = {k: v * lanes * lane / raw for k, v in supply.items()}
        self.supply = supply
        self.per_camp = per_camp
        feeds, self.idle = feeds_for(rows, ctx["tech"], base, items, set(supply))
        self.feeds = feeds
        arr = arrivals(rows, n, ctx["road"], a.tempo, count_mul(a.count, n))
        self.arr = arr
        self.kill = kill_share(rows, arr, feeds, base) if arr else (0, 0, 0, 0)
        cap = ctx["cal"].cap
        self.dl = deliver(rows, arr, feeds, base, fed_shots(rows, base, feeds, supply), (a.cut_from, a.cut_for), cap)
        self.pay, self.pay_by, self.need, self.made = pay(rows, ctx["cal"], ctx["tech"], ctx["fire"], a.trees, n, base, feeds, ctx["wood"],
                                                          ctx["made"], a.mines, a.rocks)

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
            print(f"- Night {nt.n}: left out, the tower belt brings nothing they eat: " + ", ".join(name_of(rows, k).lower() for k in nt.idle))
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
    # Ids: the map's buildings first (the storehouse is the first id), then each placement that the rules took, in order.
    first_id = None
    for c in kept:
        for key in ("ReleasedOn", "TargetId"):
            v = c["args"].get(key)
            if v and (first_id is None or v < first_id) and v >= BUILDING_ID_BASE and v < BUILDING_ID_BASE + 4096:
                first_id = v
    first_id = BUILDING_ID_BASE if first_id is None else first_id
    store = next((k for k, b in rows["buildings"].items() if isinstance(b, dict) and b.get("kind") == "storehouse"), None)
    pre = [{"kind": store}] + rows["map"].get("prebuilt", {}).get("buildings", [])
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
    # Which camps feed the towers: follow the camp's belt from point to point (a belt that starts where another ends or crosses it
    # carries on); the camp feeds the towers when the chain passes next to a tower before ending on the storehouse.
    belts = [(c["tick"], c["args"]) for c in kept if c["cmd"] == "PlaceBelt"]
    pre_belts = [(0, {"Points": [{"x": p[0], "y": p[1]} for p in b], "PressedOn": None, "ReleasedOn": None})
                 for b in rows["map"].get("prebuilt", {}).get("belts", [])]

    def cells(pts):
        out = []
        for a, b in zip(pts, pts[1:]):
            x0, y0, x1, y1 = a["x"], a["y"], b["x"], b["y"]
            steps = int(max(abs(x1 - x0), abs(y1 - y0))) or 1
            for s in range(steps + 1):
                out.append((round(x0 + (x1 - x0) * s / steps, 1), round(y0 + (y1 - y0) * s / steps, 1)))
        return out

    def feeds_towers(camp_id, before):
        live = [(cells(a["Points"]), a) for t, a in pre_belts + belts if t < before]
        towers_ = [ids[i][2] for _, i in placed if ids[i][0] in rows["buildings"] and rows["buildings"][ids[i][0]].get("kind") == "tower"
                   and ids[i][1] < before and i not in removed]
        towers_ += [b["pos"] for b in pre if b.get("kind") in rows["buildings"] and rows["buildings"][b["kind"]].get("kind") == "tower"]
        cpos = ids[camp_id][2]
        start = [cs for cs, a in live if a.get("PressedOn") == camp_id or (cpos and math.dist((cs[0][0], cs[0][1]), cpos) <= 2.0)]
        seen, todo = set(), [c for cs in start for c in cs]
        while todo:
            c = todo.pop()
            if c in seen:
                continue
            seen.add(c)
            for cs, _a in live:
                if any(math.dist(c, d) <= 1.01 for d in cs[:1]) or c == cs[0]:
                    todo.extend(cs)
        return any(any(abs(c[0] - p[0]) <= 2.1 and abs(c[1] - p[1]) <= 2.1 for c in seen) for p in towers_)

    ups = [(c["tick"], c["args"]["Id"]) for c in kept if c["cmd"] == "UpgradeBuilding" and (c["tick"], c["args"]["Id"]) not in refused]
    picks = sorted((c["tick"], c["args"]["Id"], c["args"]["Item"]) for c in kept if c["cmd"] == "SetUnloaderItem" and (c["tick"], c["args"]["Id"]) not in refused)
    item_names = list(rows["items"])
    camp_name = E.camp_row(rows)[0]
    mines = E.mine_rows(rows)
    out = {}
    for n, tick in sorted(nightfall.items()):
        base = {}
        for i, (k, t, _p) in ids.items():
            if t > tick or (i in removed and removed[i] <= tick):
                continue
            b = rows["buildings"].get(k, {})
            if b.get("kind") == "tower":
                step = min(len(b.get("tiers", [])), sum(1 for t2, j in ups if j == i and t2 <= tick))
                key = f"{k}@{step}" if step else k
                base[key] = base.get(key, 0) + 1
            elif k == camp_name:
                base["camps"] = base.get("camps", 0) + 1
                if feeds_towers(i, tick):
                    base["belt_camps"] = base.get("belt_camps", 0) + 1
            elif b.get("kind") == "unloader":
                pick = next((it for t2, j, it in reversed(picks) if j == i and t2 <= tick), -1)
                key = UNLOADS + item_names[pick] if 0 <= pick < len(item_names) else "unloaders_idle"
                base[key] = base.get(key, 0) + 1
            elif k in mines:
                base["mines"] = base.get("mines", 0) + 1
        base.setdefault("belt_camps", 0)
        out[n] = base
    grows = sorted(c["tick"] for c in kept if c["cmd"] == "GrowHearthfire")
    fire = {n: 1 + sum(1 for g in grows if g < tick) for n, tick in nightfall.items()}
    return out, nightfall, rebuilt, fire, head, lasted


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
    road = roads(rows, folder, {k: float(v) for k, v in (p.split("=") for p in a.road.split(",") if p)})
    items = {k: v for k, v in (p.split("=") for p in a.item.split(",") if p)}
    run = None
    fire = [int(x) for x in a.fire.split(",")]
    if a.run:
        run = base_from_run(os.path.expanduser(a.run), rows)
        fire = [run[3].get(n, fire[-1]) for n in range(1, max(nights) + 1)]
    ctx = {"rows": rows, "a": a, "tech": tech, "wood": wood, "cal": cal, "road": road, "fire": fire,
           "made": E.make_wood(rows, cal, tech, fire, a.trees, nights), "his_night": run[5] if run else {}}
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
        bases, falls, rebuilt, _fire, head, lasted = run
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
