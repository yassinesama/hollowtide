"""Small shared pieces of the bot page: the colours and the hover chips, used by build.py and brain.py, and the
buildings' rows, read here once for every tool of the page."""
import json
import pathlib

BUILDINGS = json.loads((pathlib.Path(__file__).resolve().parents[3] / "content/buildings.json").read_text())

# One colour per kind of step, used in the drawings, the chips and the bands.
YOU, WAVE, ECON, TRAIN, TEST, VERD, DONE, STOP = "#c9ced6", "#2fa35a", "#d9c23a", "#d04a8a", "#4b8fc9", "#d9822b", "#2fb59a", "#d04a3a"
FACTS, NET, SCRIPT = "#4b8fc9", "#d9822b", "#8e6bd1"
UP, DOWN = "#2fa35a", "#d04a3a"   # a weight that pushes a choice up, or down
DARK_ON = {YOU, ECON, VERD}       # colours that need dark text on them


def tip(shown, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{shown}<span class="pop">{pop}</span></span>'


def chip(label, pop, cls="", colour=None):
    sw = f'<i class="sw" style="background:{colour}"></i>' if colour else ""
    return tip(f'<b class="chip">{sw}{label}</b>', pop, cls)


def chips(items):
    """items: (label, tooltip) or (label, tooltip, colour). A chip's tooltip opens under the whole row of chips, so it never leaves the screen."""
    return '<div class="chips">' + "".join(chip(it[0], it[1], "", it[2] if len(it) > 2 else None) for it in items) + "</div>"


def tabs(prefix, items):
    """Tabs with no script: items are (label, html). Returns (html, css); the css shows the panel of the ticked radio button."""
    heads, panels, css = "", "", ""
    for i, (label, body) in enumerate(items):
        tid = f"{prefix}{i}"
        heads += f'<input type="radio" name="{prefix}" id="{tid}"{" checked" if i == 0 else ""}><label for="{tid}">{label}</label>'
        panels += f'<div class="panel {tid}">{body}</div>'
        css += f'#{tid}:checked ~ .{tid} {{ display:block; }} #{tid}:checked + label {{ background:{FACTS}; color:#fff; }}\n'
    return f'<div class="tabs">{heads}{panels}</div>', css
