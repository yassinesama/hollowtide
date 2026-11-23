#!/usr/bin/env python3
"""Build docs/how-the-game-runs.html, Yassine's learning notebook (rebuilt 14 Nov 2026 after the scratch builders were lost).

Usage: build.py [<output html>] [--artifact <artifact copy html>]
base.html is the page as it stood on 14 Nov evening, every lesson up to the engine split, frozen as HTML: edit it directly for
those. Each later lesson is a module here with a lesson() function and a CSS string; LESSONS lists them in page order, and they go
in before the closing "When it gets slow, look in this order" section. Then every <h2> becomes a chapter that folds; PARTS groups them. The default output is docs/how-the-game-runs.html.
"""
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import lesson_findsmash  # noqa: E402
import lesson_frames  # noqa: E402
import lesson_bot  # noqa: E402

LESSONS = [lesson_findsmash, lesson_frames, lesson_bot]
ANCHOR = "<h2>When it gets slow, look in this order</h2>"

# The chapters in page order, grouped: part name -> the titles as they stand in their <h2>. A chapter missing here stops the build.
PARTS = [
    ("How one second runs", ["The idea in three boxes", "A click, all the way to the screen", "100 ms, to scale", "Inside one tick, in order", "Inside one frame, in order"]),
    ("What it costs", ["Frame time against the budget", "Draw calls in one frame", "The rules side", "Memory, launches, the rest"]),
    ("Words and ideas", ["Words", "Three ideas, drawn", "Why not DOTS? The rules and Unity", "The choices we made", "Ideas you already know from data engineering"]),
    ("Stories of a bug", ["Why the same code gave two different games, and how we fixed it", "Why his winter game got slow, and how we found it", "Why the picture got slow, and how we fixed it"]),
    ("The bot", ["How we teach a bot to play the game"]),
    ("When it is slow", ["When it gets slow, look in this order"]),
]
TAIL = "<details><summary>Sources"
CHAP_CSS = """
.part { font-size:13px; font-weight:800; color:#aab2bc; text-transform:uppercase; margin:26px 0 6px; }
.chap { background:none; padding:0; margin:8px 0; } .chap > summary { background:#1c2128; border-left:5px solid #4b8fc9; border-radius:10px; padding:10px 14px; scroll-margin-top:8px; }
.chap > summary h2 { display:inline; margin:0; font-size:19px; } .chap[open] > summary { border-color:#2fa35a; margin-bottom:10px; } .chap > .in { padding-bottom:18px; } .chap:not([open]) .pop { left:0 !important; }
.toc { background:#1c2128; border-radius:10px; padding:10px 14px; margin:14px 0; } .toc .row { display:grid; grid-template-columns:170px 1fr; gap:4px 12px; margin:8px 0; }
.toc .row b { color:#aab2bc; font-size:14px; } .toc a { display:inline-block; color:#e6e8eb; background:#2a313b; border-radius:999px; padding:3px 11px; margin:0 6px 6px 0; font-size:14px; text-decoration:none; }
.toc a:hover { background:#4b8fc9; } .toc button { background:#4b8fc9; color:#fff; border:0; border-radius:8px; padding:6px 14px; margin-right:8px; font:inherit; font-size:14px; font-weight:700; cursor:pointer; }
.toc .hint { color:#aab2bc; font-size:14px; }
@media (max-width:700px) { .toc .row { grid-template-columns:1fr; } }
"""
CHAP_JS = """
(function () {
  function all(on) { document.querySelectorAll('.chap').forEach(function (d) { d.open = on; }); }
  document.getElementById('open-all').addEventListener('click', function () { all(true); });
  document.getElementById('close-all').addEventListener('click', function () { all(false); });
  function show(id) { var d = id && document.getElementById(id), c = d && d.closest('.chap'); if (c) { c.open = true; d.scrollIntoView(); } }
  document.addEventListener('click', function (e) { var a = e.target.closest && e.target.closest('.toc a'); if (a) setTimeout(show, 0, a.hash.slice(1)); });
  addEventListener('hashchange', function () { show(location.hash.slice(1)); });
  show(location.hash.slice(1));
})();
"""


def fold(s):
    """Every <h2> of the page becomes a chapter that folds (the first one open), under a list of chapters grouped by part."""
    start, end = s.index("<h2"), s.index(TAIL)
    pieces = [p for p in re.split(r"(?=<h2[ >])", s[start:end]) if p]
    chapters = []
    for p in pieces:
        m = re.match(r'<h2(?: id="([^"]+)")?>(.*?)</h2>(.*)', p, re.S)
        title = m.group(2)
        chapters.append((title, m.group(1) or re.sub(r"[^a-z0-9]+", "-", title.lower()).strip("-"), m.group(3).strip()))
    listed = [t for _, titles in PARTS for t in titles]
    assert [c[0] for c in chapters] == listed, ("PARTS does not match the page's chapters", [c[0] for c in chapters])
    by_title, toc, body = {c[0]: c for c in chapters}, "", ""
    for part, titles in PARTS:
        toc += f'<div class="row"><b>{part}</b><span>' + "".join(f'<a href="#{by_title[t][1]}">{t}</a>' for t in titles) + "</span></div>"
        body += f'<div class="part">{part}</div>'
        for t in titles:
            _, cid, inner = by_title[t]
            body += f'<details class="chap" id="{cid}"{" open" if t == listed[0] else ""}><summary><h2>{t}</h2></summary><div class="in">{inner}</div></details>\n'
    top = ('<nav class="toc"><button type="button" id="open-all">Open all</button><button type="button" id="close-all">Close all</button>'
           f'<span class="hint">Searching for a word? Press Open all first.</span>{toc}</nav>')
    s = s[:start] + top + body + s[end:]
    return s.replace("</style>", CHAP_CSS + "</style>", 1).replace("</body>", f"<script>{CHAP_JS}</script></body>", 1)


def build():
    s = (HERE / "base.html").read_text()
    assert ANCHOR in s, "the base page lost its closing section"
    css = "".join(m.CSS for m in LESSONS)
    s = s.replace("</style>", css + "</style>", 1)
    s = s.replace(ANCHOR, "".join(m.lesson() for m in LESSONS) + "\n" + ANCHOR, 1)
    s = fold(s)
    for bad in ("—", "–"):
        assert bad not in s, bad
    return s


def artifact(s):
    title = re.search(r"<title>(.*?)</title>", s, re.S)
    s = re.sub(r"<!doctype[^>]*>|</?html[^>]*>|</?body[^>]*>|</?head>|<meta charset[^>]*>|<meta name=\"viewport\"[^>]*>|<title>.*?</title>", "", s, flags=re.S | re.I)
    return f"<title>{title.group(1) if title else 'How the game runs'}</title>\n" + s.strip() + "\n"


def main():
    args = sys.argv[1:]
    art = None
    if "--artifact" in args:
        i = args.index("--artifact")
        art = pathlib.Path(args[i + 1])
        del args[i:i + 2]
    out = pathlib.Path(args[0]) if args else HERE.parents[1] / "how-the-game-runs.html"
    s = build()
    out.write_text(s)
    print("wrote", out, len(s) // 1024, "KB")
    if art:
        art.write_text(artifact(s))
        print("wrote", art)


if __name__ == "__main__":
    main()
