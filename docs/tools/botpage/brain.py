"""The brain's part of docs/bot-training.html: every input it reads with a plain name and a tooltip, its real weights drawn as
lines as thick as the weight, and a reading of each hidden unit.

Everything comes from files, nothing is typed twice: the weights from the newest saved state under tools/concept-learner/out
(their names are "choice|input", "hN<input" and "choice|hN"), the inputs the code defines but the saved brain has not met yet
from tools/headless (the PlanBot files). The plain words for each family of inputs are below.
"""
import html
import json
import pathlib
import re

import reward
from words import COVER_KINDS, FIRE, HERO_DO, ITEM_MEASURES, ITEMS, MET, NEEDS, NEW, PLACE_MEASURES, PLACES, RENAMED, ROAD, SINGLES
from kit import DOWN, ECON, FACTS, NET, SCRIPT, UP, chip, chips, tabs, tip

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "tools/concept-learner/out"
HEADLESS = ROOT / "tools/headless"

GROUPS = [
    ("moment", "The moment", "timing"),
    ("coming", "What comes tonight", "what comes tonight"),
    ("items", "Materials: stock and supply of every item", "stock and supply"),
    ("towers", "Towers and supply lines", "towers and lines"),
    ("lastnight", "How last night went", "how last night went"),
    ("plan", "The economy planner's answers", "the economy plan"),
    ("hero", "The hero right now", "the hero's fight"),
    ("places", "The hero's five places", "where the hero could stand"),
    ("heroacted", "What the hero already did tonight", "what the hero already did"),
    ("needs", "The base's choices: how far done, acted, room left", "what is already done"),
    ("cover", "The night's gap, in damage", "the gap in damage"),
    ("road", "Walls and towers on the road, and fire", "what the road is made of"),
    ("other", "Others", "other facts"),
]
THEME = {g[0]: g[2] for g in GROUPS}


def out_words(name):
    """Plain name and what it does, for a choice such as need:damage or hero:wall."""
    kind, _, key = name.partition(":")
    table = NEEDS if kind == "need" else HERO_DO
    return table.get(key, (name.replace(":", " "), "A choice the brain can rank."))


def describe(name, code_words=None):
    """(group, plain name, tooltip, row label or None) for one input."""
    if name in SINGLES:
        g, label, tipt = SINGLES[name]
        return g, label, tipt, None
    head, _, rest = name.partition(":")
    if head in ITEM_MEASURES and rest:
        item = ITEMS.get(rest, rest.replace("_", " "))
        label, tipt = ITEM_MEASURES[head]
        return "items", f"{item}: {label}", tipt.format(item=item), item
    m = re.fullmatch(r"hero:at:(\w+):([\w-]+)", name)
    if m and m.group(1) in PLACES and m.group(2) in PLACE_MEASURES:
        short, where = PLACES[m.group(1)]
        label, tipt = PLACE_MEASURES[m.group(2)]
        return "places", f"hero {short}: {label}", tipt.format(where=where), f"Hero {short}"
    if name.startswith("acted:hero:"):
        what = out_words(name[6:])[0].replace("Hero: ", "")
        return "heroacted", f"already did: {what}", f"Has the hero already done this tonight: {what}?||Yes reads 1, no reads 0.", None
    for prefix, label, tipt in (
            ("need:", "", ""),
            ("acted:need:", "acted today", "Has the bot already done this today?||Yes reads 1, no reads 0."),
            ("spots:", "room left", "How many more times this could be done right now.||2 reads 2. With 0, the bot is not asked about it.")):
        if name.startswith(prefix):
            key = name[len(prefix):]
            plain = NEEDS.get(key, (key, ""))[0]
            if prefix == "need:":
                label, tipt = MET.get(key, ("how far done", "How far this is already done.||Done reads 1, half done reads 0.5."))
            return "needs", f"{plain}: {label}", tipt, plain
    if name in ROAD:
        label, tipt = ROAD[name]
        return "road", label, tipt, label.split(": ")[0]
    m = re.fullmatch(r"fire:(tonight|next):([\w-]+)", name)
    if m and m.group(2) in FIRE:
        night = "tonight" if m.group(1) == "tonight" else "the night after"
        label, tipt = FIRE[m.group(2)]
        return "road", f"Fire {night}: {label}", tipt.format(night=night), f"Fire {night}"
    m = re.fullmatch(r"cover:(tonight|next):(.+)", name)
    if m:
        night = "tonight" if m.group(1) == "tonight" else "the night after"
        row, label, tipt = cover_words(night, m.group(2))
        kind = m.group(2).partition(":")[0]
        of = f"{COVER_KINDS.get(kind, kind)}, " if row.endswith(COVER_KINDS.get(kind, kind)) else ""   # the same four measures exist per kind of damage: name the kind
        return "cover", f"{night}, {of}{label}", tipt, row
    words = html.escape((code_words or {}).get(name, "A fact the scripts measure."))
    return "other", name.replace(":", " "), f"In the code's own words: {words}.", None


