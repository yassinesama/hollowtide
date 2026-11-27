"""Waves sized from what upgrades make possible (card FTT-361 waves-fit-upgrades; his words 27 Nov: "Just size the wave in proportion to
what can be done with upgrades. It's a choice to either upgrade the turret (so the dmg per resources) or the resources speed, or both.").

For each night, one base is played four ways (PLANS): his last game's at nightfall with --run, else the base a player can reach at the
night's fire level (--reach, REACH below: the towers he built in his games, the camps and mines the fire level allows, the arrows made by
Arrow makers from level 2). Every upgrade plan spends the same: what taking every tower to the highest step the night's fire level opens
costs (the lead's pick A, 27 Nov: equal spending, damage per resource against resource speed):
  neither    nothing spent: every tower and workshop as built;
  towers     every tower at its highest open step;
  workshops  every workshop (a refiner whose steps write rateScale: the sawmill, the Arrow maker) at its highest open step, and what is left
             of the spending in more towers as built, in the base's mix;
  mixed      half of each tower kind at its highest open step, the workshops at theirs, the rest in more towers as built.
A spending is counted in raw items (economy.raw_cost, summed as economy.size_of does for the cheapest kill). A step and what it does
come from the building's own row (tiers[]: price, damageScale, rateScale, rangeScale, stockScale, material, unlockLevel); the fire level
a stone or iron step needs from the fire's row (reinforceLevel, ironUpgradeLevel), as sim/Game/Content.cs line 587 to 596.
Nothing about a step is typed here.

held(): the largest multiplier of the night's own rows that a plan still holds with its worst answer (pay, kill, deliver of
content/economy_time.py) at or under the margin. The night's size is right when every upgrade plan holds it with the margin and the
plan with neither upgrade falls short (worst over 1.0) from the night a step first opens.

Usage (from the repo root):
  python3 -I content/upgrade_plans.py --map abbey [--base ...] [--nights 1-12] [--margin 0.9]
"""
import ast
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import economy as E  # noqa: E402
import economy_time as T  # noqa: E402

PLANS = ("neither", "towers", "workshops", "mixed")
UPGRADED = ("towers", "workshops", "mixed")
# The base a player can reach, night by night (a night not listed keeps the one before): towers growing to his 18:23 abbey game's 21 arrow,
# 12 volley and 7 ballista on night 7 (docs/briefs/STATE-map.md; no game of his on the abbey goes past night 4 in the logs), camps and mines
# at the level's cap (economy_time.capped cuts camps=99 to it), and from night 3 (the Arrow maker opens at level 2) Arrow makers making the
# towers' stone arrows from the camps' wood and the quarries' stone. Inputs of the prediction, not rows of the game.
FLETCH = "refined:combiner:count={f},refined:combiner:wood={w},refined:combiner:stone={s},mines={s}"
REACH = ";".join(f"{n}=arrow_tower={a},volley_tower={v},ballista_mast={b},camps=99," + (f"belt_camps={w}" if not f else "belt_camps=0," + FLETCH.format(f=f, w=w, s=st))
                 for n, a, v, b, f, w, st in ((1, 2, 0, 0, 0, 6, 0), (2, 4, 2, 0, 0, 6, 0), (3, 5, 3, 1, 1, 6, 6), (4, 8, 4, 2, 1, 8, 8),
                                              (5, 12, 7, 4, 2, 12, 10), (6, 16, 9, 5, 2, 12, 10), (7, 21, 12, 7, 2, 12, 10),
                                              (8, 24, 13, 8, 2, 12, 10), (9, 26, 14, 9, 3, 20, 16), (10, 28, 15, 10, 3, 20, 16),
                                              (11, 30, 16, 11, 3, 20, 16), (12, 32, 18, 12, 3, 20, 16)))
MARGIN = 0.9   # the worst answer an upgrade plan may reach on its night (1.0 the limit): the card's margin, a tenth to spare
LOW, HIGH, STEPS = 0.02, 16.0, 12   # the multipliers held() looks between, and how many halvings


def fire_row(rows):
    return next(b for b in rows["buildings"].values() if isinstance(b, dict) and E.role(b) == "fire")


