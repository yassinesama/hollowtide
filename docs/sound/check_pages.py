#!/usr/bin/env python3
"""Run the layout test and the audio test on every choice page, one after the other.

Usage: check_pages.py <empty scratch folder> [page.html ...]
Shots land in <folder>/<page name>/page-wide.png and page-phone.png.
"""
import pathlib
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
LAYOUT = pathlib.Path.home() / ".claude/skills/visual-review-page/page_test.py"
out = pathlib.Path(sys.argv[1])
names = sys.argv[2:] or ["axe.html", "pick.html", "arrow.html", "enemy-death.html", "dawn-dusk.html", "towers.html"]
for name in names:
    page = HERE / name   # a full path stays itself, a bare name is read next to this file
    folder = out / page.stem   # by name only: a full path here would put the shots next to the page instead
    folder.mkdir(parents=True, exist_ok=True)
    print("==", name, flush=True)
    subprocess.run([sys.executable, str(LAYOUT), str(page), str(folder)])
    subprocess.run([sys.executable, str(HERE / "audio_test.py"), str(page), str(folder)])