def cover_words(night, rest):
    """(row label, plain name, what||example) for one input of the gap in damage."""
    whole = {
        "need": ("damage a second needed", f"How much damage each second it takes to kill the monsters of {night}'s busiest stretch in time, all groups in it added up.||Groups with 900 and 600 life within 30 seconds: 50."),
        "have": ("damage a second the base can deal", f"How much damage each second the towers with shots can do in {night}'s busiest stretch. Each tower's time is counted once.||Two towers of 10 each: 20."),
        "gap": ("damage a second missing", f"How much damage each second is still missing for {night}.||50 needed and 20 ready: 30. Enough: 0."),
        "gap-hero": ("missing, once the hero helps", f"What is still missing for {night} when the hero fights too.||30 missing and the hero does 10: 20."),
        "hero:bow": ("what the hero's bow adds", f"How much damage each second the hero's bow adds in {night}'s busiest stretch.||It hits one monster at a time, so a bigger crowd changes nothing."),
        "hero:sword": ("what the hero's sword adds", f"How much damage each second the hero's sword adds in {night}'s busiest stretch.||A swing that hits 3 monsters adds 3 times as much as one that hits 1."),
        "held": ("share of the fight in a tower's reach", f"Of the places where {night}'s monsters stand at a wall (or walk, with no wall), the share a tower that can shoot reaches.||6 of 10 places in reach: 0.6."),
        "payable": ("can it be paid", f"Will there be enough wood and planks to build what is missing for {night}?||Yes reads 1, no reads 0."),
    }
    if rest.startswith("lacks:"):
        item = ITEMS.get(rest[6:], rest[6:].replace("_", " "))
        return (f"{night.capitalize()}, still lacking", f"{item} still lacking", f"The {item} the pile still lacks for the towers that would close {night}'s biggest gap.||The towers cost 80 and the pile holds 50: 30. Enough, or no gap: 0.")
    if rest in whole:
        label, tipt = whole[rest]
        return f"{night.capitalize()}, all together", label, tipt
    kind, _, what = rest.partition(":")
    kw = COVER_KINDS.get(kind, kind)
    against = {"single": "monsters best hit one by one", "blast": "crowds", "air": "flyers"}.get(kind, kw)
    per = {
        "need": ("needed", f"How much damage each second {night} needs against {against}, all groups of its busiest stretch added up.||Groups with 900 and 600 life within 30 seconds: 50. None coming: 0."),
        "have": ("the base can deal", f"How much damage each second the towers with shots can do to {against}, for {night}.||Two towers of 10 each: 20."),
        "share": ("share covered", f"Of the damage {night} needs against {against}, the share the towers can already do.||50 needed and 25 ready: 0.5."),
        "gap": ("missing", f"How much damage each second is still missing against {against}, for {night}.||50 needed and 20 ready: 30. Enough: 0."),
    }
    label, tipt = per.get(what, (what, "A number of the gap in damage."))
    return f"{night.capitalize()}, {kw}", label, tipt


# ---------------- reading the files ----------------

class Model:
    """The saved weights, split by layer: input to choice, input to hidden unit, hidden unit to choice."""

    def __init__(self, path, d):
        self.path, self.round = path, d.get("generation", "?")
        self.direct, self.hin, self.hout = {}, {}, {}
        self.outs, self.ins, self.hidden = [], [], []
        for k, v in d["mean"].items():
            if "|" not in k:
                h, i = k.split("<", 1)
                i = RENAMED.get(i, i)
                self.hin[(h, i)] = v
                continue
            o, i = (RENAMED.get(x, x) for x in k.split("|", 1))
            if o not in self.outs:
                self.outs.append(o)
            if re.fullmatch(r"h\d+", i):
                self.hout[(o, i)] = v
                if i not in self.hidden:
                    self.hidden.append(i)
            else:
                self.direct[(o, i)] = v
                if i not in self.ins:
                    self.ins.append(i)
        self.ruler = max(abs(v) for v in list(self.direct.values()) + list(self.hout.values()))
        self.ruler_in = max((abs(v) for v in self.hin.values()), default=1.0)
        lean = {i: sum(abs(self.direct[(o, i)]) for o in self.outs) for i in self.ins}
        low, top = min(lean.values()), max(lean.values())
        self.lean = {i: (v - low) / ((top - low) or 1.0) for i, v in lean.items()}