def unlock_level(rows, tier):
    """The fire level a step needs: its own unlockLevel, else none for a step of no material, the fire row's reinforceLevel for stone and
    ironUpgradeLevel (else reinforceLevel) for iron (sim/Game/Content.cs line 593 to 595, line 829 to 830)."""
    if "unlockLevel" in tier:
        return tier["unlockLevel"]
    f = fire_row(rows)
    reinforce = f.get("reinforceLevel", 1)
    return {None: 0, "stone": reinforce, "iron": f.get("ironUpgradeLevel", reinforce)}[tier.get("material")]


def open_step(rows, row, level):
    """The highest step of the row the fire level opens (steps are taken in order, so the first closed one ends the climb)."""
    top = 0
    for i, tier in enumerate(row.get("tiers", []), start=1):
        if unlock_level(rows, tier) > level:
            break
        top = i
    return top


def is_workshop(row):
    return E.role(row) == "refiner" and any("rateScale" in t for t in row.get("tiers", []))


def raw_size(rows, cost):
    """A price in raw items: each item through its recipes back to what is gathered (an item nothing makes counts as itself)."""
    return sum(v * E.size_of(E.raw_cost(rows, it) or {it: 1}) for it, v in (cost or {}).items())


def steps_price(rows, row, frm, to):
    return sum(raw_size(rows, T.step_of(row, s).get("price")) for s in range(frm + 1, to + 1))


def parts(rows, base):
    """(towers [(key, name, step, count)], workshops {refiner key: (name, step, count)}) of the base."""
    towers = [(k, name, t, n) for k, name, t, n in T.tower_keys(rows, base)]
    shops = {}
    for k, v in base.items():
        if k.startswith(T.REFINED):
            rk, _, it = k[len(T.REFINED):].partition(":")
            name, _, t = rk.partition("@")
            if is_workshop(rows["buildings"].get(name, {})):
                shops.setdefault(rk, [name, int(t or 0), 1])
                if it == "count":
                    shops[rk][2] = v
    return towers, shops


def plan_base(rows, base, level, plan):
    """(the base as the plan builds it, raw items spent). The spending is the towers plan's in every upgrade plan."""
    towers, shops = parts(rows, base)
    budget = sum(n * steps_price(rows, rows["buildings"][name], t, max(t, open_step(rows, rows["buildings"][name], level)))
                 for _k, name, t, n in towers)
    if plan == "neither" or not budget:
        return dict(base), 0.0
    out = {k: v for k, v in base.items() if k not in {tk for tk, *_ in towers}}
    spent = 0.0

    def put(name, step, n):
        key = f"{name}@{step}" if step else name
        out[key] = out.get(key, 0) + n

    share = {"towers": 1.0, "workshops": 0.0, "mixed": 0.5}[plan]
    for _k, name, t, n in towers:
        top = max(t, open_step(rows, rows["buildings"][name], level))
        put(name, top, n * share)
        put(name, t, n * (1 - share))
        spent += n * share * steps_price(rows, rows["buildings"][name], t, top)
    if plan != "towers":
        for rk, (name, t, n) in shops.items():
            top = max(t, open_step(rows, rows["buildings"][name], level))
            spent += n * steps_price(rows, rows["buildings"][name], t, top)
            for k in [k for k in out if k.startswith(f"{T.REFINED}{rk}:")]:
                it = k.split(":", 2)[2]
                out[f"{T.REFINED}{name}@{top}:{it}" if top else f"{T.REFINED}{name}:{it}"] = out.pop(k)
        left = budget - spent
        mix = sum(n for *_x, n in towers)
        each = sum(n * raw_size(rows, rows["buildings"][name].get("cost")) for _k, name, _t, n in towers) / mix
        if left > 0 and each > 0:
            for _k, name, t, n in towers:
                put(name, t, left / each * n / mix)
            spent = budget
    return {k: v for k, v in out.items() if v > 0}, spent


def held(ctx, n, base, items, margin):
    """The largest multiplier of night n's rows the base holds with its worst answer at or under margin (LOW when not even that)."""
    lo, hi = LOW, HIGH
    if T.Night(ctx, n, base, items, count=lo).worst() > margin:
        return lo
    if T.Night(ctx, n, base, items, count=hi).worst() <= margin:
        return hi
    for _ in range(STEPS):
        mid = (lo * hi) ** 0.5
        if T.Night(ctx, n, base, items, count=mid).worst() <= margin:
            lo = mid
        else:
            hi = mid
    return lo


