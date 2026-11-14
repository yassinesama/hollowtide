#!/usr/bin/env python3
"""Draw one dark static page from a game's perf file: is it smooth, what grows, what is the most likely bottleneck (14 Nov 2026).

Usage:
  dashboard.py <run.perf.jsonl | latest> [<second run.perf.jsonl | latest-2>] [--out <folder>] [--watch <seconds>]
One file: docs/perf/<stamp>.html. Two files: docs/perf/<stamp a>-vs-<stamp b>.html, the two runs side by side.
"latest" is the newest *.perf.jsonl in ~/Library/Logs/hollowtide/runs, "latest-2" the one before it.
The file may still be growing (a game in progress): a half written last line is skipped. --watch N redraws every N seconds
until stopped, and the page reloads itself every N seconds. docs/perf/index.html lists every page in the folder.
Standard library only. The game's field names live in FIELDS and PARTS below; change them there, nowhere else.
"""
import html
import json
import math
import pathlib
import sys
import time

E = html.escape
HERE = pathlib.Path(__file__).resolve().parent
RUNS = pathlib.Path.home() / "Library/Logs/hollowtide/runs"
DEFAULT_OUT = HERE.parents[1] / "docs" / "perf"

# logical name: key in one "sample" line, as world's Bridge/PerfLog.cs writes it (commit 315ed91, 14 Nov).
# Memory, gc and cpu come every 30 s only; the other samples have them missing, which the charts skip.
FIELDS = {
    "t": "t", "tick": "tick", "day": "day", "phase": "phase", "season": "season", "speed": "speed", "frames": "frames", "steps": "steps",
    "frame_avg": "frame_ms_avg", "frame_p95": "frame_ms_p95", "frame_worst": "frame_ms_worst",
    "sim_avg": "sim_step_ms_avg", "sim_worst": "sim_step_ms_worst", "fill_avg": "fill_ms_avg", "behind": "behind_ticks", "dropped": "dropped_ticks",
    "mono": "mono_heap_mb", "unity": "unity_alloc_mb", "resident": "rss_mb", "gc0": "gc0", "cpu": "cpu_percent",
    "items": "belt_items", "enemies": "enemies", "projectiles": "projectiles", "buildings": "buildings", "units": "units", "drawn": "instances_drawn",
    "draw_calls": "draw_calls", "batches": "batches", "setpass": "setpass_calls",
    "gfx_mb": "gfx_mb", "texture_mb": "texture_mb", "mesh_mb": "mesh_mb", "material_mb": "material_mb", "audio_mb": "audio_mb", "system_mb": "system_mb",
    "n_textures": "textures", "n_meshes": "meshes", "n_materials": "materials", "n_gameobjects": "gameobjects", "n_objects": "objects",
}
# objects of named part: [avg ms, worst ms, ...]. "parts" is the world's draw and the UI refresh only, so it sums to less than the frame.
PARTS = {"frame": "parts", "sim": "sim_parts"}
EVENT, EVENT_MS = "event", "ms"
PHASES = {0: "day", 1: "dusk", 2: "night"}
SAMPLE_S = 5.0
MIN_FRAMES = 10   # a 5 s window with fewer images than this is loading (his 14 Nov run: 1 image of 473 s), not play   # one sample line every 5 s
WORDS = {
    "frame": {"terrain_fog": "ground and fog", "buildings_walls": "buildings and walls", "belts": "belts and belt items", "enemies": "enemies",
              "units_hero": "units and the hero", "shots_effects": "shots and effects", "ui_bridge": "the interface", "other_world": "other world drawing",
              "rest": "rest of the frame (not split)"},
    "sim": {"roads": "roads", "belts": "moving belt items", "towers": "towers", "units": "units thinking", "enemies": "enemies thinking", "crowd": "crowd pushing",
            "projectiles": "shots, walls, deaths and lights", "relink": "recomputing links and start of tick", "other": "other rules"},
}


def word(kind, k):
    return WORDS[kind].get(k, k)

BG, CARD, DIM, LINE, TXT, WHITE = "#14171c", "#1c2128", "#39414c", "#6b7480", "#aab2bc", "#e6e8eb"
RED, GREEN, AMBER, BLUE, TEAL, PURPLE, PINK = "#e05a48", "#3fbf6a", "#d9a441", "#5aa0e0", "#2fb59a", "#b07ee8", "#e07ab0"
PALETTE = [BLUE, AMBER, TEAL, PURPLE, PINK, GREEN, "#c9c27a", "#8fa0b5", RED]
FONT = "-apple-system,Helvetica,Arial,sans-serif"


# ---------------- reading ----------------

def dig(obj, path):
    for k in path.split("."):
        if not isinstance(obj, dict) or k not in obj:
            return None
        obj = obj[k]
    return obj