def load_model():
    """The newest saved state of the brain that has a curve on the page, or None."""
    recipes = [json.loads(p.read_text()).get("recipe", {}) for p in (ROOT / "tools/concept-learner/proofs").glob("*.json")]
    runs = {ROOT / r["stateFile"] for r in recipes if r.get("stateFile")}     # each curve names its own saved brain
    runs = [p for p in runs if p.exists()]
    files = sorted(runs + list(OUT.glob("state.json")), key=lambda p: p.stat().st_mtime, reverse=True)
    for p in files:
        d = json.loads(p.read_text())
        if isinstance(d, dict) and "mean" in d:
            return Model(p, d)
    return None


def code_inputs():
    """Inputs the scripts define now, from all their Facts files: (name, the code's own words). Names the code builds in loops are unrolled; those
    with another loop inside (one per item) are left out, the saved brain holds them already."""
    src = "\n".join(p.read_text() for p in sorted(HEADLESS.glob("PlanBot.Facts*.cs")))
    cover = (HEADLESS / "PlanBot.Cover.cs").read_text() if (HEADLESS / "PlanBot.Cover.cs").exists() else ""
    m = re.search(r"DamageKinds\s*=\s*\{([^}]*)\}", cover)
    loops = {"when": ["tonight", "next"], "dk": re.findall(r'"(\w+)"', m.group(1)) if m else list(COVER_KINDS), "pl": list(PLACES)}
    found = []
    for line in src.splitlines():
        here = dict(loops)
        each = re.search(r'foreach \(var (\w+) in new\[\] \{([^}]*)\}\)', line)      # a loop and its names on one line
        if each:
            here[each.group(1)] = re.findall(r'"([^"]+)"', each.group(2))
        for name, words in re.findall(r'names\.Add\(\(\$?"([^"]+)",\s*\$?"([^"]*)"', line):
            got = [(name, words)]
            for var, values in here.items():
                got = [(n.replace("{%s}" % var, v), w) for n, w in got for v in (values if "{%s}" % var in n else [""])]
            found += [(n, "" if "{" in w else w) for n, w in got if "{" not in n]
    for c in code_choices():      # each choice brings its own inputs
        found += [(f"acted:{c}", "")] + ([(c, ""), (f"spots:{c[5:]}", "")] if c.startswith("need:") else [])
    return found


def code_choices():
    """Choices the scripts offer now, the base's and the hero's: one line each in the lists of the PlanBot files."""
    src = "\n".join(p.read_text() for p in sorted(HEADLESS.glob("PlanBot*.cs")))
    return list(dict.fromkeys(re.findall(r'^\s*\("((?:need|hero):[a-z]+)",\s*"', src, re.M)))


# ---------------- tab 1: everything it reads ----------------

def input_chip(model, name, words, short=False):
    g, label, _, _ = describe(name, words)
    known = name in model.lean
    colour = f"rgba(75,143,201,{0.15 + 0.85 * model.lean[name]:.2f})" if known else "#5b6470"
    shown = label.split(": ", 1)[1] if short and ": " in label else label
    if g == "cover" and short:
        shown = cover_words(*re.fullmatch(r"cover:(tonight|next):(.+)", name).groups())[1]
    return chip(shown + ("" if known else " (new)"), in_pop(name, words, "" if known else NEW), "", colour)


