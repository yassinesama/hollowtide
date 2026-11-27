"""The calculator sizes the game before he plays it and grades his game after (card FTT-342 calculator-final, his words 27 Nov: "the
calculator should size things out; I play a full abbey game, it does a prediction and sees how bad or good it did. Same with the two rift
map").

Before he plays (predict): per night of the map, on a base (his last game's base at each nightfall with --run, else --base): the wood
and the stone the night costs, the towers it needs (the base's own mix of towers, scaled until the worst 20 s is killed), the three
answers of content/economy_time.py (pay, kill, deliver; 1.0 is the limit), what breaks first, the hardest night.

After he plays (grade): his game's orders (~/Library/Logs/hollowtide/runs/<game>.jsonl) give his base at each nightfall, and the
prediction runs on it; the replay's night file (make replay FILE=<game> NIGHTS=<file>, card FTT-343: one NightResult a line) says what
happened: fire life lost, monsters that reached the fire, what he lost, the ammunition used. One plain verdict line per night.

Both write one page per map, docs/balance/<map>.html (--page), the prediction on top and his last graded game below it.

Every number comes from the rows through economy.py and economy_time.py. The three lines that turn shares into words are the grader's
own (GRADE below), not rows of the game.

Usage (from the repo root):
  python3 -I content/economy_grade.py predict --map abbey [--run <game>.jsonl] [--page]
  python3 -I content/economy_grade.py grade --run <game>.jsonl --nights <nights>.jsonl [--bases <bases>.jsonl] [--page]
"""
import argparse
import html
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import economy as E  # noqa: E402
import economy_time as T  # noqa: E402

# The grader's words, not the game's rules: a night "held" when the fire lost under HELD_FIRE_LOST of its life; "fell" when the fire went
# out; "hurt" between. A prediction "held" when every answer is 1.0 or under, "fell" when one is over FELL_SHARE.
GRADE = {"HELD_FIRE_LOST": 0.10, "FELL_SHARE": 2.0}
ANSWERS = {"pay": "wood runs short", "kill": "too few towers for the life arriving", "deliver": "the towers' ammunition runs dry"}
PAGE_DIR = os.path.join(E.ROOT, "docs", "balance")


# ----- the prediction -----

def answers(map_name, content, run=None, base=None):
    """(rows, ctx, [economy_time.Night], items, his run or None) for every night of the map (to the last night he played, with run)."""
    argv = ["--map", map_name, "--content", content, "--nights", "1-99"]
    if run:
        argv += ["--run", run]
    if base:
        argv += ["--base", base]
    a = T.parser().parse_args(argv)
    _folder, rows, ctx, nights, items, rn = T.prepare(a)
    if rn:
        nights = [n for n in nights if n in rn[0]]
    bases = {n: rn[0][n] if rn else T.parse_base(a.base) for n in nights}
    return rows, ctx, [T.Night(ctx, n, bases[n], items) for n in nights], items, rn


def worst(nt):
    """(share, answer) of the answer closest to breaking."""
    return max((nt.pay, "pay"), (nt.kill[0], "kill"), (nt.deliver_share(), "deliver"))


def predicted(nt):
    w = worst(nt)[0]
    return "held" if w <= 1 else "hurt" if w <= GRADE["FELL_SHARE"] else "fell"