class Run:
    def __init__(self, path):
        self.path = pathlib.Path(path)
        self.stamp = self.path.name.replace(".perf.jsonl", "")
        self.rows, self.events, self.meta, self.skipped = [], [], {}, 0
        self.breakdowns = []
        self.loading = 0   # kind "breakdown": 20 s in, then every 3 min (world, 14 Nov)
        for raw in self.path.read_text(errors="replace").splitlines():
            raw = raw.strip()
            if not raw:
                continue
            try:
                d = json.loads(raw)
            except ValueError:
                self.skipped += 1   # a half written last line while the game runs
                continue
            kind = d.get("kind")
            if kind == "event" or (kind is None and EVENT in d):
                self.events.append(d)
            elif kind == "breakdown":
                self.breakdowns.append(d)
            elif kind == "sample" and dig(d, FIELDS["frame_avg"]) is not None and dig(d, FIELDS["t"]) is not None:
                row = {k: dig(d, p) for k, p in FIELDS.items()}
                row["phase"] = PHASES.get(row["phase"], row["phase"])
                for part_kind, p in PARTS.items():
                    raw_parts = dig(d, p) or {}
                    row[part_kind + "_parts"] = {k: (v[0] if isinstance(v, list) and v else v) for k, v in raw_parts.items()}
                    row[part_kind + "_parts"] = {k: v for k, v in row[part_kind + "_parts"].items() if isinstance(v, (int, float))}
                fp = row["frame_parts"]
                # the rules run on their own thread on the Mac (world, 14 Nov): not part of the frame, their own lane.
                # busy share of that thread over the 5 s sample: (step + snapshot fill) x steps / 5000 ms
                row["sim_busy"] = None
                rest = (row["frame_avg"] or 0) - sum(fp.values())
                if rest > 0:
                    fp["rest"] = rest
                if row["frames"] is not None and row["frames"] < MIN_FRAMES:
                    self.loading += 1   # a window with almost no images: loading or a stall, kept out of averages and charts
                    continue
                self.rows.append(row)
            else:
                self.meta.update(d)
        self.rows.sort(key=lambda r: r["t"])
        # busy share of the rules thread over the real gap since the last sample (a sample can land up to 1 s late)
        prev = None
        for row in self.rows:
            gap = row["t"] - prev if prev is not None and 2.0 < row["t"] - prev < 12.0 else SAMPLE_S
            if row["sim_avg"] is not None and row["steps"]:
                row["sim_busy"] = (row["sim_avg"] + (row["fill_avg"] or 0)) * row["steps"] / (gap * 1000) * 100
            prev = row["t"]
        self.sample = bool(self.meta.get("sample")) or "sample" in self.stamp
        self.label = ("SAMPLE " if self.sample else "") + self.stamp

    def col(self, key):
        return [r[key] if isinstance(r[key], (int, float)) else None for r in self.rows]

    def minutes(self):
        return [r["t"] / 60 for r in self.rows]


def mean(xs):
    xs = [x for x in xs if x is not None]
    return sum(xs) / len(xs) if xs else 0.0


def pearson(a, b):
    pairs = [(x, y) for x, y in zip(a, b) if x is not None and y is not None]
    if len(pairs) < 3:
        return 0.0
    ma, mb = mean([p[0] for p in pairs]), mean([p[1] for p in pairs])
    sa = math.sqrt(sum((p[0] - ma) ** 2 for p in pairs))
    sb = math.sqrt(sum((p[1] - mb) ** 2 for p in pairs))
    return 0.0 if sa == 0 or sb == 0 else sum((p[0] - ma) * (p[1] - mb) for p in pairs) / (sa * sb)


def slope(xs, ys):
    pairs = [(x, y) for x, y in zip(xs, ys) if x is not None and y is not None]
    if len(pairs) < 3:
        return 0.0
    mx, my = mean([p[0] for p in pairs]), mean([p[1] for p in pairs])
    den = sum((p[0] - mx) ** 2 for p in pairs)
    return 0.0 if den == 0 else sum((p[0] - mx) * (p[1] - my) for p in pairs) / den


# ---------------- judging ----------------

HITCH_MS = 50.0