def inputs_panel(model, arriving, words):
    names = model.ins + [n for n in arriving]
    by_group = {}
    for n in names:
        g, _, _, row = describe(n, words)
        by_group.setdefault(g, {}).setdefault(row, []).append(n)
    s = ""
    for g, title, _ in GROUPS:
        if g not in by_group:
            continue
        rows = by_group[g]
        count = sum(len(v) for v in rows.values())
        s += f'<h4 class="fam">{title} <span class="cnt">{count} inputs</span></h4>'
        if list(rows) == [None]:
            s += '<div class="chips">' + "".join(input_chip(model, n, words) for n in rows[None]) + "</div>"
        else:
            s += '<div class="grp fam">' + "".join(
                f'<b>{row}</b><div class="chips">' + "".join(input_chip(model, n, words, short=True) for n in ns) + "</div>" for row, ns in rows.items()) + "</div>"
    legend = chips([
        ("One input, one number", "Each chip below is one number the brain reads, many times a minute. Wood, planks and stone are separate inputs, never a sum."),
        ("Big numbers are squeezed", "So that one huge number cannot drown the others, most numbers are squeezed between 0 and 1 before the brain adds them up. A 1 becomes 0.5, a 9 becomes 0.9."),
        ("Brighter blue: it leans on it more", "The square's brightness adds up how hard this input pushes all the choices in the saved brain. Dim means the brain mostly ignores it for now.", FACTS),
        *([("Grey with (new)", "The scripts now measure it, but the saved brain was trained before it existed. It gets its weights at the next training.", "#5b6470")] if arriving else []),
        ("Facts and computed answers", "Some inputs are plain facts (wood in the pile). Others are answers a script works out exactly (what one more camp nets before the night). The brain keeps the judgment, not the arithmetic."),
    ])
    return legend + s


# ---------------- tab 2 and 3: the weights as lines ----------------

# The big drawing: one block per group of inputs, real page elements for the nodes (so the tooltips work on a tap) and the lines behind them.
ROW, CHOICE_ROW, BLOCK_MAX = 26, 25, 27          # pixels per input, pixels per choice, most inputs in one block
NET_W = 1152                                     # the drawing's width on a computer, so a number on a line is not stretched
IX, HX, OX = 36, 60, 74                          # where the three columns of nodes stand, in percent of the block's width


def blocks_of(model, words):
    """[(group, group title, part of it, [inputs])]: a long group is cut between two of its rows, so the choices stay beside its inputs."""
    out = []
    for g, title, _ in GROUPS:
        rows = {}
        for n in model.ins:
            d = describe(n, words)
            if d[0] == g:
                rows.setdefault(d[3], []).append(n)
        parts, names = [[]], [[]]
        for row, ns in rows.items():
            if parts[-1] and (len(parts[-1]) + len(ns) > BLOCK_MAX or g == "cover" and row.split(",")[0] != names[-1][-1].split(",")[0]):
                parts.append([])
                names.append([])
            parts[-1] += ns
            names[-1].append(row)
        for part, nm in zip(parts, names):
            if part:
                out.append((g, title, "" if len(parts) == 1 else nm[0].split(",")[0].lower() if g == "cover" else f"{nm[0]} to {nm[-1]}", part))
    return out


def wire(x1, y1, x2, y2, w, ruler, dash=False):
    """One weight as a line: as wide as the weight, green up, red down, faint when weak. An invisible wider twin catches the pointer and shows the number."""
    share = min(1.0, abs(w) / ruler)
    width = max(0.4, 9 * share)
    a, b = x1 * NET_W / 100, x2 * NET_W / 100
    d = f"M{a:.0f} {y1:.0f}L{b:.0f} {y2:.0f}"
    return (f'<g><path class="{"u" if w >= 0 else "d"}{" k" if dash else ""}" d="{d}" stroke-width="{width:.1f}" stroke-opacity="{0.05 + 0.95 * share * share:.2f}"/>'
            f'<path class="h" d="{d}" stroke-width="{width + 4:.0f}"/><text x="{(a + b) / 2:.0f}" y="{(y1 + y2) / 2 - 6:.0f}">{w:+.2f}</text></g>')


def wires(inner, height):
    return f'<svg viewBox="0 0 {NET_W} {height}" preserveAspectRatio="none" style="height:{height}px">{inner}</svg>'


def said(text):
    """A tooltip's first two lines from "what it is||example"."""
    what, _, example = text.partition("||")
    return f'<span class="rw">{what}</span>' + (f'<span class="rw ex">Example: {example}</span>' if example else "")


def pull(model, w, when="When this is high"):
    """What one line to a choice does, in words first."""
    side = f'<b style="color:{UP}">MORE</b>' if w >= 0 else f'<b style="color:{DOWN}">LESS</b>'
    return f'<span class="rw">{when}, the bot wants this choice {side}. Strength {abs(w):.2f} of {model.ruler:.2f} at most.</span>'


def in_pop(i, words, line=""):
    """The tooltip of an input, the same on every tab: what it is, an example, what its line does here, two reward lines at most."""
    return f'<b class="pn">{describe(i, words)[1]}</b>' + said(describe(i, words)[2]) + line + reward.lines_of(i, "inputs")


def out_pop(o, line=""):
    return f'<b class="pn">{out_words(o)[0]}</b>' + said(out_words(o)[1]) + line + reward.lines_of(o, "choices")


