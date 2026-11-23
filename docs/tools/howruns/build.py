#!/usr/bin/env python3
"""Build docs/how-the-game-runs.html, Yassine's learning notebook (rebuilt 14 Nov 2026 after the scratch builders were lost).

Usage: build.py [<output html>] [--artifact <artifact copy html>]
base.html is the page as it stood on 14 Nov evening, every lesson up to the engine split, frozen as HTML: edit it directly for
those. Each later lesson is a module here with a lesson() function and a CSS string; LESSONS lists them in page order, and they go
in before the closing "When it gets slow, look in this order" section. The default output is docs/how-the-game-runs.html.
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


def build():
    s = (HERE / "base.html").read_text()
    assert ANCHOR in s, "the base page lost its closing section"
    css = "".join(m.CSS for m in LESSONS)
    s = s.replace("</style>", css + "</style>", 1)
    s = s.replace(ANCHOR, "".join(m.lesson() for m in LESSONS) + "\n" + ANCHOR, 1)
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
