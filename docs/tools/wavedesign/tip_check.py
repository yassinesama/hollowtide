#!/usr/bin/env python3
"""Check the wave designer's tooltips and pinned sheets at computer and phone width, in headless Chrome.

Usage: tip_check.py <page.html> <empty scratch folder>

1. Six tooltips (last enemy card, last boss card, a card beside the grid, last defence, a chip in the first and the
   last night): each must be inside the screen and on top of everything (the element found at nine points across the
   box is the box itself).
2. Hover: the tooltip stays open when the mouse moves from the card onto it and while it is over it, and closes a moment
   after the mouse leaves it.
3. Sheet: a double click on a card, on a chip and on a defence pins a sheet in the middle, inside the screen and on
   top; a picture inside opens that defence's sheet with a back arrow; back returns; Escape, x and a click outside close.
4. A long press (touch held half a second) opens the sheet; a mouse drag of a card into a night, and into a day, adds it and opens no sheet.
Writes screenshots: tip-<n>-<width>.png for each tooltip, sheet-<width>.png for an open sheet after one step.
"""
import json
import os
import re
import subprocess
import sys

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TARGETS = [
    ("last enemy card", "#tray .card:last-child", "first"),
    ("last boss card", "#btray .card:last-child", "first"),
    ("card beside the grid", "#tray .card:nth-child(3)", "first"),
    ("last defence", "#defs .def:last-child", "first"),
    ("chip in the first night", ".grid .chip .ci", "first"),
    ("chip in the last night", ".grid .chip .ci", "last"),
]
page, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
html = open(page).read()

