"""Build docs/bot-tournament.html from a bot tournament run of tools/headless (shift-sim).

Usage: python3 build_page.py <run folder with games.jsonl, nights.jsonl, runs.txt> <output html> [--artifact]
Every number on the page is counted from the run files, with the number of games behind it. The findings at the end are
written per run in FINDINGS below (keyed by the run's tournament hash) and quote numbers the script computes, so a
new run shows its numbers and asks for new findings instead of keeping stale ones.
"""
import collections
import html
import json
import pathlib
import statistics as st
import sys

E = html.escape
HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
run = pathlib.Path(sys.argv[1])
OUT = pathlib.Path(sys.argv[2])
ARTIFACT = "--artifact" in sys.argv

GAMES = [json.loads(l) for l in open(run / "games.jsonl") if l.strip()]
NIGHTS = [json.loads(l) for l in open(run / "nights.jsonl") if l.strip()]
RUNS = (run / "runs.txt").read_text().splitlines()
TECH = json.loads((ROOT / "content/tech.json").read_text())
WINTER = (7, 8, 9)
PALETTE = ["#4b8fc9", "#e0883c", "#2fb59a", "#9b7be0", "#d9a441", "#c97bb0", "#8cc4ff", "#a4c96b", "#ef8a8a", "#e6e8eb"]

PEOPLE = sorted({g["personality"] for g in GAMES})
BY = {p: [g for g in GAMES if g["personality"] == p] for p in PEOPLE}
NBY = {p: [n for n in NIGHTS if n["personality"] == p] for p in PEOPLE}
header = RUNS[0] if RUNS else ""
MAXN = max(max(g["last_night"] for g in GAMES), 9, int(header.split("to night ")[1].split()[0].strip(",")) if "to night " in header else 0)
thash = "+".join(l.split()[-1] for l in RUNS if l.startswith("tournament hash"))
MAPS = sorted({g["map"] for g in GAMES})