def both_open(ctx, rows, bases, n):
    """True when on night n both paths change the night's base: a tower step and a workshop step are open."""
    level = ctx["fire"][min(n, len(ctx["fire"])) - 1]
    b = bases[n]
    towers, shops = parts(rows, b)
    return (any(open_step(rows, rows["buildings"][name], level) > t for _k, name, t, _n in towers)
            and any(open_step(rows, rows["buildings"][name], level) > t for name, t, _n in shops.values()))


def reach_bases(spec, nights):
    by = {int(k): T.parse_base(v) for k, v in (p.split("=", 1) for p in spec.split(";") if p)}
    return {n: by[max(k for k in by if k <= n)] for n in nights}


def step_rule(folder=HERE):
    """(WAVE_STEP_MAX, DECIDED_STEPS) of the content check (content/audit.py, his 12 Nov and 21 Nov rule: no night more than 1.6 times the
    night before, by count and by monster life, but for the steps he decided), read from its source without running it."""
    with open(os.path.join(folder, "audit.py")) as f:
        tree = ast.parse(f.read())
    got = {}
    for node in tree.body:
        if isinstance(node, ast.Assign) and isinstance(node.targets[0], ast.Name) and node.targets[0].id in ("WAVE_STEP_MAX", "DECIDED_STEPS"):
            got[node.targets[0].id] = ast.literal_eval(node.value)
    return got["WAVE_STEP_MAX"], got["DECIDED_STEPS"]


def weight(rows, n, cmul):
    """(count x strength, monster life x strength) of night n's rows times cmul, bosses left out, as the content check weighs a night."""
    night = E.night_row(rows, n) or {}
    rifts = 1 if rows["map"]["waves"].get("oneRiftPerNight") else max(1, len(rows["map"].get("rifts", [])))
    rs = ([(r["enemy"], r.get("count", 0) * rifts) for r in night.get("perRift", [])] + [(r["enemy"], r.get("count", 0)) for r in night.get("total", [])]
          + [(r["enemy"], r.get("count", 0)) for v in night.get("byRift", {}).values() for r in v])
    rs = [(e, max(1, round(c * cmul)) if cmul != 1 else c) for e, c in rs if c > 0 and not rows["enemies"].get(e, {}).get("boss")]
    s = rows["map"]["waves"].get("nightlyStrength", rows["waves"].get("nightlyStrength", 1.0)) ** (n - 1)
    return sum(c for _e, c in rs) * s, sum(rows["enemies"][e]["hp"] * c for e, c in rs) * s


CAP_SPARE = 0.97   # a climbing night stays this share under the step allowed: the maker rounds and leaves some rows alone


def climb_cap(rows, n, prev_factor, step_max):
    """The largest factor of night n that keeps it within step_max of night n-1 at its own factor, by count and by life."""
    last = weight(rows, n - 1, prev_factor)
    lo, hi = LOW, HIGH
    for _ in range(30):
        mid = (lo * hi) ** 0.5
        w = weight(rows, n, mid)
        if all(w[i] <= step_max * CAP_SPARE * last[i] for i in (0, 1)):
            lo = mid
        else:
            hi = mid
    return lo


def fit(ctx, rows, nights, bases, items, margin):
    """{night: {"plans": {plan: multiplier held}, "level", "window": (neither's at 1.0, the upgraded plans' smallest at margin), "opens",
    "factor": the night's size factor, "climbing": True when the step rule holds the factor under what the plans ask}}."""
    out = {}
    step_max, decided = step_rule()
    map_file = ctx["a"].map + ".json"
    for n in nights:
        _fit_night(ctx, rows, n, bases, items, margin, out)
        f = out[n]
        f["factor"], f["climbing"] = (1.0 if f.get("bosses") else size_factor(f)), False
        if n - 1 in out and (map_file, n) not in decided and (None, n) not in decided:
            cap = climb_cap(rows, n, out[n - 1]["factor"], step_max)
            if f["factor"] > cap:
                f["factor"], f["climbing"] = cap, True
    return out