def unit_pop(model, h, line=""):
    u = read_unit(model, h)
    return f'<b class="pn">{h}, a guess</b><span class="rw">{u["lights"]}</span><span class="rw">{u["then"]}</span>{line}'


def node(cls, y, name, pop, colour, coin="", nid=""):
    """A node and its name: one element with the tooltip."""
    dot = f'<i style="background:{colour}"></i>'
    inner = f"{coin}<b>{name}</b>{dot}" if cls == "ni" else f"{dot}<b>{name}</b>{coin}"
    anchor = f' id="{nid}"' if nid else ""
    return f'<span class="tip {cls}"{anchor} tabindex="0" style="top:{y - 12:.0f}px">{inner}<span class="pop">{pop}</span></span>'


def block(model, words, ins, first=False):
    height = max(len(ins) * ROW, len(model.outs) * CHOICE_ROW) + 10
    ys = lambda n: [5 + (k + 0.5) * (height - 10) / n for k in range(n)]
    hy, oy = dict(zip(model.hidden, ys(len(model.hidden)))), dict(zip(model.outs, ys(len(model.outs))))
    s = ""
    for h in model.hidden:
        lines = "".join(wire(HX, hy[h], OX, oy[o], model.hout[(o, h)], model.ruler, True) for o in model.outs)
        s += f'<div class="n1">{wires(lines, height)}{node("nh", hy[h], h, unit_pop(model, h), NET)}</div>'
    start = 5 + (height - 10 - len(ins) * ROW) / 2
    strength = lambda i: max([abs(model.direct[(o, i)]) for o in model.outs] + [abs(model.hin[(h, i)]) for h in model.hidden])
    for k, i in sorted(enumerate(ins), key=lambda ki: strength(ki[1])):     # the strong ones last: their lines lie on top and catch the pointer
        y = start + (k + 0.5) * ROW
        lines = "".join(wire(IX, y, HX, hy[h], model.hin[(h, i)], model.ruler, True) for h in model.hidden)
        lines += "".join(wire(IX, y, OX, oy[o], model.direct[(o, i)], model.ruler) for o in model.outs)
        name = describe(i, words)[1]
        s += f'<div class="n1">{wires(lines, height)}{node("ni", y, name, in_pop(i, words), FACTS, reward.coin(i, "inputs"), reward.node_id(i, "in"))}</div>'
    for o in model.outs:
        s += node("no right", oy[o], out_words(o)[0], out_pop(o), SCRIPT, reward.coin(o, "choices"), reward.node_id(o, "ch") if first else "")
    return f'<div class="net" style="height:{height}px">{s}</div>'


def big_picture(model, words):
    """Every input a node, under its group; the hidden units and the choices stand again beside each group, so they are always in view."""
    blocks, jump, body, last = blocks_of(model, words), "", "", None
    for n, (g, title, part, ins) in enumerate(blocks):
        short = title.split(":")[0]
        bid = f"net-{g}" if g != last else f"net-{g}-{n}"
        if g != last:
            count = sum(len(b[3]) for b in blocks if b[0] == g)
            jump += f'<a href="#{bid}">{short} <small>{count}</small></a>'
        last = g
        body += (f'<div class="nhead" id="{bid}"><h4>{title}{f": {part}" if part else ""} <span class="cnt">{len(ins)} inputs</span></h4><a href="#net-list">list of groups</a></div>'
                 f'<div class="cap"><span style="color:{FACTS}">what it reads</span><span style="color:{NET}">hidden</span><span style="color:{SCRIPT}">choices</span></div>'
                 + block(model, words, ins, n == 0))
    return f'<nav class="jump net-list" id="net-list">{jump}</nav>{body}'


def strongest(pairs, n):
    return sorted(pairs, key=lambda kv: -abs(kv[1]))[:n]