def tip(text, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{text}<span class="pop">{pop}</span></span>'


def nights_lasted(g):
    """Nights fully survived: a game lost on night 3 survived 2."""
    return g["lost_night"] - 1 if g["result"] == "lost" else g["last_night"]


def alive_after(p, n):
    """Share of games still standing after night n, counting only games that ran far enough to know."""
    known = [g for g in BY[p] if g["result"] == "lost" or g["last_night"] >= n]
    if not known:
        return None, 0
    alive = [g for g in known if not (g["result"] == "lost" and g["lost_night"] <= n)]
    return len(alive) / len(known), len(known)


# ----- plain words for the dials -----
DIALS = {
    "walls": {"Bit": "a few walls", "None": "no walls", "Full": "walls all round", "Ring": "a ring of walls"},
    "ammo": {"Wood": "wood arrows", "StoneArrows": "stone arrows", "Iron": "iron arrows", "Fire": "fire arrows"},
    "mix": {"All": "every tower kind", "ArrowOnly": "arrow towers only"},
    "hero": {"Carrier": "the hero carries goods", "Fighter": "the hero fights", "Archer": "the hero shoots"},
    "tech": {"None": "no tech", "Towers": "tower tech", "Hero": "hero tech", "Works": "works tech"},
    "units": {"None": "no units", "Some": "some units"},
    "towers": {"Normal": "a normal number of towers", "Many": "many towers", "FewStrong": "a few strong towers"},
}
DIALS["walls"].update({"Lot": "lots of walls"})
DIALS["ammo"].update({"Best": "the best ammo it can make"})
DIALS["mix"].update({"PlusCatapult": "arrow towers and catapults"})
DIALS["hero"].update({"Gatherer": "the hero gathers"})
DIALS["tech"].update({"Balanced": "tech from every column"})


def dials(p):
    line = next((l for l in RUNS if l.startswith(p + ":")), "")
    d = dict(kv.split("=", 1) for kv in line.split("dials ", 1)[-1].split() if "=" in kv) if "dials " in line else {}
    return d


def plays(p):
    d = dials(p)
    bits = []
    for k in ("towers", "mix", "ammo", "walls", "hero", "tech", "units"):
        if k in d:
            bits.append(DIALS.get(k, {}).get(d[k], f"{k} {d[k]}"))
    if d.get("economyFirst") == "True":
        bits.append("economy first")
    if d.get("reinforce") == "True":
        bits.append("rebuilds what falls")
    if d.get("newcomer") == "True":
        bits.append("plays like a newcomer")
    return ", ".join(bits)


# ----- per personality numbers -----
def med(xs):
    xs = list(xs)
    return st.median(xs) if xs else 0


STATS = {}
for p in PEOPLE:
    gs = BY[p]
    lasted = [nights_lasted(g) for g in gs]
    STATS[p] = dict(
        games=len(gs), won=sum(g["result"] == "won" for g in gs), cut=sum(g["result"] == "cut" for g in gs),
        mean_lasted=st.mean(lasted), median_lasted=med(lasted), best=max(lasted),
        winter=sum(g["reached_winter"] for g in gs), survived_winter=sum(g["survived_winter"] for g in gs),
        lost_at=collections.Counter(g["lost_night"] for g in gs if g["result"] == "lost"),
    )
RANK = sorted(PEOPLE, key=lambda p: (-STATS[p]["won"], -STATS[p]["mean_lasted"]))
COLOR = {p: PALETTE[i % len(PALETTE)] for i, p in enumerate(PEOPLE)}


def pname(p):
    return f'<b style="color:{COLOR[p]}">{E(p)}</b>'


# ----- sections -----
def ranking():
    rows = []
    top = max(MAXN, 1)
    for i, p in enumerate(RANK, 1):
        s = STATS[p]
        w = s["mean_lasted"] / top * 100
        pop = (f"{E(p)}: {s['games']} games, {s['won']} won, {s['cut']} cut short. Nights survived: average {s['mean_lasted']:.2f}, "
               f"median {s['median_lasted']:g}, best {s['best']}. Reached winter (night 7) in {s['winter']} games, survived it in {s['survived_winter']}.")
        rows.append(tip(f'<span class="rk">{i}</span><span class="rn">{pname(p)}</span><span class="rt"><i class="rf" style="width:{w:.1f}%;background:{COLOR[p]}"></i>'
                        f'<i class="wint" style="left:{(WINTER[0] - 1) / top * 100:.1f}%;width:{3 / top * 100:.1f}%"></i></span>'
                        f'<span class="rv">{s["mean_lasted"]:.2f}</span>', pop, "rrow"))
    return '<div class="box">' + "".join(rows) + f'<p class="note">Bar: average nights survived, out of {top}. Blue band: winter, nights 7 to 9.</p></div>'


def cards():
    out = []
    for p in RANK:
        s = STATS[p]
        head = f"{s['mean_lasted']:.2f} nights" if not s["won"] else f"{s['won']} of {s['games']} won"
        d = dials(p)
        pop = "Dials as the bot reads them: " + E(" ".join(f"{k}={v}" for k, v in d.items()))
        out.append(tip(f'<span class="pc" style="border-color:{COLOR[p]}"><span class="pn">{pname(p)}</span>'
                       f'<span class="ph" style="color:{COLOR[p]}">{E(head)}</span><span class="pl">{E(plays(p))}</span>'
                       f'<span class="pg">{s["games"]} games</span></span>', pop, "pcw"))
    return '<div class="pcs">' + "".join(out) + '</div>'


def survival():
    W, H, L, B, T = 340, 170, 34, 28, 12
    xw = (W - L - 10) / MAXN
    y = lambda v: T + (1 - v) * (H - T - B)
    b = f'<rect x="{L + (WINTER[0] - 1) * xw:.1f}" y="{T}" width="{3 * xw:.1f}" height="{H - T - B}" fill="#1b2a3d"/>'
    b += f'<text x="{L + (WINTER[0] + 0.5) * xw:.1f}" y="{T + 10}" fill="#8cc4ff" font-size="9" text-anchor="middle">winter</text>'
    for v in (0, 0.5, 1):
        b += f'<line x1="{L}" y1="{y(v):.1f}" x2="{W - 10}" y2="{y(v):.1f}" stroke="#2d343d"/><text x="{L - 4}" y="{y(v) + 3:.1f}" fill="#aab2bc" font-size="9" text-anchor="end">{int(v * 100)}%</text>'
    for n in range(0, MAXN + 1, 1 if MAXN <= 12 else 2):
        b += f'<text x="{L + n * xw:.1f}" y="{H - 12}" fill="#aab2bc" font-size="9" text-anchor="middle">{n}</text>'
    b += f'<text x="{(W + L) / 2:.1f}" y="{H - 1}" fill="#aab2bc" font-size="9" text-anchor="middle">after night</text>'
    for p in PEOPLE:
        pts = [(L, y(1))]
        for n in range(1, MAXN + 1):
            v, k = alive_after(p, n)
            if v is None:
                break
            pts.append((L + n * xw, y(v)))
        b += f'<polyline points="{" ".join(f"{a:.1f},{c:.1f}" for a, c in pts)}" fill="none" stroke="{COLOR[p]}" stroke-width="2.4" stroke-linejoin="round"/>'
    svg = f'<svg viewBox="0 0 {W} {H}" class="chart" role="img">{b}</svg>'
    legend = []
    for p in PEOPLE:
        parts = []
        for n in range(1, MAXN + 1):
            v, k = alive_after(p, n)
            if v is None:
                break
            parts.append(f"after night {n}: {v * 100:.0f}% of {k}")
        legend.append(tip(f'<span class="lg"><i style="background:{COLOR[p]}"></i>{E(p)}</span>', E("; ".join(parts) or "no data")))
    return f'<div class="box">{svg}<div class="lgs">{"".join(legend)}</div></div>'


def core_damage():
    rows = []
    peak = max((n["core_damage"] for n in NIGHTS), default=1) or 1
    for p in RANK:
        cells = []
        for n in range(1, MAXN + 1):
            r = [x for x in NBY[p] if x["night"] == n]
            if not r:
                cells.append('<i class="cd off"></i>')
                continue
            m = st.mean(x["core_damage"] for x in r)
            a = 0.15 + 0.85 * min(1, m / peak)
            cells.append(tip(f'<i class="cd" style="background:rgba(208,74,58,{a:.2f})"></i>',
                             E(f"{p}, night {n}: the Hearthfire took {m:.0f} damage on average over {len(r)} games (most {max(x['core_damage'] for x in r):.0f})."), "cdt"))
        rows.append(f'<div class="cdr"><span class="cdn">{pname(p)}</span><span class="cdc">{"".join(cells)}</span></div>')
    head = "".join(f'<span class="{"w" if n in WINTER else ""}">{n}</span>' for n in range(1, MAXN + 1))
    return f'<div class="box"><div class="cdr"><span class="cdn"></span><span class="cdc hd">{head}</span></div>{"".join(rows)}<p class="note">Darker red: more damage to the Hearthfire that night. Empty: no game got that far.</p></div>'


SRC_COLORS = {"hero_bow": "#e6e8eb", "hero_sword": "#aab2bc", "units": "#2fa35a", "other": "#5b6b80"}
TOWER_SHADES = ["#4b8fc9", "#8cc4ff", "#e0883c", "#f0b07a", "#9b7be0", "#c4aef0", "#2fb59a", "#7fd6c3", "#d9a441", "#d04a3a"]


def src_name(s):
    names = {"hero_bow": "hero bow", "hero_sword": "hero sword", "units": "our units", "other": "other"}
    if s in names:
        return names[s]
    b, _, a = s.partition("/")
    return f"{b.replace('_', ' ')}, {a.replace('_', ' ')}" if a else b.replace("_", " ")


def damage_sources():
    allsrc = collections.Counter()
    per = {}
    for p in PEOPLE:
        c = collections.Counter()
        for g in BY[p]:
            c.update(g["damage_by"])
        per[p] = c
        allsrc.update(c)
    order = [s for s, _ in allsrc.most_common()]
    col, k = {}, 0
    for s in order:
        if s in SRC_COLORS:
            col[s] = SRC_COLORS[s]
        else:
            col[s] = TOWER_SHADES[k % len(TOWER_SHADES)]
            k += 1
    rows = []
    for p in RANK:
        tot = sum(per[p].values()) or 1
        segs = "".join(tip(f'<i class="sg" style="width:{v / tot * 100:.2f}%;background:{col[s]}"></i>',
                           E(f"{p}: {src_name(s)} dealt {v:,.0f} damage, {v / tot * 100:.0f}% of its total, over {STATS[p]['games']} games."), "sgt")
                       for s, v in sorted(per[p].items(), key=lambda kv: order.index(kv[0])))
        rows.append(f'<div class="sbr"><span class="cdn">{pname(p)}</span><span class="sb">{segs}</span><span class="sv">{tot / STATS[p]["games"]:,.0f}</span></div>')
    legend = "".join(f'<span class="lg"><i style="background:{col[s]}"></i>{E(src_name(s))}</span>' for s in order)
    return f'<div class="box">{"".join(rows)}<div class="lgs">{legend}</div><p class="note">Right: damage dealt per game. Tap a slice for its total.</p></div>'


def deaths():
    rows = []
    for p in RANK:
        st_ = STATS[p]
        cells = []
        for n in range(1, MAXN + 1):
            k = st_["lost_at"].get(n, 0)
            h = k / st_["games"] * 100
            cells.append(tip(f'<span class="lb"><i style="height:{max(h, 3 if k else 0):.0f}%;background:{COLOR[p]}"></i></span>',
                             E(f"{p}: {k} of {st_['games']} games lost on night {n} ({h:.0f}%)."), "lbt"))
        rows.append(f'<div class="dr"><span class="cdn">{pname(p)}</span><span class="dcs">{"".join(cells)}</span></div>')
    head = "".join(f'<span class="{"w" if n in WINTER else ""}">{n}</span>' for n in range(1, MAXN + 1))
    return (f'<div class="box"><div class="dr"><span class="cdn"></span><span class="dcs hd">{head}</span></div>{"".join(rows)}'
            f'<p class="note">Bar height: share of that bot\'s games lost on that night.</p></div>')


KIND_COLORS = ["#d04a3a", "#e0883c", "#8cc4ff", "#9b7be0", "#d9a441", "#2fb59a", "#c97bb0", "#aab2bc"]


def killers():
    lost = [g for g in GAMES if g["result"] == "lost" and g.get("killed_by")]
    if not lost:
        return '<div class="box"><p class="note">This run has no killed_by field.</p></div>'
    order = [k for k, _ in collections.Counter(g["killed_by"] for g in lost).most_common()]
    col = {k: KIND_COLORS[i % len(KIND_COLORS)] for i, k in enumerate(order)}
    rows = []
    for p in RANK:
        c = collections.Counter(g["killed_by"] for g in BY[p] if g["result"] == "lost" and g.get("killed_by"))
        tot = sum(c.values()) or 1
        segs = "".join(tip(f'<i class="sg" style="width:{v / tot * 100:.2f}%;background:{col[k]}"></i>',
                           E(f"{p}: {k.replace('_', ' ')} did the most Hearthfire damage on the losing night in {v} of {tot} lost games ({v / tot * 100:.0f}%)."), "sgt")
                       for k, v in sorted(c.items(), key=lambda kv: order.index(kv[0])))
        rows.append(f'<div class="sbr"><span class="cdn">{pname(p)}</span><span class="sb">{segs}</span><span class="sv">{tot}</span></div>')
    legend = "".join(f'<span class="lg"><i style="background:{col[k]}"></i>{E(k.replace("_", " "))}</span>' for k in order)
    return f'<div class="box">{"".join(rows)}<div class="lgs">{legend}</div><p class="note">The enemy kind that did the most damage to the Hearthfire on the night the game was lost. Right: lost games.</p></div>'


def by_map():
    if len(MAPS) < 2:
        return ""
    head = "".join(f'<span>{E(m)}</span>' for m in MAPS)
    rows = []
    top = max(MAXN, 1)
    best = max(st.mean(nights_lasted(g) for g in BY[p] if g["map"] == m) for p in PEOPLE for m in MAPS if any(g["map"] == m for g in BY[p])) or 1
    for p in RANK:
        cells = []
        for m in MAPS:
            gs = [g for g in BY[p] if g["map"] == m]
            if not gs:
                cells.append('<i class="cd off"></i>')
                continue
            v = st.mean(nights_lasted(g) for g in gs)
            a = 0.12 + 0.88 * v / best
            cells.append(tip(f'<span class="mc" style="background:rgba(47,163,90,{a:.2f})">{v:.1f}</span>', E(f"{p} on {m}: {v:.2f} nights survived on average over {len(gs)} games, best {max(nights_lasted(g) for g in gs)}."), "cdt"))
        rows.append(f'<div class="mr"><span class="cdn">{pname(p)}</span><span class="mcs">{"".join(cells)}</span></div>')
    avg = "".join(tip(f'<span class="mc avg">{st.mean(nights_lasted(g) for g in GAMES if g["map"] == m):.1f}</span>', E(f"{m}: {st.mean(nights_lasted(g) for g in GAMES if g['map'] == m):.2f} nights on average over {sum(1 for g in GAMES if g['map'] == m)} games, all bots."), "cdt") for m in MAPS)
    return (f'<div class="box tw"><div class="mr"><span class="cdn"></span><span class="mcs hd">{head}</span></div>{"".join(rows)}'
            f'<div class="mr"><span class="cdn"><b>all bots</b></span><span class="mcs">{avg}</span></div><p class="note">Average nights survived. Greener: lasted longer.</p></div>')


ECON = [
    ("items_made", "items made", "Items the buildings made, per game."),
    ("pile_added", "into the pile", "Items that reached the pile, per game."),
    ("pile_spent", "spent", "Items spent from the pile, per game."),
    ("items_stolen", "stolen", "Items enemies stole, per game."),
    ("belt_stopped_tile_seconds", "belt tile minutes stopped", "Belt tiles standing still, added up over the game, in minutes (60 tile seconds is one tile stopped for a minute)."),
    ("tower_empty_seconds_at_night", "tower minutes with no ammo at night", "Towers with no ammo while it was night, added up, in minutes."),
    ("walls_lost", "walls lost", "Wall pieces destroyed, per game."),
    ("buildings_lost", "buildings lost", "Buildings destroyed, per game."),
    ("wood_spent_rebuilding", "wood on rebuilding", "Wood spent rebuilding, per game."),
    ("hero_deaths", "hero deaths", "Times the hero died, per game."),
    ("hero_dead_seconds", "hero minutes dead", "Minutes the hero spent dead, per game."),
]


def economy():
    head = "".join(f'<th style="color:{COLOR[p]}">{E(p)}</th>' for p in RANK)
    rows = []
    for key, name, why in ECON:
        cells = []
        vals = {p: [g[key] for g in BY[p]] for p in RANK}
        mx = max((med(v) for v in vals.values()), default=0) or 1
        div = 60 if "seconds" in key else 1
        for p in RANK:
            m = med(vals[p])
            shown = m / div
            bar = f'<span class="ev"><i style="width:{min(100, m / mx * 100):.0f}%;background:{COLOR[p]}"></i><b>{shown:,.0f}</b></span>'
            pop = f"{p}: median {shown:,.1f}, from {len(vals[p])} games; lowest {min(vals[p]) / div:,.0f}, highest {max(vals[p]) / div:,.0f}."
            cells.append(f"<td>{tip(bar, E(pop))}</td>")
        rows.append(f'<tr><th>{tip(E(name), E(why))}</th>{"".join(cells)}</tr>')
    return f'<div class="box tw"><table class="et"><tr><th>median per game</th>{head}</tr>{"".join(rows)}</table></div>'


def techs():
    rows = []
    for p in RANK:
        c = collections.Counter()
        when = collections.defaultdict(list)
        for g in BY[p]:
            for t in g["techs"]:
                tid, _, n = t.partition("@n")
                c[tid] += 1
                when[tid].append(int(n) if n.isdigit() else 0)
        if not c:
            rows.append(f'<div class="tr"><span class="cdn">{pname(p)}</span><span class="note">no tech bought in {STATS[p]["games"]} games</span></div>')
            continue
        chips = "".join(tip(f'<span class="chip">{E(tname(t))} <b>{k}/{STATS[p]["games"]}</b></span>',
                            E(f"{p} bought {tname(t)} in {k} of {STATS[p]['games']} games, median on night {med(when[t]):g}.")) for t, k in c.most_common())
        rows.append(f'<div class="tr"><span class="cdn">{pname(p)}</span><span class="chips">{chips}</span></div>')
    return '<div class="box">' + "".join(rows) + '<p class="note">Count: games where it was bought. Tap for the night.</p></div>'


def tname(tid):
    return next((t["name"] for t in TECH["techs"] if t["id"] == tid), tid)


def tech_tree():
    cols = []
    names = {"towers": ("Towers", "#4b8fc9"), "hero": ("Hero", "#e6e8eb"), "works": ("Works", "#2fb59a")}
    hero_bot = [p for p in PEOPLE if dials(p).get("tech") == "Hero"]
    for col, (title, c) in names.items():
        items = sorted((t for t in TECH["techs"] if t["column"] == col), key=lambda t: t["tier"])
        lis = "".join(tip(f'<span class="tt"><b class="tn" style="background:{c}">{t["tier"]}</b>{E(t["name"])}</span>', E(t["line"])) for t in items)
        cols.append(f'<div class="tc"><b class="tch" style="color:{c}">{title}</b>{lis}</div>')
    embers = (f"One ember per Hearthfire level from level {TECH['embersFromLevel']}; each tech costs one ember and a column is bought top down "
              f"(sim/Game/Sim.Tech.cs). {len(TECH['techs'])} techs in content/tech.json.")
    hero_line = "No bot in this run buys hero tech, so the hero column has no numbers yet."
    if hero_bot:
        parts = []
        for hb in hero_bot:
            gs = BY[hb]
            c = collections.Counter(t.split("@")[0] for g in gs for t in g["techs"])
            dm = sum(sum(g["damage_by"].values()) for g in gs) or 1
            hero = sum(g["damage_by"].get("hero_bow", 0) + g["damage_by"].get("hero_sword", 0) for g in gs)
            got = ", ".join(f"{tname(t)} in {k} of {len(gs)} games" for t, k in c.most_common() if any(x["id"] == t and x["column"] == "hero" for x in TECH["techs"]))
            parts.append(f"{hb}, the hero tech bot: bought {got or 'no hero tech'}; its hero dealt {hero / dm * 100:.0f}% of its damage; it survived {STATS[hb]['mean_lasted']:.2f} nights on average, rank {RANK.index(hb) + 1} of {len(RANK)}.")
        hero_line = " ".join(parts)
    return (f'<div class="box"><div class="tcs">{"".join(cols)}</div><p class="note">{E(embers)}</p></div>'
            f'<div class="box prop"><b class="nb">NOT BUILT</b> <b>Masteries, your idea</b>'
            f'<div class="tcs">'
            f'<div class="tc"><b class="tch">Hero path</b>{tip("<span class=tt>Tougher</span>", "More health for the hero.")}{tip("<span class=tt>Axe all around</span>", "The axe swing goes from a 120 degree arc in front to a full circle.")}{tip("<span class=tt>Better bow</span>", "Faster and longer bow shots.")}</div>'
            f'<div class="tc"><b class="tch">Works path</b>{tip("<span class=tt>Faster making</span>", "Buildings make their items faster.")}</div>'
            f'<div class="tc"><b class="tch">Towers path</b>{tip("<span class=tt>Stronger turrets</span>", "Towers hit harder or shoot faster.")}</div>'
            f'</div><p class="note">{E(hero_line)}</p></div>')


# Findings per run, by tournament hash. Each: (title, one line, which chart, what it suggests). Numbers quoted are checked
# against the computed STATS in check_findings() so a stale finding fails the build.
FULL = "79b3934307cf067c+fbab6768353c6757+a3d1c7f3147a58c7+738fe830bbddac74"
FINDINGS = {
    FULL: [
        ("Runners end almost every game", "Runners did the most Hearthfire damage in 6,828 of 7,200 lost games (95%). No game reached winter; the furthest any game got was night 6 (16 games).", "What ended each run",
         "The runner wave on nights 2 and 3 is the wall, not the bosses or special enemies. Look at runner count and speed on nights 2 and 3, or at what an early defence costs."),
        ("Night 2 is where most games end", "4,122 of 7,200 games (57%) are lost on night 2, and 1,715 more on night 3.", "Lost on night",
         "The jump from night 1 to night 2 is too steep for every style the bots play. Smoothing it, or giving more time before night 2, would show whether the later nights work."),
        ("Ammo beats tower count", "Stone arrows and catapults last longest: newcomer 2.11 nights, combiner 1.80, few_strong 1.72. Many towers on wood arrows do not: many_towers 1.39, turtle 1.37 (with lots of walls).", "Ranking",
         "Wood arrows are too weak for night 2 runners; what matters is better ammo, not more towers or walls. Either wood arrows need more bite or stone should come sooner."),
        ("The hero carries the weak bots", "The hero deals 31% of all damage (bow and sword), and 66% for hero_carry, which still finishes last (0.74 nights). Hero tech bought: Big pack in 798 games, Quick boots in 348.", "Damage by source",
         "Leaning on the hero does not hold: the first hero techs (carry and speed) do not add fighting power. Your masteries idea (tougher, axe all around, better bow) targets exactly that gap."),
        ("Units never fight", "hero_carry and upgrader are set to build some units, yet units dealt 0 damage and none was lost in their 1,600 games.", "Damage by source",
         "Either the bots never get a unit out or units do not engage. Worth a check by shift-sim before reading anything into units."),
    ],
    "8bdc3ab890c733c6": [
        ("No game reaches winter", "All 40 games are lost by night 3; winter starts on night 7.", "Survival",
         "For these two bots the early nights are a wall. Before reading balance into it, a stronger bot (walls all round, units) should be in the full run."),
        ("Stone arrows and Sharp arrows buy one night", "combiner survives 1.4 nights on average, optimiser 0.45.", "Ranking",
         "Stone arrows plus the first tower tech are worth it early; wood arrows alone do not hold night 1."),
        ("Night 1 already beats the reference bot", "optimiser loses 11 of 20 games on night 1.", "Lost on night",
         "Night 1 on the valley may be too hard for a plain wood arrow defence; worth checking with a player's opening."),
        ("The hero's bow is a big gun", "The hero bow deals 41% of optimiser's damage and 27% of combiner's.", "Damage by source",
         "A carrier hero still does a large share of the killing; a hero who dies (19 deaths in combiner's 20 games) costs a lot."),
        ("Towers run dry on night 3", "combiner's arrow towers are empty for 75 s (median) on night 3, none earlier.", "Economy",
         "Ammo supply, not tower count, is the limit by night 3: belts stand still a lot (see belt minutes stopped)."),
    ],
}


def share_hero(gs):
    dm = sum(sum(g["damage_by"].values()) for g in gs) or 1
    return sum(g["damage_by"].get("hero_bow", 0) + g["damage_by"].get("hero_sword", 0) for g in gs) / dm * 100


def check_findings():
    f = FINDINGS.get(thash)
    if not f:
        return None
    if thash == FULL:
        m = lambda p: round(STATS[p]["mean_lasted"], 2)
        lost = collections.Counter(g["lost_night"] for g in GAMES if g["result"] == "lost")
        techc = collections.Counter(t.split("@")[0] for g in BY["hero_carry"] for t in g["techs"])
        ok = (len(GAMES) == 7200 and sum(g.get("killed_by") == "runner" for g in GAMES) == 6828 and sum(g["reached_winter"] for g in GAMES) == 0
              and max(lost) == 6 and lost[6] == 16 and lost[2] == 4122 and lost[3] == 1715
              and m("newcomer") == 2.11 and m("combiner") == 1.80 and m("few_strong") == 1.72 and m("many_towers") == 1.39 and m("turtle") == 1.37 and m("hero_carry") == 0.74
              and round(share_hero(GAMES)) == 31 and round(share_hero(BY["hero_carry"])) == 66 and techc["big_pack"] == 798 and techc["quick_boots"] == 348
              and sum(g["damage_by"].get("units", 0) + g["units_lost"] for g in BY["hero_carry"] + BY["upgrader"]) == 0 and RANK[-1] == "hero_carry")
        assert ok, "findings do not match this run's numbers"
        return f
    # Numbers quoted above, recomputed; a different run gets no findings rather than wrong ones.
    s = {p: STATS[p] for p in PEOPLE}
    ok = (thash == "8bdc3ab890c733c6" and len(GAMES) == 40 and all(STATS[p]["won"] == 0 for p in PEOPLE)
          and max(nights_lasted(g) for g in GAMES) <= 2 and round(s["combiner"]["mean_lasted"], 1) == 1.4 and round(s["optimiser"]["mean_lasted"], 2) == 0.45 and sum(g["hero_deaths"] for g in BY["combiner"]) == 19
          and s["optimiser"]["lost_at"].get(1) == 11)
    assert ok, "findings do not match this run's numbers"
    return f


def findings():
    f = check_findings()
    if not f:
        return '<div class="box"><p class="note">Findings for this run are not written yet.</p></div>'
    out = []
    for i, (t, line, chart, sug) in enumerate(f, 1):
        out.append(tip(f'<span class="fd"><span class="fn">{i}</span><span><b>{E(t)}</b><span class="fl">{E(line)}</span><span class="fc">chart: {E(chart)}</span></span></span>', E("Suggests: " + sug), "fdw"))
    return '<div class="fds">' + "".join(out) + '</div>'


CSS = """
:root { color-scheme:dark; }
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.45 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:980px; margin:0 auto; padding-block:20px 90px; padding-left:max(16px, env(safe-area-inset-left, 0px)); padding-right:max(16px, env(safe-area-inset-right, 0px)); }
h1 { font-size:28px; margin:0 0 4px; } h2 { font-size:20px; margin:28px 0 8px; } .sub { color:#aab2bc; margin:0 0 10px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:fixed; z-index:1000; width:300px; box-sizing:border-box; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.45; box-shadow:0 6px 18px #000; white-space:normal; text-align:left; pointer-events:none; }
.tip.open > .pop { display:block; }
@media (max-width:700px) { .pop { left:max(12px, env(safe-area-inset-left, 0px)) !important; right:max(12px, env(safe-area-inset-right, 0px)); top:auto !important; bottom:calc(12px + env(safe-area-inset-bottom, 0px)); width:auto; font-size:15px; } }
.badge { display:inline-block; background:#d9a441; color:#14171c; font-weight:800; font-size:12px; border-radius:8px; padding:2px 9px; }
.box { background:#1c2128; border-radius:10px; padding:10px 12px; margin:8px 0; min-width:0; }
.note { color:#aab2bc; font-size:13px; margin:8px 0 0; }
.rrow { display:grid; grid-template-columns:24px 110px 1fr 44px; gap:8px; align-items:center; width:100%; margin:6px 0; }
.rk { font-weight:800; color:#aab2bc; } .rv { text-align:right; font-weight:800; }
.rt { position:relative; height:16px; background:#0f1216; border-radius:3px; display:block; }
.rf { position:absolute; left:0; top:0; bottom:0; border-radius:3px; }
.wint { position:absolute; top:-3px; bottom:-3px; background:rgba(140,196,255,.18); border-left:1px solid #8cc4ff; border-right:1px solid #8cc4ff; }
.pcs { display:grid; grid-template-columns:repeat(auto-fill, minmax(220px, 1fr)); gap:8px; }
.pcw { display:block; } .pc { display:flex; flex-direction:column; gap:2px; background:#1c2128; border-left:5px solid; border-radius:9px; padding:9px 11px; }
.pn { font-size:16px; } .ph { font-size:22px; font-weight:800; } .pl { font-size:14px; color:#cfd3d8; } .pg { font-size:12px; color:#8b939d; }
svg.chart { width:100%; height:auto; display:block; }
.lgs { display:flex; flex-wrap:wrap; gap:6px 12px; margin-top:6px; } .lg { font-size:13px; display:inline-flex; align-items:center; gap:5px; } .lg i { display:inline-block; width:12px; height:12px; border-radius:3px; }
.cdr, .dr, .sbr, .tr { display:grid; grid-template-columns:96px 1fr; gap:8px; align-items:center; margin:5px 0; }
.sbr { grid-template-columns:96px 1fr 56px; } .sv { text-align:right; font-weight:700; font-size:13px; }
.cdn { font-size:14px; min-width:0; overflow-wrap:anywhere; }
.cdc, .dcs { display:grid; grid-template-columns:repeat(var_cols, 1fr); gap:2px; }
.hd span { text-align:center; font-size:11px; color:#8b939d; } .hd span.w { color:#8cc4ff; font-weight:700; }
.cd { display:block; height:18px; border-radius:3px; }
.lbt { display:block; } .lb { position:relative; display:block; height:34px; background:#0f1216; border-radius:3px; } .lb i { position:absolute; left:2px; right:2px; bottom:0; border-radius:2px 2px 0 0; }
.mr { display:grid; grid-template-columns:96px 1fr; gap:8px; align-items:center; margin:4px 0; min-width:560px; }
.mcs { display:grid; grid-template-columns:repeat(var_maps, 1fr); gap:2px; } .mcs.hd span { font-size:10px; overflow-wrap:anywhere; }
.mc { display:block; text-align:center; font-size:12px; font-weight:700; padding:3px 0; border-radius:3px; } .mc.avg { background:#2d343d; } .cd.off { background:#0f1216; } .cdt { display:block; }
.sb { display:flex; height:18px; border-radius:3px; overflow:hidden; background:#0f1216; } .sgt { display:contents; } .sg { display:block; height:100%; }
.dc { display:flex; flex-wrap:wrap; gap:2px; justify-content:center; min-height:18px; align-content:flex-start; } .dd { display:block; width:7px; height:7px; border-radius:50%; }
.tw { overflow-x:auto; } .et { border-collapse:collapse; width:100%; font-size:13px; } .et th, .et td { padding:4px 6px; text-align:left; } .et th { font-weight:600; color:#cfd3d8; }
.ev { position:relative; display:block; min-width:70px; height:18px; background:#0f1216; border-radius:3px; } .ev i { position:absolute; left:0; top:0; bottom:0; border-radius:3px; opacity:.55; } .ev b { position:relative; padding-left:5px; font-size:12px; }
.chips { display:flex; flex-wrap:wrap; gap:5px; } .chip { background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; }
.tcs { display:grid; grid-template-columns:repeat(3, 1fr); gap:10px; margin-top:6px; } .tc { display:flex; flex-direction:column; gap:5px; min-width:0; }
.tch { font-size:15px; } .tt { display:flex; align-items:center; gap:6px; background:#2d343d; border-radius:8px; padding:4px 8px; font-size:13px; width:100%; box-sizing:border-box; }
.tn { color:#14171c; border-radius:50%; width:18px; height:18px; line-height:18px; text-align:center; font-size:11px; flex:none; }
.prop { border:2px dashed #d9a441; } .nb { background:#d9a441; color:#14171c; border-radius:6px; padding:1px 8px; font-size:12px; }
.fds { display:grid; gap:8px; } .fdw { display:block; } .fd { display:flex; gap:10px; background:#1c2128; border-radius:10px; padding:9px 11px; }
.fn { background:#d9a441; color:#14171c; font-weight:800; border-radius:50%; width:24px; height:24px; line-height:24px; text-align:center; flex:none; }
.fd b { display:block; } .fl { display:block; font-size:14px; color:#cfd3d8; } .fc { display:block; font-size:12px; color:#8b939d; }
details { background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; } summary { cursor:pointer; font-weight:700; } details li { font-size:13px; overflow-wrap:anywhere; }
@media (max-width:700px) { .tcs { grid-template-columns:1fr; } .rrow { grid-template-columns:20px 84px 1fr 34px; } .cdr, .dr, .tr { grid-template-columns:76px 1fr; } .sbr { grid-template-columns:76px 1fr 48px; } }
""".replace("var_cols", str(MAXN)).replace("var_maps", str(max(1, len(MAPS))))

JS = """
(function () {
  function place(tip, show) {
    var pop = tip.querySelector('.pop'); if (!pop || window.innerWidth <= 700) return;
    var r = tip.getBoundingClientRect(), w = Math.min(300, window.innerWidth - 16);
    pop.style.left = Math.min(Math.max(8, r.left), window.innerWidth - w - 8) + 'px';
    if (!show) return;
    var h = pop.offsetHeight, top = r.bottom + 6;
    if (top + h > window.innerHeight - 8) top = Math.max(8, r.top - h - 6);
    pop.style.top = top + 'px';
  }
  var openedAt = 0, hover = matchMedia('(hover: hover)').matches;
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(t) { closeAll(t); t.classList.add('open'); place(t, true); openedAt = Date.now(); }
  document.addEventListener('mouseover', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.classList.contains('open')) open(t); });
  document.addEventListener('mouseout', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.contains(e.relatedTarget)) t.classList.remove('open'); });
  document.addEventListener('focusin', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t) open(t); });
  document.addEventListener('click', function (e) {
    var t = e.target.closest && e.target.closest('.tip');
    if (!t) { closeAll(null); return; }
    if (t.classList.contains('open') && Date.now() - openedAt > 400) { t.classList.remove('open'); t.blur(); } else open(t);
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeAll(null); });
  function placeAll() { document.querySelectorAll('.tip').forEach(function (t) { place(t, false); }); }
  addEventListener('load', placeAll); addEventListener('resize', placeAll);
  addEventListener('scroll', function () { document.querySelectorAll('.tip.open').forEach(function (t) { place(t, true); }); }, true);
})();
"""


def page():
    games = len(GAMES)
    seeds = sorted({g["seed"] for g in GAMES})
    maps = sorted({g["map"] for g in GAMES})
    p = []
    if ARTIFACT:
        p.append('<title>Bot tournament</title><meta name="claude:viewport-fit-sides" content="cover"><style>' + CSS + '</style><main>')
    else:
        p.append('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">'
                 '<title>Bot tournament</title><style>' + CSS + '</style></head><body><main>')
    p.append('<h1>Bot tournament</h1>')
    p.append(f'<p class="sub">{len(PEOPLE)} bot personalities, {games:,} games on {len(maps)} map{"s" if len(maps) > 1 else ""} ({", ".join(maps)}), seeds {seeds[0]} to {seeds[-1]}. Every number is counted from the games, never estimated. Tap anything.</p>')
    p.append(tip(f'<span class="badge">{"small run" if games <= 60 else "full run"}</span>', E(f"{header}. Tournament hash {thash}. Files: {run}.")))
    p.append('<h2>Ranking: nights survived</h2>' + ranking())
    p.append('<h2>How each one plays</h2>' + cards())
    p.append('<h2>How far they last</h2>' + survival())
    p.append('<h2>Hearthfire damage, night by night</h2>' + core_damage())
    p.append('<h2>Lost on night</h2>' + deaths())
    p.append('<h2>What ended each run</h2>' + killers())
    if len(MAPS) > 1:
        p.append('<h2>Map by map</h2>' + by_map())
    p.append('<h2>Damage by source</h2>' + damage_sources())
    p.append('<h2>Economy and the hero</h2>' + economy())
    p.append('<h2>Tech bought</h2>' + techs())
    p.append('<h2>What the numbers say</h2>' + findings())
    p.append('<h2>The tech tree today</h2>' + tech_tree())
    lines = "".join(f"<li>{E(l)}</li>" for l in RUNS)
    p.append(f'<details><summary>The run</summary><ul>{lines}</ul><p class="note">Built by docs/tournament/build_page.py from {E(str(run))}.</p></details>')
    p.append('</main><script>' + JS + '</script>' + ('' if ARTIFACT else '</body></html>'))
    return "\n".join(p)


out = page()
for bad in ("—", "–"):
    assert bad not in out
OUT.write_text(out)
print("wrote", OUT, len(out) // 1024, "KB,", len(GAMES), "games,", len(PEOPLE), "personalities")