def _fit_night(ctx, rows, n, bases, items, margin, out):
    """Night n's plans and window into out[n]."""
    level = ctx["fire"][min(n, len(ctx["fire"])) - 1]
    b = bases[n]
    if not both_open(ctx, rows, bases, n):   # one path or none: the night is sized so the base as built holds it with the margin
        h = held(ctx, n, b, items, margin)
        out[n] = {"level": level, "plans": {p: h for p in PLANS}, "window": (h, h), "opens": False}
        return
    plans = {p: held(ctx, n, plan_base(rows, b, level, p)[0], items, margin) for p in UPGRADED}
    plans["neither"] = held(ctx, n, b, items, 1.0)
    out[n] = {"level": level, "plans": plans, "window": (plans["neither"], min(plans[p] for p in UPGRADED)), "opens": True,
              "bosses": any(plans[p] <= LOW for p in UPGRADED)}


SHORT_BY = 1.1   # the plan with neither upgrade must fall short of the night by this much: the night is at least this times what it holds


def size_factor(f):
    """The factor the night's rows (and its bosses' life) should be multiplied by: 1 when it already sits in the window (every upgrade plan
    holds it with the margin, neither falls short), else the nearest size inside it: SHORT_BY over what neither holds, no more than the
    weakest upgrade plan holds. A night where only one path or none opens: the base as built holds it with the margin."""
    lo, hi = f["window"]
    if not f["opens"]:
        return min(1.0, hi)
    if lo * SHORT_BY <= 1 <= hi:
        return 1.0
    return min(hi, max(lo * SHORT_BY, 1.0)) if lo * SHORT_BY > 1 else hi


def boss_nights(night_fit):
    """Nights an upgrade plan loses even with the smallest wave: the bosses, whose life he accepted, decide them, not the rows' size."""
    return sorted(n for n, f in night_fit.items() if f.get("bosses"))


def choice_is_real(night_fit):
    """Problems: a night that only one upgrade path holds, or one that the plan with neither upgrade holds too (unless the step rule holds
    it back: a climbing night grows as fast as his rule lets it)."""
    bad = []
    for n, f in sorted(night_fit.items()):
        if f.get("bosses"):
            continue
        lo, hi = f["window"]
        p = f["plans"]
        if p["towers"] <= 1 < p["workshops"] or p["workshops"] <= 1 < p["towers"]:
            only = "towers" if p["towers"] > 1 else "workshops"
            bad.append(f"night {n}: only the {only} plan holds it (towers {p['towers']:.2f}, workshops {p['workshops']:.2f})")
        elif min(p[x] for x in UPGRADED) < 1:
            bad.append(f"night {n}: an upgrade plan falls short (" + ", ".join(f"{x} {p[x]:.2f}" for x in UPGRADED) + ")")
        if f["opens"] and lo >= 1 and not f.get("climbing"):
            bad.append(f"night {n}: the plan with neither upgrade holds it too ({lo:.2f})")
    return bad


def main():
    ap = T.parser()
    ap.add_argument("--margin", type=float, default=MARGIN, help="the worst answer an upgrade plan may reach on the night (1.0 the limit)")
    ap.add_argument("--reach", default=REACH, help="night=base;night=base: the base a player can reach by each night")
    a = ap.parse_args()
    _folder, rows, ctx, nights, items, run = T.prepare(a)
    bases = {n: run[0][n] for n in nights} if run else reach_bases(a.reach, nights)
    f = fit(ctx, rows, nights, bases, items, a.margin)
    print(f"map {a.map}, margin {a.margin}; both paths open from night {next((n for n in f if f[n]['opens']), None)}")
    print("| night | fire | neither (1.0) | towers | workshops | mixed | size window | size factor |")
    print("|---|---|---|---|---|---|---|---|")
    print("(each plan: the largest multiplier of the night it holds; neither at 1.0, the upgrade plans at the margin)")
    for n, r in f.items():
        p = r["plans"]
        lo, hi = r["window"]
        print(f"| {n} | {r['level']} | {p['neither']:.2f} | {p['towers']:.2f} | {p['workshops']:.2f} | {p['mixed']:.2f} | "
              f"{'over ' + format(lo, '.2f') + ', at most ' + format(hi, '.2f') if lo < hi else 'none'} | {r['factor']:.2f}{' climbing' if r['climbing'] else ''} |")
    for line in choice_is_real(f):
        print("problem:", line)
    for n in boss_nights(f):
        p = f[n]["plans"]
        print(f"open for him: night {n} is decided by its bosses (" + ", ".join(f"{x} {p[x]:.2f}" for x in UPGRADED) + "); its rows keep their size")


if __name__ == "__main__":
    main()