def choice_panel(model, o, words):
    """One choice: the 12 inputs that push it hardest and the hidden units, each line as wide as its weight."""
    plain, does = out_words(o)
    does = does.split("||")[0]
    ins = strongest([(i, model.direct[(o, i)]) for i in model.ins], 12)
    height, oy = 440, 220
    ys = lambda n: [10 + (k + 0.5) * (height - 20) / n for k in range(n)]
    num = lambda w: f'<small style="color:{"#5cc98a" if w >= 0 else "#f0806f"}">{w:+.2f}</small>'
    s = ""
    for (i, w), y in zip(ins, ys(len(ins))):
        s += (f'<div class="n1">{wires(wire(IX, y, OX, oy, w, model.ruler), height)}'
              f'{node("ni", y, f"{describe(i, words)[1]} {num(w)}", in_pop(i, words, pull(model, w)), FACTS, reward.coin(i, "inputs"))}</div>')
    for h, y in zip(model.hidden, ys(len(model.hidden))):
        w = model.hout[(o, h)]
        s += (f'<div class="n1">{wires(wire(HX, y, OX, oy, w, model.ruler, True), height)}'
              f'{node("nh", y, f"{h} {num(w)}", unit_pop(model, h, pull(model, w, "When this switch is lit")), NET)}</div>')
    s += node("no right", oy, plain, out_pop(o), SCRIPT, reward.coin(o, "choices"))
    more = [describe(i, words)[1] for i, w in ins if w > 0][:3]
    less = [describe(i, words)[1] for i, w in ins if w < 0][:3]
    read = f'<p class="sub"><b>{plain}.</b> {does} Read as advice: it wants this more when <b>{"; ".join(more) or "nothing stands out"}</b> is high, and less when <b>{"; ".join(less) or "nothing stands out"}</b> is high.</p>'
    return read + f'<div class="net" style="height:{height}px">{s}</div>'


# ---------------- tab 4: a reading of each hidden unit ----------------

def read_unit(model, h):
    """A guess at what a hidden unit means, from its strongest weights: {hi, lo, up, down, nick, guess}."""
    outs = [(o, model.hout[(o, h)]) for o in model.outs]
    main, main_w = strongest(outs, 1)[0]
    ins = sorted(((i, model.hin[(h, i)]) for i in model.ins), key=lambda kv: -kv[1])
    outs = sorted(outs, key=lambda kv: -kv[1])
    hi, lo, up, down = ins[:4], ins[-4:][::-1], outs[:3], outs[-3:][::-1]
    name_of = lambda i: describe(i)[1]
    themes = []
    for i, _ in hi[:3]:
        t = THEME[describe(i)[0]]
        if t not in themes:
            themes.append(t)
    lights = f'It lights up when "{name_of(hi[0][0])}" is high and "{name_of(lo[0][0])}" is low.'
    then = f'It then pulls toward "{out_words(up[0][0])[0]}" and away from "{out_words(down[0][0])[0]}".'
    return {"hi": hi, "lo": lo, "up": up, "down": down, "nick": f'{" and ".join(themes[:2])}, so: {"" if main_w >= 0 else "less "}{out_words(main)[0].lower()}',
            "lights": lights, "then": then, "guess": f"My guess. {lights} {then}"}


def hidden_panel(model, words):
    weight_of = {h: sum(abs(model.hout[(o, h)]) for o in model.outs) for h in model.hidden}
    top = max(weight_of.values()) or 1.0
    cards = ""
    name_of = lambda i: describe(i, words)[1]
    for h in sorted(model.hidden, key=lambda x: -weight_of[x]):
        u = read_unit(model, h)
        hi, lo, up, down, nick = u["hi"], u["lo"], u["up"], u["down"], u["nick"]
        share = weight_of[h] / top
        weak = '<span class="st prop">barely used yet</span>' if share < 0.4 else ""
        chip_row = lambda pairs, kind: '<div class="chips">' + "".join(
            chip(f"{html.escape(name_of(n) if kind == 'in' else out_words(n)[0])} {w:+.2f}",
                 in_pop(n, words) if kind == "in" else out_pop(n, pull(model, w, "When this switch is lit")),
                 "", f"rgba({'47,163,90' if w >= 0 else '208,74,58'},{0.25 + 0.75 * min(1.0, abs(w) / (model.ruler_in if kind == 'in' else model.ruler)):.2f})")
            for n, w in pairs) + "</div>"
        cards += (f'<div class="col2"><div class="top"><h4>{tip(f"{h}: {nick}", unit_pop(model, h))}</h4>{weak}</div>'
                  f'<div class="meter"><i style="width:{100 * share:.0f}%"></i></div>'
                  f'<span class="lab">Lights up when these are high</span>{chip_row(hi, "in")}'
                  f'<span class="lab">and when these are low</span>{chip_row(lo, "in")}'
                  f'<span class="lab">Lit, it pushes up</span>{chip_row(up, "out")}'
                  f'<span class="lab">and holds back</span>{chip_row(down, "out")}'
                  f'<p class="sub">{u["guess"]}</p></div>')
    mean = lambda vals: sum(abs(v) for v in vals) / max(1, len(vals))
    legend = chips([
        ("What a hidden unit is", "A small switch between the inputs and the choices. It adds up many inputs, each times a weight, and lights up when the sum is high. It lets the brain learn that two things TOGETHER matter, which one weight per input cannot say.", NET),
        ("The title is my guess", "Nobody tells a hidden unit what to mean. The title and the last sentence are a reading of its strongest weights, written by the page. Treat them as a hint, not a fact."),
        ("The bar: how much it matters", f"All its weights toward the choices, added up, against the busiest unit. Today the hidden weights are small: on average {mean(model.hout.values()):.2f} against {mean(model.direct.values()):.2f} for the direct weights, so most of the deciding is still done by the direct lines."),
        ("Green and red", "Green: a high value pushes up. Red: a high value pushes down. A stronger colour is a bigger weight.", UP),
    ])
    note = (f'<p class="sub">Today the hidden units carry little: their weights toward the choices average {mean(model.hout.values()):.2f}, against {mean(model.direct.values()):.2f} '
            f'for the direct lines. So read the titles below as weak guesses about a part of the brain that has barely started to learn.</p>')
    return legend + note + f'<div class="cols">{cards}</div>'


