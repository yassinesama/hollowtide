#!/usr/bin/env python3
"""Pictures of the brain section with each of its tabs open, to look at before handing the page over (a page with tabs shows only
its first tab to the usual page test).

Usage: shots.py <empty scratch folder> [width, default 1280]
Writes brain-tab-<n>.png per tab and prints, per tab, the page width against what it needs and the tooltips that leave the screen.
"""
import pathlib
import re
import subprocess
import sys

import build
from brain import brain_section

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
PROBE = """<script>addEventListener('load', function () {
  var w = document.documentElement.clientWidth, off = [], seen = 0;
  document.querySelectorAll('.pop').forEach(function (p) {
    if (!p.parentElement.getClientRects().length) return;
    seen++; p.style.display = 'block';
    var r = p.getBoundingClientRect();
    if (r.left < 0 || r.right > w) off.push(p.textContent.slice(0, 24).replace(/["<>]/g, ''));
    p.style.display = '';
  });
  document.body.setAttribute('data-result', 'width ' + w + ', needs ' + document.documentElement.scrollWidth + ', tooltips off screen ' + off.length + ' of ' + seen + ' ' + off.slice(0, 8).join(' | '));
});</script>"""


def main():
    out = pathlib.Path(sys.argv[1]).resolve()
    width = sys.argv[2] if len(sys.argv) > 2 else "1280"
    out.mkdir(parents=True, exist_ok=True)
    body, css = brain_section()
    base_css = build.TEMPLATE.read_text().split("<style>")[1].split("</style>")[0] + build.CSS_EXTRA + css
    tabs = len(re.findall(r'name="bt" id="bt\d+"', body))
    others = re.findall(r'name="bc" id="(bc\d+)"', body)
    shots = [(n, None) for n in range(tabs)] + [(2, others[-3])]    # and one choice besides the first
    for n, choice in shots:
        page = body.replace('name="bt" id="bt0" checked', 'name="bt" id="bt0"').replace(f'name="bt" id="bt{n}"', f'name="bt" id="bt{n}" checked')
        if choice:
            page = page.replace('id="bc0" checked', 'id="bc0"').replace(f'id="{choice}"', f'id="{choice}" checked', 1)
        stem = f"brain-tab-{n}" + (f"-{choice}" if choice else "")
        f = out / f"{stem}.html"
        f.write_text(f'<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><style>{base_css}</style></head><body><main>{page}</main>{PROBE}</body></html>')
        cmd = [CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files", f"--window-size={width},{8600 if n == 1 else 2400}"]
        subprocess.run(cmd + [f"--screenshot={out}/{stem}.png", f"file://{f}"], capture_output=True)
        dump = subprocess.run(cmd + ["--virtual-time-budget=2000", "--dump-dom", f"file://{f}"], capture_output=True, text=True).stdout
        print(f"tab {n}{choice and chr(32) + choice or chr(32)}", re.findall(r'data-result="([^"]*)"', dump))


if __name__ == "__main__":
    main()