def judge(run):
    """Big numbers, a verdict in words and the single most likely bottleneck."""
    r = run.rows
    if not r:
        return {"cards": [], "verdict": "No data yet", "words": [], "bottleneck": "Nothing to judge: the file has no sample line yet.", "colour": DIM}
    avg = mean(run.col("frame_avg"))
    worst = [x for x in run.col("frame_worst") if x is not None]
    hitches = sum(1 for x in worst if x > HITCH_MS)
    q = max(1, len(r) // 4)
    first, last = mean(run.col("frame_avg")[:q]), mean(run.col("frame_avg")[-q:])
    grow = last / first if first else 1.0
    mem_rate = slope(run.minutes(), run.col("resident")) * 10   # MB per 10 minutes
    sim = mean(run.col("sim_avg"))
    words, colour = [], GREEN
    if hitches > max(2, 0.02 * len(r)):
        words.append(f"hitching ({hitches} moments over {HITCH_MS:.0f} ms)")
        colour = AMBER
    if grow > 1.3:
        words.append(f"slowing down over time (frame {grow:.1f} times slower at the end)")
        colour = RED if grow > 1.8 else AMBER
    if mem_rate > 20:
        words.append(f"memory growing ({mem_rate:.0f} MB every 10 minutes)")
        colour = RED if colour == RED or mem_rate > 60 else AMBER
    verdict = "Smooth" if not words else words[0][0].upper() + words[0][1:]

    # the bottleneck: what takes the most of the frame in the slowest quarter, and what frame time follows
    slow = sorted(r, key=lambda x: x["frame_avg"] or 0)[-q:]
    parts = {}
    for row in slow:
        for k, v in row["frame_parts"].items():
            parts[k] = parts.get(k, 0) + (v or 0) / len(slow)
    total = sum(parts.values()) or 1
    named = {k: v for k, v in parts.items() if k != "rest"}
    top = max(named, key=named.get) if named else None
    busy_rows = sorted([x for x in r if x["sim_busy"] is not None], key=lambda x: x["sim_busy"])
    busy_hi = mean([x["sim_busy"] for x in busy_rows[-q:]]) if busy_rows else 0.0
    behind = sum((x["behind"] or 0) + (x["dropped"] or 0) for x in r)
    corr = correlations(run)
    lead = max(corr, key=lambda c: abs(c[1])) if corr else None
    if behind > 0 or busy_hi > 60:
        sp = {}
        for row in busy_rows[-q:]:
            for k, v in row["sim_parts"].items():
                sp[k] = sp.get(k, 0) + (v or 0)
        sim_top = max(sp, key=sp.get) if sp else None
        b = f"The game rules thread: {busy_hi:.0f}% busy in its busiest quarter" + (f", {behind:,.0f} ticks late or dropped" if behind else "")
        b += (f", mostly {word('sim', sim_top)}." if sim_top else ". The file has no rules parts yet to say which part.")
        words.insert(0, "the rules cannot keep up" if behind else "the rules thread is nearly full")
        colour = RED if behind else (AMBER if colour == GREEN else colour)
    elif top:
        what = word("frame", top)
        b = f"{what[0].upper() + what[1:]}: {parts[top] / total * 100:.0f}% of the frame in the slowest quarter of the game"
        if lead and abs(lead[1]) >= 0.4:
            b += f"; frame time {strength(lead[1])} follows {lead[0]}"
        b += f". The rules thread is {busy_hi:.0f}% busy at its peak, so it still has room."
    else:
        b = "The file has no frame parts, so no bottleneck can be named."
    verdict = "Smooth" if not words else words[0][0].upper() + words[0][1:]
    fps = 1000 / avg if avg else 0
    cards = [
        ("Frame", f"{avg:.1f} ms", f"about {fps:.0f} images a second", GREEN if avg < 16.7 else AMBER if avg < 33 else RED,
         "The average time to draw one image. 16.7 ms means 60 images a second, 33 ms means 30."),
        ("Hitches", f"{hitches}", f"moments over {HITCH_MS:.0f} ms, worst {max(worst) if worst else 0:.0f} ms", GREEN if hitches <= 2 else AMBER if hitches < 0.05 * len(r) else RED,
         f"A hitch is a 5 s window whose slowest image took over {HITCH_MS:.0f} ms: you feel it as a stutter."),
        ("Rules thread", f"{busy_hi:.0f}%", f"busy at its peak, one step {sim:.2f} ms", GREEN if busy_hi < 40 and not behind else AMBER if busy_hi < 75 and not behind else RED,
         "The game rules (belts, routers, enemies) run on their own thread, 20 steps a second, apart from drawing. 100% busy means they have no time left and the game starts falling behind."),
        ("Memory", f"{mem_rate:+.0f} MB", "every 10 minutes of play", GREEN if mem_rate < 20 else AMBER if mem_rate < 60 else RED,
         "How fast the game's memory grows, a straight line fitted through the whole run. A steady climb that never levels off can end in a crash on a long game."),
    ]
    return {"cards": cards, "verdict": verdict, "words": words, "bottleneck": b, "colour": colour}


def strength(r):
    a = abs(r)
    return "closely" if a >= 0.7 else "somewhat" if a >= 0.4 else "hardly"


def correlations(run):
    fa = run.col("frame_avg")
    out = []
    for name, key in (("belt items", "items"), ("enemies", "enemies"), ("things drawn", "drawn"), ("memory", "resident"), ("game time", "t")):
        col = run.col(key)
        if any(v is not None for v in col):
            out.append((name, pearson(fa, col), key))
    return out


# ---------------- drawing ----------------

W, PAD_L, PAD_R, PAD_T, PAD_B = 1000, 46, 12, 12, 22


def t_(x, y, s, c=TXT, size=11, anchor="middle", weight=400):
    return f'<text x="{x:.1f}" y="{y:.1f}" fill="{c}" font-size="{size}" font-weight="{weight}" text-anchor="{anchor}" font-family="{FONT}">{E(str(s))}</text>'


def nice(v):
    if v <= 0:
        return 1
    e = 10 ** math.floor(math.log10(v))
    for m in (1, 2, 2.5, 5, 10):
        if m * e >= v:
            return m * e
    return 10 * e


def frame_box(runs, ymax, h, unit):
    """Axes, night bands and event marks shared by every chart. Returns (svg parts, x of minutes, y of value)."""
    tmax = max((r.rows[-1]["t"] / 60 for r in runs if r.rows), default=1) or 1
    ymax = nice(ymax * 1.05)
    X = lambda m: PAD_L + (W - PAD_L - PAD_R) * m / tmax
    Y = lambda v: PAD_T + (h - PAD_T - PAD_B) * (1 - v / ymax)
    p = [f'<rect x="0" y="0" width="{W}" height="{h}" rx="6" fill="#0f1216"/>']
    run = runs[0]
    start = None
    for i, row in enumerate(run.rows + [None]):
        night = row is not None and row["phase"] in ("night", "dusk")
        if night and start is None:
            start = run.rows[i - 1]["t"] / 60 if i else 0
        if not night and start is not None:
            end = row["t"] / 60 if row else tmax
            p.append(f'<rect x="{X(start):.1f}" y="{PAD_T}" width="{X(end) - X(start):.1f}" height="{h - PAD_T - PAD_B}" fill="#1a2140"/>')
            start = None
    for k in range(5):
        v = ymax * k / 4
        p.append(f'<line x1="{PAD_L}" x2="{W - PAD_R}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" stroke="#252b33"/>')
        p.append(t_(PAD_L - 5, Y(v) + 4, f"{v:g}", LINE, 10, "end"))
    step = nice(tmax / 8)
    m = 0.0
    while m <= tmax + 1e-9:
        p.append(t_(X(m), h - 6, f"{m:g} min", LINE, 10))
        m += step
    p.append(t_(W - PAD_R, PAD_T + 12, unit, LINE, 10, "end"))
    for j, r in enumerate(runs):
        for ev in r.events:
            col = BLUE if ev.get(EVENT) == "save" else PURPLE
            x = X(ev.get("t", 0) / 60)
            hgt = 10 if ev.get(EVENT) != "save" else h - PAD_T - PAD_B
            dash = ' stroke-dasharray="3 3"' if j else ""
            p.append(f'<line x1="{x:.1f}" x2="{x:.1f}" y1="{h - PAD_B - hgt:.1f}" y2="{h - PAD_B}" stroke="{col}" stroke-width="1" opacity="0.7"{dash}/>')
    return p, X, Y


def poly(xs, ys, X, Y, col, width=1.6, dash=False):
    pts = " ".join(f"{X(x):.1f},{Y(y):.1f}" for x, y in zip(xs, ys) if y is not None)
    d = ' stroke-dasharray="5 3"' if dash else ""
    return f'<polyline points="{pts}" fill="none" stroke="{col}" stroke-width="{width}" stroke-linejoin="round"{d}/>'


def line_chart(runs, series, unit, h=190):
    """series: (label, row key, colour). A second run is drawn dashed."""
    vals = [v for r in runs for _, k, _ in series for v in r.col(k) if v is not None]
    p, X, Y = frame_box(runs, max(vals, default=1), h, unit)
    for j, r in enumerate(runs):
        for label, k, col in series:
            p.append(poly(r.minutes(), r.col(k), X, Y, col, 1.6, dash=bool(j)))
    return f'<svg viewBox="0 0 {W} {h}" class="ch" role="img">{"".join(p)}</svg>'


def keys_of(run, kind):
    tot = {}
    for row in run.rows:
        for k, v in row[kind + "_parts"].items():
            tot[k] = tot.get(k, 0) + (v or 0)
    return sorted(tot, key=tot.get, reverse=True)


def stack_chart(run, kind, keys, h=190):
    tops = [sum((row[kind + "_parts"].get(k) or 0) for k in keys) for row in run.rows]
    p, X, Y = frame_box([run], max(tops, default=1), h, "ms")
    mins = run.minutes()
    base = [0.0] * len(run.rows)
    for i, k in enumerate(keys):
        upper = [b + (row[kind + "_parts"].get(k) or 0) for b, row in zip(base, run.rows)]
        pts = [f"{X(m):.1f},{Y(u):.1f}" for m, u in zip(mins, upper)] + [f"{X(m):.1f},{Y(b):.1f}" for m, b in reversed(list(zip(mins, base)))]
        p.append(f'<polygon points="{" ".join(pts)}" fill="{PALETTE[i % len(PALETTE)]}" opacity="0.85"/>')
        base = upper
    return f'<svg viewBox="0 0 {W} {h}" class="ch" role="img">{"".join(p)}</svg>'


def tip(text, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{text}<span class="pop">{pop}</span></span>'


def legend(items):
    return '<div class="lg">' + "".join(f'<span><i style="background:{c}"></i>{E(n)}</span>' for n, c in items) + "</div>"


def xy_chart(runs, xs, series, unit, h=190):
    """series: (label, values at xs in minutes, colour); bands and marks from the runs."""
    vals = [v for _, ys, _ in series for v in ys if v is not None]
    p, X, Y = frame_box(runs, max(vals, default=1), h, unit)
    for label, ys, col in series:
        p.append(poly(xs, ys, X, Y, col, 1.8))
        for x, y in zip(xs, ys):
            if y is not None:
                p.append(f'<circle cx="{X(x):.1f}" cy="{Y(y):.1f}" r="2.6" fill="{col}"/>')
    return f'<svg viewBox="0 0 {W} {h}" class="ch" role="img">{"".join(p)}</svg>'


def bars(pairs, unit, col=BLUE):
    """pairs: (name, value, detail). Plain horizontal bars, longest first."""
    pairs = sorted(pairs, key=lambda x: x[1] or 0, reverse=True)
    top = max((v or 0 for _, v, _ in pairs), default=1) or 1
    rows = []
    for name, v, detail in pairs:
        rows.append(tip(f'<span class="cr"><span class="cn" title="">{E(name)}</span><span class="cb"><span style="width:{(v or 0) / top * 100:.0f}%;background:{col}"></span></span><span class="cv">{v:g} {E(unit)}</span></span>',
                        E(f"{name}: {detail}")))
    return '<div class="crs">' + "".join(rows) + "</div>"


def breakdown_block(run, label):
    """Where the native memory and the draw calls go, from the breakdown lines: over time for the biggest, and the latest in bars."""
    bd = run.breakdowns
    if not bd:
        return ""
    xs = [b.get("t", 0) / 60 for b in bd]
    last = bd[-1]
    out = [f'<h2>Where the memory and draw calls go{(" (" + E(label) + ")") if label else ""}</h2>',
           f'<p class="sub">From the game\'s own inventory, taken 20 s in then every 3 minutes ({len(bd)} so far). The bars are the latest one, at {last.get("t", 0) / 60:.0f} min. Each list holds only the top entries the game writes.</p>']

    def over_time(key, title, why, n=5, idx=1, unit="MB"):
        latest = last.get(key) or {}
        names = sorted(latest, key=lambda k: (latest[k][idx] if isinstance(latest[k], list) else latest[k]) or 0, reverse=True)[:n]
        if not names:
            return ""
        series = []
        for i, nm in enumerate(names):
            ys = []
            for b in bd:
                v = (b.get(key) or {}).get(nm)
                ys.append((v[idx] if isinstance(v, list) else v) if v is not None else None)
            series.append((nm, ys, PALETTE[i % len(PALETTE)]))
        return f'<div class="box"><h3>{tip(E(title), E(why))}</h3>{xy_chart([run], xs, series, unit)}{legend([(a, c) for a, _, c in series])}</div>'

    def latest_bars(key, title, why, unit="MB", count_word="copies"):
        d = last.get(key) or {}
        if not d:
            return ""
        pairs = [(k, round(v[1], 1) if isinstance(v, list) else v, f"{v[0]} {count_word}, {v[1]:g} MB" if isinstance(v, list) else f"{v}") for k, v in d.items()]
        return f'<div class="box"><h3>{tip(E(title), E(why))}</h3>{bars(pairs, unit)}</div>'

    out.append(over_time("textures", "Biggest textures over time", "The five biggest images in memory at the latest inventory, and their size at each one before. A line that climbs is something being made again and again."))
    out.append(over_time("meshes", "Biggest meshes over time", "The five biggest 3D shapes in memory, followed over the game."))
    places = last.get("renderers_by_place") or {}
    if places:
        series, top = [], sorted(places, key=places.get, reverse=True)[:6]
        for i, nm in enumerate(top):
            series.append((nm, [(b.get("renderers_by_place") or {}).get(nm) for b in bd], PALETTE[i % len(PALETTE)]))
        series.append(("all renderers", [b.get("renderers") for b in bd], WHITE))
        out.append(f'<div class="box"><h3>{tip("Things drawn, by place in the scene", "Each renderer is one thing the screen may draw, which costs draw calls. Grouped by where it sits in the scene, so a group that keeps growing shows who adds them.")}</h3>{xy_chart([run], xs, series, "count")}{legend([(a, c) for a, _, c in series])}</div>')
    grid = [latest_bars("textures", "Textures now, by MB", "The top 12 images by memory, with how many copies."),
            latest_bars("meshes", "Meshes now, by MB", "The top 12 3D shapes by memory, with how many copies."),
            latest_bars("materials", "Materials now, by shader", "The top 8 shaders, with how many materials use each and their memory.", count_word="materials")]
    if places:
        grid.append(f'<div class="box"><h3>{tip("Renderers now, by place", "The top 15 places in the scene by number of enabled renderers.")}</h3>{bars([(k, v, f"{v} renderers") for k, v in places.items()], "")}</div>')
    grid = [g_ for g_ in grid if g_]
    if grid:
        out.append('<div class="pair">' + "".join(f"<div>{g_}</div>" for g_ in grid) + "</div>")
    rts = last.get("render_textures") or []
    if rts:
        out.append(f'<div class="box"><h3>{tip("Render textures now", "Images the game draws into, like the fog or a shadow map. Each line: name, size, anti aliasing, format, memory.")}</h3><div class="tw"><table>' + "".join(f"<tr><td>{E(str(x))}</td></tr>" for x in rts) + "</table></div></div>")
    return "".join(out)


def corr_strip(run):
    out = []
    for name, r, key in correlations(run):
        w = abs(r) * 100
        col = GREEN if abs(r) < 0.4 else AMBER if abs(r) < 0.7 else RED
        words = f"Frame time {strength(r)} follows {name}" + (" (it goes down when they go up)" if r < -0.4 else "")
        out.append(tip(f'<span class="cr"><span class="cn">{E(name)}</span><span class="cb"><span style="width:{w:.0f}%;background:{col}"></span></span><span class="cv">{r:+.2f}</span></span>',
                       E(words + f". The number is a correlation: +1 means they rise and fall together, 0 means no link. It shows a link, not a cause.")))
    note = ""
    cs = correlations(run)
    tr = next((r for n, r, k in cs if k == "t"), 0)
    if abs(tr) >= 0.7 and sum(1 for n, r, k in cs if k != "t" and abs(r) >= 0.7) >= 2:
        note = ('<p class="sub" style="margin:8px 0 0">Careful: frame time follows game time as closely as it follows the others, and they all grow over a game. '
                'This strip cannot tell which one causes it; the stacked chart of where the time goes says more, and a test with only belt items growing would settle it.</p>')
    return '<div class="crs">' + "".join(out) + "</div>" + note


def worst_table(run):
    rows = sorted([r for r in run.rows if r["frame_worst"] is not None], key=lambda r: r["frame_worst"], reverse=True)[:10]
    out = []
    for r in rows:
        near = [e for e in run.events if abs(e.get("t", -99) - r["t"]) <= 6]
        ev = ", ".join(f'{e.get(EVENT)} {e.get(EVENT_MS, "?")} ms' for e in near) or ""
        parts = r["frame_parts"]
        top = max((k for k in parts if k != "rest"), key=lambda k: parts[k] or 0, default="")
        mm, ss = divmod(int(r["t"]), 60)
        out.append(f'<tr><td>{mm}:{ss:02d}</td><td>day {r["day"]} {E(str(r["phase"] or ""))}</td><td class="num"><b>{r["frame_worst"]:.0f}</b></td><td class="num">{r["frame_avg"]:.1f}</td>'
                   f'<td class="num">{r["items"] if r["items"] is not None else ""}</td><td class="num">{r["enemies"] if r["enemies"] is not None else ""}</td>'
                   f'<td>{E(word("frame", top) if top else "")}</td><td>{E(ev)}</td></tr>')
    head = "<tr><th>when</th><th>game</th><th>worst ms</th><th>avg ms</th><th>belt items</th><th>enemies</th><th>biggest part</th><th>event nearby</th></tr>"
    return f'<div class="tw"><table>{head}{"".join(out)}</table></div>'


# ---------------- page ----------------

CSS = """
:root { color-scheme:dark; }
body { margin:0; background:#14171c; color:#e6e8eb; font:15px/1.45 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1120px; margin:0 auto; padding-block:18px 80px; padding-left:max(16px, env(safe-area-inset-left, 0px)); padding-right:max(16px, env(safe-area-inset-right, 0px)); }
h1 { font-size:24px; margin:0 0 4px; } h2 { font-size:18px; margin:26px 0 8px; } .sub { color:#aab2bc; margin:0 0 10px; }
a { color:#8cc4ff; }
.warn { background:#2a1f12; border:1px solid #d9a441; border-radius:10px; padding:8px 12px; color:#f0d9a8; margin:10px 0; font-size:14px; }
.verdict { border-radius:12px; padding:12px 14px; margin:10px 0; background:#1c2128; border-left:6px solid; }
.verdict b { font-size:20px; } .verdict p { margin:4px 0 0; color:#cfd3d8; }
.cards { display:grid; grid-template-columns:repeat(4, minmax(0,1fr)); gap:10px; }
.card { background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:10px 12px; min-width:0; border-top:4px solid; }
.card .k { font-size:12px; color:#aab2bc; text-transform:uppercase; letter-spacing:0.06em; } .card .v { font-size:28px; font-weight:800; } .card .w { font-size:13px; color:#cfd3d8; }
.pair { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:14px; } .pair > div { min-width:0; }
.box { background:#1c2128; border:1px solid #2a3039; border-radius:12px; padding:10px; margin-top:10px; min-width:0; }
.box h3 { margin:0 0 6px; font-size:15px; }
svg.ch { width:100%; height:auto; display:block; }
.lg { display:flex; flex-wrap:wrap; gap:4px 14px; font-size:12px; color:#aab2bc; margin-top:6px; }
.lg i { display:inline-block; width:12px; height:12px; border-radius:3px; margin-right:5px; vertical-align:-1px; }
.crs { display:flex; flex-direction:column; gap:6px; }
.cr { display:grid; grid-template-columns:minmax(80px,140px) minmax(0,1fr) 72px; gap:10px; align-items:center; font-size:14px; }
.cb { height:12px; background:#0f1216; border-radius:6px; overflow:hidden; } .cb span { display:block; height:100%; }
.cv { white-space:nowrap; text-align:right; font-variant-numeric:tabular-nums; }
.tw { overflow-x:auto; } table { border-collapse:collapse; width:100%; font-size:13px; }
th { text-align:left; color:#aab2bc; font-weight:600; padding:5px 8px; border-bottom:1px solid #39414c; white-space:nowrap; }
td { padding:5px 8px; border-bottom:1px solid #232932; white-space:nowrap; } td.num { text-align:right; font-variant-numeric:tabular-nums; }
.tip { position:relative; cursor:help; outline:none; }
.pop { display:none; position:fixed; z-index:1000; width:300px; box-sizing:border-box; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.45; box-shadow:0 6px 18px #000; text-align:left; pointer-events:none; white-space:normal; }
.tip.open > .pop { display:block; }
@media (max-width:700px) { .pop { left:max(12px, env(safe-area-inset-left, 0px)) !important; right:max(12px, env(safe-area-inset-right, 0px)); top:auto !important; bottom:calc(12px + env(safe-area-inset-bottom, 0px)); width:auto; } }
@media (max-width:860px) { .cards { grid-template-columns:repeat(2, minmax(0,1fr)); } .pair { grid-template-columns:1fr; } }
"""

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
  var openedAt = 0;
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(tip) { closeAll(tip); tip.classList.add('open'); place(tip, true); openedAt = Date.now(); }
  var hover = matchMedia('(hover: hover)').matches;
  document.addEventListener('mouseover', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.classList.contains('open')) open(t); });
  document.addEventListener('mouseout', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.contains(e.relatedTarget)) t.classList.remove('open'); });
  document.addEventListener('focusin', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t) open(t); });
  document.addEventListener('click', function (e) {
    var t = e.target.closest && e.target.closest('.tip');
    if (!t) { closeAll(null); return; }
    if (t.classList.contains('open') && Date.now() - openedAt > 400) { t.classList.remove('open'); t.blur(); } else open(t);
  });
  function placeAll() { document.querySelectorAll('.tip').forEach(function (t) { place(t, false); }); }
  addEventListener('load', placeAll); addEventListener('resize', placeAll);
})();
"""


def judged_block(run, j):
    out = [f'<div class="verdict" style="border-color:{j["colour"]}"><b>{E(run.label)}: {E(j["verdict"])}</b>']
    if len(j["words"]) > 1:
        out.append(f'<p>Also: {E("; ".join(j["words"][1:]))}.</p>')
    out.append(f'<p><b style="font-size:15px">Most likely bottleneck:</b> {E(j["bottleneck"])}</p></div>')
    out.append('<div class="cards">' + "".join(
        f'<div class="card" style="border-top-color:{c}">{tip(f"<span class=k>{E(k)}</span>", E(why))}<div class="v">{E(v)}</div><div class="w">{E(w)}</div></div>'
        for k, v, w, c, why in j["cards"]) + "</div>")
    return "".join(out)


def page(runs, refresh=None):
    js = [judge(r) for r in runs]
    two = len(runs) == 2
    title = runs[0].label + (f" vs {runs[1].label}" if two else "")
    p = [f'<!--perf:{json.dumps({"title": title, "verdict": " / ".join(j["verdict"] for j in js), "made": time.strftime("%Y-%m-%d %H:%M"), "sample": any(r.sample for r in runs)})}-->',
         '<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">',
         (f'<meta http-equiv="refresh" content="{refresh}">' if refresh else ""), f'<title>Perf {E(title)}</title><style>{CSS}</style></head><body><main>']
    p.append(f'<h1>How the game ran: {E(title)}</h1>')
    last = max((r.rows[-1]["t"] for r in runs if r.rows), default=0)
    p.append(f'<p class="sub">{sum(len(r.rows) for r in runs)} readings, one every 5 s, {last / 60:.0f} minutes of play. Made {time.strftime("%d %b %H:%M")}'
             + (f", redrawn every {refresh} s while the game runs" if refresh else "") + '. <a href="index.html">All runs</a></p>')
    if any(r.sample for r in runs):
        p.append('<div class="warn">MADE UP SAMPLE: these numbers were invented to build the page (tools/perf/make_sample.py). Nothing here is measured.</div>')
    for r in runs:
        if r.loading:
            p.append(f'<div class="warn">{E(r.label)}: {r.loading} window(s) with fewer than {MIN_FRAMES} images (loading or a freeze) left out of the averages and charts.</div>')
        if r.skipped:
            p.append(f'<div class="warn">{E(r.label)}: {r.skipped} unreadable line(s) skipped, usually the last line still being written.</div>')
    if two:
        p.append('<p class="sub">Two runs: the first is drawn solid, the second dashed, both on minutes since the start.</p>')
    p.append("".join(judged_block(r, j) for r, j in zip(runs, js)) if not two else '<div class="pair">' + "".join(f"<div>{judged_block(r, j)}</div>" for r, j in zip(runs, js)) + "</div>")

    p.append('<h2>Over the game</h2>')
    bands = legend([("dusk and night", "#1a2140"), ("save", BLUE), ("links recomputed (short tick)", PURPLE)])
    charts = [
        ("Frame time", "How long one image takes. Lower is smoother; the worst line shows stutters.", [("average", "frame_avg", BLUE), ("worst in 5 s", "frame_worst", RED)], "ms"),
        ("Rules step", "One step of the game rules, 20 a second, on its own thread: it does not slow the drawing directly.", [("average", "sim_avg", TEAL), ("worst in 5 s", "sim_worst", AMBER)], "ms"),
        ("Rules thread busy", "How much of its time the rules thread spends working: step plus snapshot fill, times steps, over the time since the last reading (about 5 s). Near 100% it cannot keep up.", [("busy", "sim_busy", TEAL)], "%"),
        ("Memory", "A line that climbs and never levels off is a leak.", [("resident", "resident", PURPLE), ("unity allocated", "unity", BLUE), ("mono heap", "mono", AMBER)], "MB"),
        ("Belt items and enemies", "What is alive in the world.", [("belt items", "items", AMBER), ("enemies", "enemies", RED), ("buildings", "buildings", STONE_C), ("units", "units", TEAL), ("shots", "projectiles", PINK)], "count"),
        ("Rules falling behind", "Rule steps the game could not run in time (behind) or gave up on (dropped). Above 0 means the rules cannot keep up.", [("behind", "behind", AMBER), ("dropped", "dropped", RED)], "ticks"),
        ("Things drawn", "Objects drawn per image.", [("drawn", "drawn", BLUE)], "count"),
        ("Draw calls", "Orders sent to the graphics card per image. Fewer is faster. A set pass is a change of material, the expensive kind.", [("draw calls", "draw_calls", RED), ("batches", "batches", AMBER), ("set pass", "setpass", PURPLE)], "per image"),
        ("Unity's memory by kind", "Unity's own counters, every 30 s: graphics, textures, meshes, materials, sound, system.", [("graphics", "gfx_mb", RED), ("textures", "texture_mb", BLUE), ("meshes", "mesh_mb", AMBER), ("materials", "material_mb", PURPLE), ("audio", "audio_mb", TEAL), ("system", "system_mb", PINK)], "MB"),
        ("Unity objects", "How many of each kind exist. A count that only climbs is something created and never freed.", [("objects", "n_objects", WHITE), ("game objects", "n_gameobjects", BLUE), ("materials", "n_materials", PURPLE), ("meshes", "n_meshes", AMBER), ("textures", "n_textures", TEAL)], "count"),
    ]
    for name, why, series, unit in charts:
        if not any(v is not None for r in runs for _, k, _ in series for v in r.col(k)):
            continue
        p.append(f'<div class="box"><h3>{tip(E(name), E(why))}</h3>{line_chart(runs, series, unit)}{legend([(a, c) for a, _, c in series])}{bands}</div>')

    bds = [breakdown_block(r, r.label if two else "") for r in runs]
    p.append("".join(bds))
    p.append('<h2>Where the time goes</h2>')
    for kind, name, why in (("frame", "Where one image's time goes", "Each colour is one named part of drawing an image, stacked. The rest is what the game does not split yet. The rules are not here: they run on their own thread."), ("sim", "Where the rules step goes", "Each colour is one named part of the game rules, stacked.")):
        blocks = []
        for r in runs:
            keys = keys_of(r, kind)
            if keys:
                blocks.append(f'<div class="box"><h3>{tip(E(name + (" (" + r.label + ")" if two else "")), E(why))}</h3>{stack_chart(r, kind, keys)}'
                              f'{legend([(word(kind, k), PALETTE[i % len(PALETTE)]) for i, k in enumerate(keys)])}</div>')
        if blocks:
            p.append('<div class="pair">' + "".join(f"<div>{b}</div>" for b in blocks) + "</div>" if two else "".join(blocks))

    p.append('<h2>What grew with what</h2><p class="sub">Does frame time rise with belt items, enemies, what is drawn, memory, or just time? Longer bar, closer link.</p>')
    p.append('<div class="pair">' + "".join(f'<div class="box"><h3>{E(r.label)}</h3>{corr_strip(r)}</div>' for r in runs) + "</div>" if two else f'<div class="box">{corr_strip(runs[0])}</div>')

    p.append('<h2>The ten worst moments</h2>')
    for r in runs:
        p.append(f'<div class="box">{"<h3>" + E(r.label) + "</h3>" if two else ""}{worst_table(r)}</div>')
    p.append(f'<p class="sub" style="margin-top:20px">Source: {E(", ".join(str(r.path) for r in runs))}. Built by tools/perf/dashboard.py.</p>')
    p.append(f'</main><script>{JS}</script></body></html>')
    out = "\n".join(p)
    assert "—" not in out and "–" not in out
    return out


STONE_C = "#9aa3ad"


def index(folder):
    rows = []
    for f in sorted(folder.glob("*.html"), reverse=True):
        if f.name == "index.html":
            continue
        head = f.read_text(errors="replace")[:600]
        meta = {}
        if head.startswith("<!--perf:"):
            try:
                meta = json.loads(head[len("<!--perf:"):head.index("-->")])
            except ValueError:
                meta = {}
        tag = '<span class="tag">sample</span>' if meta.get("sample") else ""
        rows.append(f'<tr><td><a href="{E(f.name)}">{E(meta.get("title", f.stem))}</a> {tag}</td><td>{E(meta.get("verdict", ""))}</td><td>{E(meta.get("made", ""))}</td></tr>')
    css = CSS + ".tag { background:#d9a441; color:#14171c; border-radius:6px; padding:0 6px; font-size:11px; font-weight:800; }"
    page_ = ('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">'
             f'<title>Perf runs</title><style>{css}</style></head><body><main><h1>How the game ran: every run</h1>'
             '<p class="sub">One page per run, or per pair of runs compared. Newest first.</p>'
             f'<div class="tw"><table><tr><th>run</th><th>verdict</th><th>made</th></tr>{"".join(rows)}</table></div></main></body></html>')
    (folder / "index.html").write_text(page_)


def resolve(a):
    if a in ("latest", "latest-2"):
        files = sorted(RUNS.glob("*.perf.jsonl"), key=lambda f: f.stat().st_mtime, reverse=True)
        k = 0 if a == "latest" else 1
        if len(files) <= k:
            sys.exit(f"no {'second ' if k else ''}perf file in {RUNS}")
        return files[k]
    return pathlib.Path(a)


def main():
    args, out, watch = [], DEFAULT_OUT, None
    it = iter(sys.argv[1:])
    for a in it:
        if a == "--out":
            out = pathlib.Path(next(it))
        elif a == "--watch":
            watch = int(next(it))
        else:
            args.append(a)
    if not 1 <= len(args) <= 2:
        sys.exit(__doc__)
    paths = [resolve(a) for a in args]
    out.mkdir(parents=True, exist_ok=True)
    while True:
        runs = [Run(p) for p in paths]
        name = "-vs-".join(r.stamp for r in runs) + ".html"
        (out / name).write_text(page(runs, watch))
        index(out)
        print(time.strftime("%H:%M:%S"), "wrote", out / name, "|", " / ".join(f"{r.label}: {len(r.rows)} readings" for r in runs), flush=True)
        if not watch:
            break
        time.sleep(watch)


if __name__ == "__main__":
    main()