# ---------------- the whole section ----------------

CSS = """
.tabs > input { position:absolute; opacity:0; pointer-events:none; } .tabs > .panel { display:none; }
.tabs > label { display:inline-block; margin:0 6px 8px 0; padding:6px 12px; border-radius:16px; background:#2a313b; color:#e6e8eb; font-weight:700; font-size:14px; cursor:pointer; }
.tabs .tabs > label { font-size:13px; padding:4px 10px; font-weight:600; }
h4.fam { margin:14px 0 4px; font-size:15px; } .cnt { color:#aab2bc; font-weight:400; font-size:12px; margin-left:6px; }
.grp.fam { margin-top:2px; gap:2px 10px; font-size:13px; } .ex { color:#b9c2cc; } .tip:focus-within > .pop { display:block; } .net small { font-size:0.92em; }
.meter { height:6px; border-radius:3px; background:#2a313b; margin:4px 0 8px; } .meter i { display:block; height:6px; border-radius:3px; background:#d9822b; }
.net { position:relative; margin:0 0 10px; } .net svg { position:absolute; left:0; top:0; width:100%; pointer-events:none; }
.net path { fill:none; vector-effect:non-scaling-stroke; } .net .u { stroke:#2fa35a; } .net .d { stroke:#d04a3a; } .net .k { stroke-dasharray:6 4; }
.net .h { stroke:transparent; pointer-events:stroke; cursor:help; } .net text { display:none; fill:#fff; font-size:14px; font-weight:800; text-anchor:middle; paint-order:stroke; stroke:#000; stroke-width:5px; pointer-events:none; }
.net g:hover text { display:block; } .net g:hover .u, .net g:hover .d { stroke-opacity:1; } .net svg:has(g:hover) { z-index:1; }
.net .tip { z-index:2; position:absolute; height:24px; font-size:13px; line-height:1.1; gap:6px; box-sizing:border-box; } .net .tip > b { font-weight:600; } .net .tip > i { flex:none; width:13px; height:13px; border-radius:50%; }
.net .ni { right:calc(64% - 6px); max-width:calc(36% + 6px); text-align:right; } .net .no { left:calc(74% - 6px); max-width:calc(26% + 6px); } .net .nh { left:calc(60% - 6px); } .net .nh > b { position:absolute; white-space:nowrap; left:15px; font-size:11px; color:#d9dde3; background:#1c2128; border-radius:4px; padding:0 2px; }
.net:has(.n1 .tip:hover) svg, .net:has(.n1 .tip:focus) svg { opacity:0.06; }
.net .n1:has(.tip:hover) svg, .net .n1:has(.tip:focus) svg { opacity:1; } .n1:has(.tip:hover) path, .n1:has(.tip:focus) path { stroke-opacity:0.95; } .net .tip:hover > b, .net .tip:focus > b { color:#fff; text-decoration:underline; }
.net .tip:hover, .net .tip:focus { z-index:30; } .net .no > .pop { left:auto; right:0; } .net .ni > .pop { left:auto; right:0; } .net .pop { width:300px; line-height:1.4; }
.nhead { display:flex; gap:12px; align-items:baseline; justify-content:space-between; margin:26px 0 4px; border-top:2px solid #39414c; padding-top:10px; scroll-margin-top:6px; } .nhead h4 { margin:0; font-size:18px; } .nhead a { color:#8fbfe8; font-size:13px; white-space:nowrap; }
.cap { position:sticky; top:0; z-index:5; background:#1c2128; height:24px; font-size:13px; font-weight:700; } .cap span { position:absolute; } .cap span:nth-child(1) { right:64%; } .cap span:nth-child(2) { left:58%; } .cap span:nth-child(3) { left:74%; white-space:nowrap; }
.net-list a { font-size:13px; padding:4px 11px; } .net-list small { opacity:0.8; }
@media (max-width:1000px) { .net .tip { font-size:9.5px; gap:3px; line-height:1; letter-spacing:-0.1px; } .net .tip > i { width:11px; height:11px; } .net .ni { right:calc(64% - 5px); max-width:calc(36% + 5px); } .net .pop { font-size:15px; } .net .ni > .pop, .net .no > .pop, .net .nh > .pop { left:12px; right:12px; width:auto; } .cap { font-size:11px; } }
.col2 .top { display:flex; gap:8px; align-items:baseline; flex-wrap:wrap; } .col2 .lab { display:block; font-size:12px; color:#aab2bc; margin-top:6px; }
"""