PROBE = r"""<script>
var SHOW = %(show)s;
function pick(sel, which) { var a = document.querySelectorAll(sel); return which === 'last' ? a[a.length - 1] : a[0]; }
function sleep(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }
function onTop(box) {
  var b = box.getBoundingClientRect(), W = document.documentElement.clientWidth, H = window.innerHeight, bad = [];
  if (b.width === 0) return 'not open';
  if (b.left < 0 || b.top < 0 || b.right > W || b.bottom > H) bad.push('off screen');
  [0.1, 0.5, 0.9].forEach(function (fx) { [0.1, 0.5, 0.9].forEach(function (fy) {
    var e = document.elementFromPoint(b.left + b.width * fx, b.top + b.height * fy);
    if (!e || !box.contains(e)) bad.push('hidden at ' + fx + ',' + fy + ' by ' + (e ? e.className || e.tagName : 'nothing'));
  }); });
  return bad.length ? bad.join('; ') : 'ok';
}
function mouse(type, el, related) { el.dispatchEvent(new MouseEvent(type, {bubbles: true, cancelable: true, view: window, relatedTarget: related || null})); }
function ptr(type, el, x, y) { el.dispatchEvent(new PointerEvent(type, {bubbles: true, cancelable: true, pointerType: 'mouse', button: 0, clientX: x, clientY: y})); }
addEventListener('load', async function () {
  await sleep(300);
  var res = [], T = %(targets)s;
  T.forEach(function (x) {
    var el = pick(x[1], x[2]);
    if (!el) { res.push('tooltip, ' + x[0] + ': not found'); return; }
    el.scrollIntoView({block: 'center'}); showTip(el);
    res.push('tooltip, ' + x[0] + ': ' + onTop(tipbox));
    hideTip();
  });
  window.scrollTo(0, 0);
  // 2. hover: card, then onto the box, wait, then out of the box
  var card = pick('#tray .card:nth-child(3)', 'first');
  mouse('mouseover', card); var opened = tipbox.classList.contains('on');
  mouse('mouseout', card, tipbox); mouse('mouseover', tipbox.firstElementChild || tipbox, card);
  await sleep(700); var stayed = tipbox.classList.contains('on');
  mouse('mouseout', tipbox.firstElementChild || tipbox, document.querySelector('h1'));
  await sleep(700); var closed = !tipbox.classList.contains('on');
  res.push('hover onto the tooltip: ' + (opened && stayed && closed ? 'ok' : 'opened ' + opened + ', stayed ' + stayed + ', closed after leaving ' + closed));
  // 3. sheet from a card, a chip, a defence
  [['card', '#tray .card:first-child'], ['chip', '.grid .chip'], ['defence', '#defs .def:first-child']].forEach(function (x) {
    var el = document.querySelector(x[1]); el.scrollIntoView({block: 'center'});
    mouse('dblclick', x[0] === 'chip' ? el.querySelector('img') : el);
    res.push('double click on a ' + x[0] + ': ' + (sheet.classList.contains('on') ? onTop(sheet.querySelector('.panel')) : 'no sheet'));
    closeSheet();
  });
  window.scrollTo(0, 0);
  mouse('dblclick', pick('#tray .card:first-child', 'first'));
  var title1 = sheet.querySelector('.body b').textContent, go = sheet.querySelector('.body [data-go]');
  go.click();
  var title2 = sheet.querySelector('.body b').textContent, backShown = !sheet.querySelector('.back').hidden;
  res.push('a picture opens its sheet: ' + (title2 !== title1 && backShown ? 'ok (' + title1 + ' to ' + title2 + ')' : 'no, still ' + title2));
  sheet.querySelector('.back').click();
  res.push('back arrow: ' + (sheet.querySelector('.body b').textContent === title1 ? 'ok' : 'no'));
  document.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true}));
  var esc = !sheet.classList.contains('on');
  mouse('dblclick', pick('#tray .card:first-child', 'first')); sheet.querySelector('.close').click();
  var x = !sheet.classList.contains('on');
  mouse('dblclick', pick('#tray .card:first-child', 'first')); sheet.click();
  var outside = !sheet.classList.contains('on');
  res.push('close with Escape, x, click outside: ' + (esc && x && outside ? 'ok' : esc + ', ' + x + ', ' + outside));
  // 4. long press, and a drag that must not open a sheet
  var c2 = pick('#tray .card:nth-child(2)', 'first');
  c2.dispatchEvent(new Event('touchstart', {bubbles: true}));
  await sleep(700);
  res.push('long press: ' + (sheet.classList.contains('on') ? 'ok' : 'no sheet'));
  c2.dispatchEvent(new Event('touchend', {bubbles: true})); closeSheet();
  function sumL(l) { return l.reduce(function (s, e) { return s + e.count; }, 0); }
  [['night 0', '.grid .cell:not(.day)', function () { return waves[0].rift_a; }], ['the day before night 0', '.grid .cell.day', function () { return L(0, 'day_a'); }]].forEach(function (t) {
    var cell = document.querySelector(t[1]), before = sumL(t[2]());
    cell.scrollIntoView({block: 'center'});
    var a = c2.getBoundingClientRect(), b = cell.getBoundingClientRect();
    ptr('pointerdown', c2, a.left + 10, a.top + 10); ptr('pointermove', c2, a.left + 40, a.top + 40);
    ptr('pointermove', c2, b.left + 20, b.top + 20); ptr('pointerup', cell, b.left + 20, b.top + 20);
    var after = sumL(t[2]());
    res.push('drag a card into ' + t[0] + ': ' + (after > before && !sheet.classList.contains('on') ? 'ok, added, no sheet' : 'added ' + (after - before) + ', sheet ' + sheet.classList.contains('on')));
    c2 = pick('#tray .card:nth-child(2)', 'first');
  });
  // leave the screen as asked for the picture
  window.scrollTo(0, 0);
  if (SHOW === 'sheet') { mouse('dblclick', pick('#tray .card:nth-child(7)', 'first')); sheet.querySelector('.body [data-go]').click(); }
  else { var el = pick(T[SHOW][1], T[SHOW][2]); el.scrollIntoView({block: 'center'}); showTip(el); }
  var t = res.join(' | ');
  document.body.setAttribute('data-result', t);
  if (parent !== window) parent.postMessage(t, '*');
});
</script>"""


def run(show, name, report):
    test = f"{out}/{name}.html"
    open(test, "w").write(html.replace("</body>", PROBE % {"show": json.dumps(show), "targets": json.dumps(TARGETS)} + "</body>"))
    for kind, fw, fh in (("phone", 390, 844), ("wide", 1280, 900)):
        frame = f"{out}/{name}-{kind}-frame.html"
        open(frame, "w").write(f'<!doctype html><body style="margin:0"><iframe src="{name}.html" width="{fw}" height="{fh}" style="border:0"></iframe>'
                               '<script>addEventListener("message",function(e){document.body.setAttribute("data-result",e.data)})</script></body>')
        base = [CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files", f"--window-size={fw + 10},{fh}"]
        subprocess.run(base + ["--virtual-time-budget=5000", f"--screenshot={out}/{name}-{kind}.png", "file://" + frame], capture_output=True)
        if report:
            dump = subprocess.run(base + ["--virtual-time-budget=5000", "--dump-dom", "file://" + frame], capture_output=True, text=True).stdout
            for line in re.findall(r'data-result="([^"]*)"', dump):
                print(kind, "\n  " + line.replace(" | ", "\n  "))


run("sheet", "sheet", True)
for i in range(len(TARGETS)):
    run(i, f"tip-{i}", False)
