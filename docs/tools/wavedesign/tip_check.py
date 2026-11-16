#!/usr/bin/env python3
"""Open chosen tooltips on the wave designer at computer and phone width and check each one is inside the screen and on
top of everything (the element found at nine points across the box is the box itself; the box ignores the mouse
on a computer, so the check turns that off while it measures). Writes one screenshot per
target and width.

Usage: tip_check.py <page.html> <empty scratch folder>
"""
import os
import re
import subprocess
import sys

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TARGETS = [
    ("last enemy card", "#tray .card:last-child"),
    ("last boss card", "#btray .card:last-child"),
    ("card beside the grid", "#tray .card:nth-child(3)"),
    ("last defence", "#defs .def:last-child"),
    ("chip in the last night", ".grid .chip .ci", "last"),
    ("chip in the first night", ".grid .cell .chip .ci"),
]
page, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
html = open(page).read()


def probe(index):
    return """<script>
addEventListener('load', function () { setTimeout(function () {
  var T = %s, res = [];
  T.forEach(function (x, i) {
    var all = document.querySelectorAll(x[1]), el = x[2] === 'last' ? all[all.length - 1] : all[0];
    if (!el) { res.push(x[0] + ': not found'); return; }
    el.scrollIntoView({block: 'center'}); showTip(el);
    tipbox.style.pointerEvents = 'auto';
    var b = tipbox.getBoundingClientRect(), W = document.documentElement.clientWidth, H = window.innerHeight, bad = [];
    if (!tipbox.classList.contains('on')) bad.push('not open');
    if (b.left < 0 || b.top < 0 || b.right > W || b.bottom > H) bad.push('off screen');
    [0.1, 0.5, 0.9].forEach(function (fx) { [0.1, 0.5, 0.9].forEach(function (fy) {
      var e = document.elementFromPoint(b.left + b.width * fx, b.top + b.height * fy);
      if (!e || !tipbox.contains(e)) bad.push('hidden at ' + fx + ',' + fy + ' by ' + (e ? e.className || e.tagName : 'nothing'));
    }); });
    tipbox.style.pointerEvents = '';
    res.push(x[0] + ': ' + (bad.length ? bad.join('; ') : 'ok'));
  });
  var L = document.querySelectorAll(T[%d][1]), el = T[%d][2] === 'last' ? L[L.length - 1] : L[0]; el.scrollIntoView({block: 'center'}); showTip(el);
  var t = res.join(' | ');
  document.body.setAttribute('data-result', t);
  if (parent !== window) parent.postMessage(t, '*');
}, 300); });
</script>""" % ([list(t) for t in TARGETS], index, index)


for i, target_row in enumerate(TARGETS):
    test = f"{out}/tip-{i}.html"
    open(test, "w").write(html.replace("</body>", probe(i) + "</body>"))
    for kind, fw, fh in (("phone", 390, 844), ("wide", 1280, 900)):
        frame = f"{out}/tip-{i}-{kind}-frame.html"
        open(frame, "w").write(f'<!doctype html><body style="margin:0"><iframe src="tip-{i}.html" width="{fw}" height="{fh}" style="border:0"></iframe>'
                               '<script>addEventListener("message",function(e){document.body.setAttribute("data-result",e.data)})</script></body>')
        target, size = frame, f"{fw + 10},{fh}"
        base = [CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files", f"--window-size={size}"]
        subprocess.run(base + ["--virtual-time-budget=3000", f"--screenshot={out}/tip-{i}-{kind}.png", "file://" + target], capture_output=True)
        if i == 0:
            dump = subprocess.run(base + ["--virtual-time-budget=3000", "--dump-dom", "file://" + target], capture_output=True, text=True).stdout
            for line in re.findall(r'data-result="([^"]*)"', dump):
                print(kind, "\n  " + line.replace(" | ", "\n  "))