def towers_needed(rows, ctx, nt, items):
    """The fewest towers, in the night's base mix, that kill everything the night sends before the night's longest time runs out, never
    short of ammunition (economy_time.deliver with every store kept full). None when no count does."""
    keys = T.tower_keys(rows, nt.base)
    total = sum(n for _k, _nm, _t, n in keys)
    if not nt.arr:
        return 0
    if not total:
        return None

    def clears(count):
        b = dict(nt.base)
        for k, _nm, _t, n in keys:
            b[k] = n * count / total
        feeds, _idle = T.feeds_for(rows, ctx["tech"], b, items, set(nt.supply) or {ctx["wood"]})
        full = {k: math.inf for k in feeds}
        arr = [a for a in nt.arr if a[1] not in immune]   # what nothing in the base can hurt is the night's other answer (immune_of)
        return T.deliver(rows, arr, feeds, b, full, (None, 0), ctx["cal"].cap, soldiers=nt.soldiers)["ends"] is not None

    immune = immune_of(rows, ctx, nt, items)

    lo, hi = 1, 1
    while not clears(hi):
        hi *= 2
        if hi > 1024:
            return None
    while lo < hi:
        mid = (lo + hi) // 2
        if clears(mid):
            hi = mid
        else:
            lo = mid + 1
    return lo


def immune_of(rows, ctx, nt, items):
    """The kinds of the night that nothing in the base (its towers' feeds, its soldiers) can hurt, a dome left aside."""
    feeds, _idle = T.feeds_for(rows, ctx["tech"], nt.base, items, set(nt.supply) or {ctx["wood"]})
    shooters = list(feeds.values()) + [s for s, _c in nt.soldiers]
    return sorted({a[1] for a in nt.arr if all(T.hurts(rows, tw, a, False) <= 0 for tw in shooters)})


def stone_feeds(rows, nt):
    """{tower key: its feed made of the first mined item} (the stone arrow on today's rows), for the night's cost with stone ammunition."""
    mines = E.mine_rows(rows)
    if not mines:
        return {}
    ore = rows["nodes"][next(iter(mines.values()))["nodeKinds"][0]]["item"]
    out = {}
    for k, name, _t, _n in T.tower_keys(rows, nt.base):
        b = rows["buildings"][name]
        order = [i for i in b.get("feedPriority", []) if i in b.get("feeds", {})] + [i for i in b.get("feeds", {}) if i not in b.get("feedPriority", [])]
        it = next((i for i in order if not rows["items"].get(i, {}).get("retired") and ore in (E.raw_cost(rows, i) or {})), None)
        if it:
            out[k] = it
    return out


def domes_of(rows, nt):
    """(dome holders, monsters sheltered under them) of the night."""
    holders = {a[4] for a in nt.arr if a[3] == a[4]}
    return len(holders), sum(1 for a in nt.arr if a[3] >= 0 and a[3] != a[4])


def predict(map_name, content, run=None, base=None):
    rows, ctx, nts, items, rn = answers(map_name, content, run, base)
    out = []
    for nt in nts:
        stone_items = stone_feeds(rows, nt)
        alt = T.Night(ctx, nt.n, nt.base, stone_items) if stone_items else None
        need = towers_needed(rows, ctx, nt, items)
        w, which = worst(nt)
        holders, sheltered = domes_of(rows, nt)
        out.append({
            "night": nt.n, "fire": ctx["fire"][min(nt.n, len(ctx["fire"])) - 1], "season": ctx["cal"].season(nt.n),
            "base": nt.base, "towers": sum(n for _k, _nm, _t, n in T.tower_keys(rows, nt.base)), "towers_needed": need,
            "wood": nt.need.get(ctx["wood"], 0.0), "made": nt.made,
            "stone_ammo": {k: v for k, v in (alt.need if alt else {}).items()},
            "pay": nt.pay, "kill": nt.kill[0], "deliver": nt.deliver_share(), "worst": w, "breaks": which if w > 1 else None,
            "predicted": predicted(nt), "domes": holders, "sheltered": sheltered, "soldiers": sum(c for _s, c in nt.soldiers),
            "life": sum(a[2] for a in nt.arr), "monsters": len(nt.arr), "immune": immune_of(rows, ctx, nt, items),
        })
    hardest = max(out, key=lambda r: (r["towers_needed"] is None, r["towers_needed"] or 0), default=None)
    first = next((r for r in out if r["breaks"]), None)
    return {"map": map_name, "rows": rows, "nights": out, "hardest": hardest and hardest["night"], "first_break": first and first["night"],
            "from_run": bool(rn), "ctx": ctx}


