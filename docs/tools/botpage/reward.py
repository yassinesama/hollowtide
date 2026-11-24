"""The reward on the bot page, read from tools/concept-learner/reward.json: the coin and the lines on the brain's nodes, and the
reward band with one line per term. The learner's code reads its points from the same file. No points are typed here.
"""
import html
import json
import pathlib
import re

from kit import BUILDINGS, DOWN, ECON, FACTS, SCRIPT, UP, tip

ROOT = pathlib.Path(__file__).resolve().parents[3]
FILE = ROOT / "tools/concept-learner/reward.json"


def load():
    d = json.loads(FILE.read_text()) if FILE.exists() else {"terms": [], "version": ""}
    for t in d["terms"]:     # the rule's words hold {names}; their values stand beside it ("numbers", and the cap "most"). A missing one stops the build.
        values = {**t["numbers"], "most": t["most"]}
        t["rule"] = t["points"]          # the rule with its {names} left in, for the examples
        t["points"], t["plain"] = t["points"].format(**values), t["plain"].format(**values)
    return d


REWARD = load()


def node_id(name, kind):
    return f"{kind}-" + re.sub(r"[^A-Za-z0-9]+", "-", name)


def size(t):
    """How big a term is, to put the biggest first: its cap, else what one time costs, else nothing."""
    return t["most"] if t["most"] is not None else t["numbers"].get("each", 0)


def terms_of(name, side):
    """The terms attached to an input (side "inputs") or to a choice (side "choices"), the biggest first. The two can share a name."""
    return sorted((t for t in REWARD["terms"] if name in t[side]), key=lambda t: -size(t))


def coin(name, side):
    return '<em class="coin"></em>' if terms_of(name, side) else ""


SCORE = ("After each game the bot gets a score. These are the points that make up that score: the reward, in reinforcement learning words. "
         "Training keeps the brains that score highest, so the bot drifts toward what earns points and away from what loses them.")


def example(t):
    """One small case with its points, worked out from the term's own numbers (or the file's own words when it has some)."""
    if t.get("example"):
        return t["example"]
    n, most, sign = t["numbers"], t["most"], "+" if t["sign"] == "earns" else "-"
    pts = lambda v: f"{sign}{v:g}"
    unit = lambda key, rule: (re.search(r"\{%s\} (?:per |for each )?(\w+)" % key, rule) or [None, ""])[1]
    if "each" in n:
        return f"2 {unit('each', t['rule'])}s: {pts(2 * n['each'])}"
    if "per" in n:
        k = 10 if most is None else min(10, most)
        return f"{k * n['per']:g} {unit('per', t['rule'])}: {pts(k)}"
    if "perKill" in n:
        return f"10 kills: {pts(10 * n['perKill'])}"
    if "perSecond" in n:
        secs = 100 if most is None or 100 * n["perSecond"] <= most else most / n["perSecond"] / 2
        return f"{secs:g} seconds: {pts(secs * n['perSecond'])}"
    if "half" in n:
        return f"{n['half']:g} {'damage per item shot' if 'per ammo' in t['rule'] else 'damage'}: {pts(most / 2)}"
    if "oneIn" in n:
        price = sum(BUILDINGS["arrow_tower"]["cost"].values())
        return f"an arrow tower of {price}: {pts(price / n['oneIn'])}"
    if "nightSeconds" in n:
        return f"won in {n['nightSeconds'] / 2:g} seconds: {pts(most / 2)}"
    if "share of tower time" in t["rule"]:
        return f"towers empty half the time: {pts(most / 2)}"
    if "life at dawn" in t["rule"]:
        return f"half his life left at dawn: {pts(most / 2)}"
    if "wall pieces in stone" in t["rule"]:
        return f"all walls in plain wood: {pts(most * n['woodCounts'])}, all in stone: {pts(most)}"
    if "stone share" in t["rule"]:
        return f"half of them do not burn, the night fully covered: {pts(most / 2)}"
    if "share" in t["rule"]:
        return f"half of it covered: {pts(most / 2)}"
    if "percent of life" in t["rule"]:
        return f"half its life left: {pts(most / 2)}"
    return f"yes: {pts(most)}"


def short(t):
    """The file's plain sentence without its points (they have a column of their own)."""
    out = re.sub(r"^(Earns|Costs)( up to)? [\d.]+ points? (a day |a night )?", "", t["plain"])
    out = re.sub(r"^(Earns|Costs) a point ", "", re.sub(r", up to [\d.]+(?=\.?$)", "", out))
    out = re.sub(r"^Costs ", "Loses ", out).rstrip(".")
    return html.escape(out[0].upper() + out[1:])


def at_most(t):
    mark = "+" if t["sign"] == "earns" else "-"
    if t["most"] is not None:
        return f'{mark}{t["most"]}'
    return f'{mark}{t["numbers"]["each"]} each' if "each" in t["numbers"] else "no limit"


def lines_of(name, side):
    """The tooltip's reward table: what earns or loses points, how many at most, a small example."""
    terms = terms_of(name, side)
    rows = "".join(f'<span>{short(t)}</span><b style="color:{"#5cc98a" if t["sign"] == "earns" else "#f0806f"}">{at_most(t)}</b><span class="ex">{html.escape(example(t))}</span>' for t in terms)
    return f'<span class="rt"><i>What earns or loses points</i><i>at most</i><i>for example</i>{rows}</span>' if rows else ""