def reward_band():
    """The reward's lines, with chips that jump to this brain's nodes."""
    model = load_model()
    known = set(model.ins) | set(model.outs) if model else set()
    plain = lambda n, k: out_words(n)[0] if k == "ch" else describe(n)[1]
    return reward.band_rows(known, plain)


def brain_section():
    """(html, css) for the page, or a short note when no saved brain is there."""
    model = load_model()
    if model is None:
        return "<p class=\"sub\">No saved brain found under tools/concept-learner/out.</p>", ""
    found = code_inputs()
    words = {n: w for n, w in found if w}
    arriving = [n for n, _ in found if n not in model.ins]
    new_choices = [c for c in code_choices() if c not in model.outs]
    choice_tabs, css_choices = tabs("bc", [(out_words(o)[0], choice_panel(model, o, words)) for o in model.outs])
    ruler = chips([
        ("A line's width is the weight", f"Every line is drawn with the same ruler on every tab: the biggest weight in this brain ({model.ruler:.2f}) gets the widest line. A weight is a multiplier: the input's value times the weight is added to the choice's score.", FACTS),
        ("Green pushes up, red pushes down", "Green: the higher the input, the more the brain wants that choice. Red: the higher the input, the less it wants it.", UP),
        ("Dashed: through a hidden unit", "Dashed lines pass through one of the hidden units, the small switches that react to several inputs together. Two reds in a row push up: the input holds the unit down, and the unit was holding the choice down.", NET),
        ("The highest score acts first", "Each choice gets a score: all inputs times their weights, added up. The choice with the highest score above zero acts first, through its script. A choice that cannot act right now is not even asked."),
    ])
    coin_note = chips([("Yellow coin: points", "What this input measures, or what this choice changes, earns or loses points. The tooltip lists them. " + reward.SCORE, ECON)]) if reward.REWARD["terms"] else ""
    whole = (ruler + coin_note + f'<p class="sub">Every input is one node: {len(model.direct) + len(model.hin):,} lines leave them. Point at one to light only its lines, or at a line to see its number.</p>'
             + big_picture(model, words))
    new_note = ""
    if new_choices:
        new_note = '<p class="sub">Choices the scripts now offer that this saved brain has not met yet: ' + ", ".join(f"<b>{out_words(c)[0]}</b>" for c in new_choices) + ".</p>"
    panels = [
        (f"What it reads ({len(model.ins) + len(arriving)})", inputs_panel(model, arriving, words)),
        ("The weights, all at once", whole),
        ("The weights, one choice at a time", ruler + new_note + choice_tabs),
        (f"The {len(model.hidden)} hidden units, read", hidden_panel(model, words)),
    ]
    body, css_tabs = tabs("bt", panels)
    total = len(model.direct) + len(model.hin) + len(model.hout)
    head = (f'<p class="sub">The saved brain: <b>{len(model.ins)} inputs</b>, <b>{len(model.hidden)} hidden units</b>, <b>{len(model.outs)} choices</b>, '
            f'{total:,} weights. Snapshot: {model.path.name}, after round {model.round}. ' + (f'{len(arriving)} more inputs are measured by the scripts and waiting for the next training.' if arriving else 'Every input the scripts measure has its weights.') + '</p>')
    return head + f'<div class="wide">{body}</div>', CSS + reward.CSS + css_tabs + css_choices