# ----- what happened: the replay's night file -----

def total(d):
    """The sum of a count table, nested by rift or flat."""
    return sum(total(v) if isinstance(v, dict) else v for v in (d or {}).values())


def flat(d):
    out = {}
    for k, v in (d or {}).items():
        if isinstance(v, dict):
            for k2, v2 in flat(v).items():
                out[k2] = out.get(k2, 0) + v2
        else:
            out[k] = out.get(k, 0) + v
    return out


def read_nights(path):
    """{night: what happened} from the replay's night file, one NightResult a line (card FTT-343). A night played again (RetryNight) has a
    line per try: the last one is the night that counted; tries counts them."""
    out, tries = {}, {}
    with open(path) as f:
        lines = [json.loads(x) for x in f if x.strip()]
    for r in lines:
        n = r["Night"]
        tries[n] = tries.get(n, 0) + 1
        fmax = r.get("FireHpMax") or r.get("FireHpStart") or 1
        out[n] = {
            "lost": bool(r.get("Lost")), "fire_lost": (r.get("FireHpStart", 0) - r.get("FireHpLeft", 0)) / fmax,
            "leaked": total(r.get("ReachedFire")), "leakers": flat(r.get("ReachedFire")),
            "spawned": total(r.get("Spawned")), "killed": total(r.get("Killed")),
            "walls_lost": total(r.get("WallsLost")), "buildings_lost": total(r.get("BuildingsLost")),
            "ammo": dict(r.get("AmmoSpent") or {}), "seconds": r.get("Seconds", 0), "hero_deaths": r.get("HeroDeaths", 0),
            "by": {"towers": r.get("DamageByTowers", 0), "soldiers": r.get("DamageBySoldiers", 0), "hero": r.get("DamageByHero", 0)},
        }
    for n in out:
        out[n]["tries"] = tries[n]
    return out


def read_bases(path):
    """{night: his base line} from make his-bases (REPLAY_BASES): the pile and what stood at each dusk."""
    out = {}
    if path and os.path.exists(path):
        with open(path) as f:
            for x in f:
                if x.strip():
                    r = json.loads(x)
                    out[r.get("night")] = r
    return out


def happened(h):
    if h["lost"]:
        return "fell"
    return "held" if h["fire_lost"] < GRADE["HELD_FIRE_LOST"] else "hurt"


def verdict(p, h):
    """One plain line: what the calculator said, what happened, who was right."""
    n = p["night"]
    said = {"held": "it holds", "hurt": "a hard night", "fell": "it falls"}[p["predicted"]]
    why = f" ({ANSWERS[p['breaks']]}: {p['worst']:.1f} times the limit)" if p["breaks"] else ""
    top = ", ".join(f"{k} {v}" for k, v in sorted(h["leakers"].items(), key=lambda kv: -kv[1])[:3])
    got = ("the fire went out" if h["lost"] else f"he held, the fire lost {h['fire_lost']:.0%}") + \
          (f", {h['leaked']} reached the fire ({top})" if h["leaked"] else ", nothing reached the fire") + \
          (f", after {h['tries']} tries" if h["tries"] > 1 else "")
    order = ["held", "hurt", "fell"]
    gap = order.index(p["predicted"]) - order.index(h["happened"])
    if gap == 0:
        judge = "the calculator was right"
    elif gap > 0:
        judge = "the calculator was too gloomy: what it leaves out (traps, wood he carried by hand, mending walls at night) carried the night"
    else:
        judge = "the calculator missed it: the night was harder than its numbers"
    return f"Night {n}: the calculator said {said}{why}; {got}. So {judge}."