def band_rows(known, plain):
    """One line per term: what it is worth at most, its name, and its inputs and choices as chips that jump to the drawing.
    known: every name the drawing has; plain: name and kind ("in" or "ch") to plain words."""
    def links(names, kind, colour):
        return "".join(f'<a class="jn" href="#{node_id(n, kind)}" style="border-color:{colour}">{html.escape(plain(n, kind))}</a>' if n in known
                       else f'<span class="jn" style="border-color:#5b6470">{html.escape(plain(n, kind))}</span>' for n in names)
    out = f'<p class="sub" style="margin:4px 0 8px">{SCORE}</p>'
    for sign, title, colour in (("earns", "What earns points", UP), ("costs", "What loses points", DOWN)):
        terms = [t for t in REWARD["terms"] if t["sign"] == sign]
        terms.sort(key=lambda t: -size(t))
        out += f'<h4 class="fam">{title} <span class="cnt">{len(terms)} terms, the biggest first, those with no cap last</span></h4>'
        for t in terms:
            pop = f'{short(t)}. For example, {html.escape(example(t))}. The exact rule: {html.escape(t["points"])}. When: {html.escape(t["when"])}.' + (f' {html.escape(t["note"])}' if t.get("note") else "")
            off = ""
            if t.get("inDrill") is False:
                off = "<small class=nodrill>not in hero drill</small>"
                pop += " Not counted in the hero drill."
            chips = links(t["inputs"], "in", FACTS) + links(t["choices"], "ch", SCRIPT)
            name = t["name"][0].upper() + t["name"][1:]
            out += (f'<div class="term"><b class="most" style="color:{colour}">{at_most(t)}</b>{tip(f"<b>{html.escape(name)}{off}</b>", pop)}'
                    f'<span class="jns">{chips or "<small>nothing the brain reads or chooses is tied to it</small>"}</span></div>')
    return out


CSS = f"""
.coin {{ flex:none; display:inline-block; width:11px; height:11px; border-radius:50%; background:{ECON}; border:2px solid #8a7410; box-sizing:border-box; }}
.rw {{ display:block; margin-top:5px; }} .pn {{ display:block; font-size:15px; }} .rt {{ display:grid; grid-template-columns:auto auto auto; gap:3px 16px; margin-top:8px; border-top:1px solid #4a525d; padding-top:6px; }} .rt i {{ font-style:normal; color:#8b939d; font-size:12px; }} .rt b {{ white-space:nowrap; }} .term {{ display:grid; grid-template-columns:78px 190px 1fr; gap:4px 12px; align-items:start; border-top:1px solid #2d343d; padding:7px 0; }}
.term .most {{ font-size:18px; white-space:nowrap; }} .nodrill {{ display:block; font-weight:400; color:#aab2bc; font-size:12px; }} .jns {{ display:flex; flex-wrap:wrap; gap:4px; min-width:0; }} .jns small {{ color:#aab2bc; }}
.jn {{ font-size:12px; color:#e6e8eb; background:#14171c; border-left:4px solid; border-radius:6px; padding:2px 7px; text-decoration:none; }} a.jn:hover {{ background:#39414c; }}
.net .tip:target > b {{ background:{ECON}; color:#14171c; border-radius:3px; padding:1px 4px; }} .net .tip {{ scroll-margin-top:45vh; }} .net .pop {{ max-height:60vh; overflow-y:auto; top:100%; box-sizing:border-box; }} 
.tabs .pop {{ font-size:13px; }} .tip > .pop {{ max-height:70vh; overflow-y:auto; box-sizing:border-box; }}
@media (min-width:1001px) {{ .net .pop {{ width:max-content; max-width:min(640px, 52vw); }} .net .ni > .pop {{ right:-220px; }} .net .nh > .pop {{ left:-260px; }}
  .tabs .tip.up > .pop, .net .tip.up > .pop {{ top:auto; bottom:100%; }}
  .tabs .chips > .tip > .pop {{ width:max-content; max-width:min(640px, 100%); }} .col2 h4 .tip > .pop {{ width:max-content; max-width:min(540px, 42vw); }} }}
@media (max-width:1000px) {{ .term {{ grid-template-columns:78px 1fr; }} .jns {{ grid-column:1 / -1; }} .net .pop {{ top:auto; }} .coin {{ width:9px; height:9px; }} }}
"""

# a chip of the band opens the drawing's tab before jumping into it; a tooltip that would leave the bottom of the window opens upward
JS = """<script>
(function () {
  function show(h) { var n = h && document.getElementById(h.slice(1)); if (!n || !n.closest('.net')) return; document.getElementById('bt1').checked = true; n.scrollIntoView({ block: 'center' }); }
  document.addEventListener('click', function (e) { var a = e.target.closest && e.target.closest('a.jn'); if (a) setTimeout(show, 0, a.hash); });
  function fit(e) {
    var t = e.target.closest && e.target.closest('.tabs .tip'), p = t && t.querySelector(':scope > .pop'); if (!p || innerWidth <= 1000) return;
    t.classList.remove('up'); var r = p.getBoundingClientRect(); if (r.bottom > innerHeight - 4 && t.getBoundingClientRect().top > r.height) t.classList.add('up');
  }
  document.addEventListener('mouseover', fit); document.addEventListener('focusin', fit);
  addEventListener('load', function () { show(location.hash); });
})();
</script>"""
