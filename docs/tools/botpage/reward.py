"""The reward on the bot page, read from tools/concept-learner/reward.json: the coin and the lines on the brain's nodes, and the
reward band with one line per term. No points are typed here.
"""
import html
import json
import pathlib
import re

from kit import DOWN, ECON, FACTS, SCRIPT, UP, tip

ROOT = pathlib.Path(__file__).resolve().parents[3]
FILE = ROOT / "tools/concept-learner/reward.json"
CODE = ROOT / "tools/concept-learner/Program.cs"


def load():
    d = json.loads(FILE.read_text()) if FILE.exists() else {"terms": [], "version": ""}
    for t in d["terms"]:     # the rule's words hold {names}; their values stand beside it ("numbers", and the cap "most"). A missing one stops the build.
        t["points"] = t["points"].format(**{**t.get("numbers", {}), "most": t["most"]})
    return d


REWARD = load()


def stale():
    """True when the file speaks of another reward than the code's."""
    m = re.search(r'RewardVersion\s*=\s*"([^"]*)"', CODE.read_text())
    return bool(m) and m.group(1) != REWARD["version"]


def node_id(name, kind):
    return f"{kind}-" + re.sub(r"[^A-Za-z0-9]+", "-", name)


def terms_of(name):
    return [t for t in REWARD["terms"] if name in t["inputs"] or name in t["choices"]]


def coin(name):
    return '<em class="coin"></em>' if terms_of(name) else ""


def lines_of(name):
    """The tooltip's lines: one per reward term attached to this input or choice."""
    rows = "".join(f'<span class="rw"><b style="color:{UP if t["sign"] == "earns" else DOWN}">{"pays" if t["sign"] == "earns" else "charges"}</b> '
                   f'{html.escape(t["name"])}: {html.escape(t["points"])}</span>' for t in terms_of(name))
    return f'<span class="rw"><b>The reward attached to this:</b></span>{rows}' if rows else ""


def band_rows(known, plain):
    """One line per term: what it is worth at most, its name, and its inputs and choices as chips that jump to the drawing.
    known: every name the drawing has; plain: name to plain words."""
    def links(names, kind, colour):
        return "".join(f'<a class="jn" href="#{node_id(n, kind)}" style="border-color:{colour}">{html.escape(plain(n))}</a>' if n in known
                       else f'<span class="jn" style="border-color:#5b6470">{html.escape(plain(n))}</span>' for n in names)
    out = ""
    for sign, title, colour, mark in (("earns", "It pays for", UP, "+"), ("costs", "It charges for", DOWN, "-")):
        terms = [t for t in REWARD["terms"] if t["sign"] == sign]
        terms.sort(key=lambda t: -(t["most"] if t["most"] is not None else 0))
        out += f'<h4 class="fam">{title} <span class="cnt">{len(terms)} terms, the biggest first, those with no cap last</span></h4>'
        for t in terms:
            most = f'{mark}{t["most"]}' if t["most"] is not None else f"{mark} no cap"
            pop = f'{html.escape(t["what"])} Points: {html.escape(t["points"])}. When: {html.escape(t["when"])}.' + (f' {html.escape(t["note"])}' if t.get("note") else "")
            chips = links(t["inputs"], "in", FACTS) + links(t["choices"], "ch", SCRIPT)
            name = t["name"][0].upper() + t["name"][1:]
            out += (f'<div class="term"><b class="most" style="color:{colour}">{most}</b>{tip(f"<b>{html.escape(name)}</b>", pop)}'
                    f'<span class="jns">{chips or "<small>nothing the brain reads or chooses is tied to it</small>"}</span></div>')
    return out


CSS = f"""
.coin {{ flex:none; display:inline-block; width:11px; height:11px; border-radius:50%; background:{ECON}; border:2px solid #8a7410; box-sizing:border-box; }}
.rw {{ display:block; margin-top:5px; }} .term {{ display:grid; grid-template-columns:78px 190px 1fr; gap:4px 12px; align-items:start; border-top:1px solid #2d343d; padding:7px 0; }}
.term .most {{ font-size:18px; white-space:nowrap; }} .jns {{ display:flex; flex-wrap:wrap; gap:4px; min-width:0; }} .jns small {{ color:#aab2bc; }}
.jn {{ font-size:12px; color:#e6e8eb; background:#14171c; border-left:4px solid; border-radius:6px; padding:2px 7px; text-decoration:none; }} a.jn:hover {{ background:#39414c; }}
.net .tip:target > b {{ background:{ECON}; color:#14171c; border-radius:3px; padding:1px 4px; }} .net .tip {{ scroll-margin-top:45vh; }} .net .pop {{ max-height:60vh; overflow-y:auto; top:100%; box-sizing:border-box; }} .chip + .pop, .tip > .pop {{ max-height:70vh; overflow-y:auto; }}
@media (max-width:1000px) {{ .term {{ grid-template-columns:78px 1fr; }} .jns {{ grid-column:1 / -1; }} .net .pop {{ top:auto; }} .coin {{ width:9px; height:9px; }} }}
"""

# a chip of the band opens the drawing's tab before jumping into it
JS = """<script>
(function () {
  function show(h) { var n = h && document.getElementById(h.slice(1)); if (!n || !n.closest('.net')) return; document.getElementById('bt1').checked = true; n.scrollIntoView({ block: 'center' }); }
  document.addEventListener('click', function (e) { var a = e.target.closest && e.target.closest('a.jn'); if (a) setTimeout(show, 0, a.hash); });
  addEventListener('load', function () { show(location.hash); });
})();
</script>"""