def grade_run(run, nights_path, content=None, bases_path=None):
    content = content or os.path.join(E.ROOT, "content")
    with open(os.path.expanduser(run)) as f:
        head = json.loads(f.readline())
    map_name = os.path.splitext(os.path.basename(head["map"]))[0]
    pred = predict(map_name, content, run=os.path.expanduser(run))
    hap = read_nights(nights_path)
    bases = read_bases(bases_path)
    rows = []
    for p in pred["nights"]:
        if p["night"] not in hap:
            continue
        h = dict(hap[p["night"]])
        h["happened"] = happened(h)
        r = {**p, **h, "pile": (bases.get(p["night"]) or {}).get("pile")}
        r["verdict"] = verdict(p, h)
        rows.append(r)
    return {"map": map_name, "run": os.path.basename(run), "content": head.get("content"), "nights": rows, "pred": pred}


# ----- printing -----

def fmt(x):
    if x is None:
        return "none"
    if isinstance(x, float) and math.isinf(x):
        return "cannot"
    return f"{x:,.2f}" if isinstance(x, float) and x < 10 else f"{x:,.0f}"


def print_predict(pr):
    rows = pr["rows"]
    print(f"# Before he plays: {pr['map']}, " + ("his last game's base at each nightfall" if pr["from_run"] else "the --base base") + "\n")
    print("| Night | fire | base towers | towers needed | wood needed (wood ammo) | wood made | with stone ammo: wood + stone | pay | kill | deliver | "
          "breaks first | nothing in the base hurts | domes (monsters under them) | soldiers out | said |")
    print("|" + "---|" * 15)
    for r in pr["nights"]:
        stone = ", ".join(f"{fmt(v)} {k}" for k, v in r["stone_ammo"].items()) or "-"
        print(f"| {r['night']} | {r['fire']} | {fmt(r['towers'])} | {fmt(r['towers_needed'])} | {fmt(r['wood'])} | {fmt(r['made'])} | {stone} | "
              f"{fmt(r['pay'])} | {fmt(r['kill'])} | {fmt(r['deliver'])} | {ANSWERS.get(r['breaks'], '-')} | {', '.join(r['immune']) or '-'} | "
              f"{r['domes']} ({r['sheltered']}) | "
              f"{r['soldiers']} | {r['predicted']} |")
    print(f"\nHardest night: {pr['hardest']}. First night something breaks on this base: {pr['first_break'] or 'none'}.\n")


def print_grade(g):
    print(f"# His game {g['run']} on {g['map']} (content {g['content']}), graded\n")
    print("| Night | said | happened | fire lost | reached the fire | killed of sent | walls, buildings lost | ammunition used | wood the calculator needed |")
    print("|" + "---|" * 9)
    for r in g["nights"]:
        ammo = ", ".join(f"{fmt(v)} {k}" for k, v in r["ammo"].items()) or "-"
        print(f"| {r['night']} | {r['predicted']} | {r['happened']} | {r['fire_lost']:.0%} | {r['leaked']} | {r['killed']} of {r['spawned']} | "
              f"{r['walls_lost']}, {r['buildings_lost']} | {ammo} | {fmt(r['wood'])} |")
    print()
    for r in g["nights"]:
        print("- " + r["verdict"])
    print()


# ----- the page -----

def tip(shown, detail, right=False):
    """A word with its detail in a pop (docs/review.css and review.js, the shared tooltip of the review pages)."""
    return (f'<span class="tip" tabindex="0">{shown}<span class="pop{" right" if right else ""}">{html.escape(detail)}</span></span>')


def kit(name):
    """The review pages' shared tooltip kit (docs/review.css, review.js), copied into the page so it opens from anywhere as one file."""
    with open(os.path.join(E.ROOT, "docs", name)) as f:
        return f.read()


def page(pr, g, path):
    """One page per map: the prediction, then his graded game when there is one. A colour per verdict, few words, details in the pops."""
    col = {"held": "#2e7d32", "hurt": "#b26a00", "fell": "#b71c1c"}
    said = {"held": "holds", "hurt": "hard", "fell": "falls"}

    def chip(word, detail):
        return tip(f'<span class="chip" style="background:{col[word]};color:#fff">{said[word]}</span>', detail, right=True)

    def bar(x, detail):
        w = 100 if x is None or math.isinf(x) else min(100, x * 50)
        c = "#2e7d32" if x is not None and x <= 1 else "#b26a00" if x is not None and x <= GRADE["FELL_SHARE"] else "#b71c1c"
        return tip(f'<span class="meter"><span style="width:{w:.0f}%;background:{c}"></span></span>', detail)

    body = []
    for r in pr["nights"]:
        stone = ", ".join(f"{fmt(v)} {k}" for k, v in r["stone_ammo"].items()) or "no stone feed in this base"
        nums = (f"Pay {fmt(r['pay'])}: wood the night costs over wood the camps make. Kill {fmt(r['kill'])}: the life arriving in the worst 20 "
                f"seconds over what the towers and soldiers take off in 20 seconds. Deliver {fmt(r['deliver'])}: how far the towers' own stock "
                "runs down; over 1 it ran dry. 1.0 is the limit for all three; the bar shows the worst. Example: kill 2.0 means twice the life "
                "the base can kill in time.")
        need = "no count of this mix clears it" if r["towers_needed"] is None else f"{r['towers_needed']}"
        towers = tip(f"{fmt(r['towers'])} &rarr; <b>{need}</b>",
                     f"Towers in the base: {fmt(r['towers'])}. Towers needed: the fewest, in the same mix, that kill everything the night sends "
                     "before the night's time runs out, if ammunition never ran short. More towers than needed and still red means feeding them is the problem.")
        wood = tip(f"{fmt(r['wood'])} / {fmt(r['made'])}",
                   f"Wood the night costs with plain wood ammunition: {fmt(r['wood'])}. Wood the camps make over the day, dusk and night: {fmt(r['made'])}. "
                   f"With stone arrows instead: {stone}.")
        short = {"pay": "wood", "kill": "towers", "deliver": "ammo"}.get(r["breaks"], "nothing")
        long_ = ANSWERS.get(r["breaks"], "nothing breaks") + ("; nothing here hurts the " + ", ".join(r["immune"]) if r["immune"] else "")
        breaks = tip(short + (" &#x26A0;" if r["immune"] else ""), long_)
        extra = []
        if r["domes"]:
            extra.append(tip(f"&#x1F6E1; {r['domes']}", f"{r['domes']} shield giants; {r['sheltered']} monsters walk under their domes, and only towers that pierce domes (the ballista, the lightning tower) hit them until the giant dies."))
        if r["soldiers"]:
            extra.append(tip(f"&#x2694; {r['soldiers']}", f"{r['soldiers']} soldiers out of the barracks at night, as many as the fish allows."))
        body.append(f"<tr><td><span class='night'>{r['night']}</span> {chip(r['predicted'], nums)}</td><td>{towers}</td><td>{wood}</td>"
                    f"<td class='m'>{bar(r['worst'], nums)}</td><td>{breaks} {' '.join(extra)}</td></tr>")
    graded = ""
    if g:
        lines = []
        for r in g["nights"]:
            ammo = ", ".join(f"{fmt(v)} {k}" for k, v in r["ammo"].items()) or "none"
            what = (f"Fire lost {r['fire_lost']:.0%}. Reached the fire: {r['leaked']}. Killed {r['killed']} of {r['spawned']}. Walls lost {r['walls_lost']}, "
                    f"buildings lost {r['buildings_lost']}. Ammunition used: {ammo}. Tries: {r['tries']}.")
            lines.append(f"<tr><td><span class='night'>{r['night']}</span></td><td>{chip(r['predicted'], 'What the calculator said before.')}</td>"
                         f"<td>{chip(r['happened'], what)}</td><td>{r['fire_lost']:.0%}</td><td>{r['leaked']}</td>"
                         f"<td class='v'>{tip('why', r['verdict'], right=True)}</td></tr>")
        graded = ("<h2>Your game: said against what happened</h2>"
                  f"<p class='sub'>{html.escape(g['run'])}. Green held (the fire lost under a tenth of its life), orange hard, red the fire went out.</p>"
                  "<table><tr><th>night</th><th>said</th><th>happened</th><th>fire lost</th><th>reached the fire</th><th></th></tr>"
                  + "".join(lines) + "</table>")
    else:
        graded = "<h2>Your game</h2><p class='sub'>Nothing graded yet: play a full game, then the calculator grades it here.</p>"
    doc = f"""<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{pr['map']}: the calculator</title><style>{kit('review.css')}</style><script>{kit('review.js')}</script>
<style>body{{background:#14171c;color:#dde;font:15px system-ui;margin:20px}}h1,h2{{color:#fff;margin:18px 0 4px}}.sub{{color:#9aa}}
table{{border-collapse:collapse;margin:10px 0}}td,th{{border-bottom:1px solid #2a3038;padding:6px 10px;text-align:left}}th{{color:#9aa;font-weight:600}}
.meter{{display:inline-block;width:120px;height:12px;background:#2a3038;border-radius:6px}}.meter span{{display:block;height:12px;border-radius:6px}}
@media (max-width:700px){{.m{{display:none}}td,th{{padding:6px 4px}}}}td{{white-space:nowrap}}
.band{{display:inline-block;border-left:4px solid #d9a441;background:#1c2128;padding:8px 14px;margin:6px 10px 6px 0}}.band b{{font-size:24px;color:#fff}}</style>
<h1>{pr['map']}: what each night needs</h1>
<p class="sub">On {"your last game's base at each nightfall" if pr["from_run"] else "a sample base"}. Hover or tap anything for the numbers.</p>
<div class="band">hardest night<br><b>{pr['hardest']}</b></div><div class="band">first night something breaks<br><b>{pr['first_break'] or 'none'}</b></div>
<table><tr><th>night</th><th>towers: have &rarr; need</th><th>wood: costs / made</th><th class='m'>closest to breaking</th><th>breaks first</th></tr>
{''.join(body)}</table>
{graded}
<details><summary>What the calculator counts and leaves out</summary><p>It counts your towers with what your belts bring them (through
junctions, storehouses and combiners), splash on a crowd, the hero's bow, your barracks soldiers, shield domes, and your walls holding the
monsters that walk. It leaves out traps, wood you carry by hand and mending, so it reads a little harder than a real night. Made by
content/economy_grade.py, card FTT-342.</p></details>"""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w") as f:
        f.write(doc)
    return path


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("predict")
    p.add_argument("--map", default="abbey")
    p.add_argument("--content", default=os.path.join(E.ROOT, "content"))
    p.add_argument("--run", default=None, help="his game on this map: its base at each nightfall")
    p.add_argument("--base", default=None)
    p.add_argument("--page", action="store_true")
    g = sub.add_parser("grade")
    g.add_argument("--run", required=True)
    g.add_argument("--nights", required=True, help="the replay's night file (make replay FILE=<run> NIGHTS=<file>)")
    g.add_argument("--bases", default=None, help="make his-bases' bases.jsonl, for his pile at each dusk")
    g.add_argument("--content", default=os.path.join(E.ROOT, "content"))
    g.add_argument("--page", action="store_true")
    a = ap.parse_args()
    if a.cmd == "predict":
        pr = predict(a.map, a.content, os.path.expanduser(a.run) if a.run else None, a.base)
        print_predict(pr)
        if a.page:
            print("page: " + page(pr, None, os.path.join(PAGE_DIR, a.map + ".html")))
        return 0
    gr = grade_run(a.run, a.nights, a.content, a.bases)
    print_grade(gr)
    if a.page:
        print("page: " + page(gr["pred"], gr, os.path.join(PAGE_DIR, gr["map"] + ".html")))
    return 0


if __name__ == "__main__":
    sys.exit(main())
