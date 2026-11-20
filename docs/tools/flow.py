"""Render the moving pieces drawing: docs/flow.d2 -> docs/flow.svg -> docs/flow.html (make flow).

The D2 file is the source and is edited by hand in the same pass as any change to a tool, a check, a data file or a part of the
game (rule in CLAUDE.md). This script only renders it with the d2 binary (ELK layout, set inside the file) and wraps the drawing
in one page with a legend and pan and zoom, so the owner reviews the flow without reading code.
Copied from /Users/yassineboujida/workspace/pie/talent-scout/scout/report/flow.py (the first project with this drawing).
"""
import datetime as dt
import shutil
import subprocess
import sys
from pathlib import Path

DOCS = Path(__file__).resolve().parent.parent
D2 = DOCS / "flow.d2"
SVG = DOCS / "flow.svg"
HTML = DOCS / "flow.html"

LEGEND = (
    ("#f1f5f9", "#0f172a", "WHERE it lives: the outer boxes. The data files, the game app, the workshop of checks, GitHub, people."),
    ("#fef3c7", "#b45309", "Data files: what a thing is (content) and how it is drawn (the look table). No code."),
    ("#eff6ff", "#2563eb", "The rules: pure logic, 20 steps a second, no Unity."),
    ("#f5f3ff", "#7c3aed", "The bridge: carries the picture to Unity and the orders back."),
    ("#f0fdf4", "#16a34a", "The drawing: shows the picture, decides nothing."),
    ("#fff7ed", "#ea580c", "The screens: bar, cards, menu."),
    ("#fff1f2", "#e11d48", "Checks and tools. A red hexagon is a gate: a commit or a push that fails it is refused."),
    ("#f8fafc", "#64748b", "Dashed: planned, not built yet."),
)

PANZOOM_JS = """
<script>
(function () {
  // Pan and zoom like a map viewer: the drawing is painted once into a canvas, the canvas moves while you drag or zoom,
  // and it is painted again crisp when your hand stops.
  document.querySelectorAll('.flowstage').forEach(function (stage) {
    var svg = stage.querySelector('svg');
    if (!svg) return;
    var vb = (svg.getAttribute('viewBox') || '').split(/[\\s,]+/).map(Number);
    if (vb.length !== 4 || vb.some(isNaN)) return;
    var W = vb[2], H = vb[3];
    svg.setAttribute('width', W); svg.setAttribute('height', H);
    svg.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
    var img = new Image();
    img.src = URL.createObjectURL(new Blob([svg.outerHTML], {type: 'image/svg+xml'}));
    svg.style.display = 'none';
    var canvas = document.createElement('canvas');
    canvas.className = 'flowcanvas';
    stage.appendChild(canvas);
    var ctx = canvas.getContext('2d');
    stage.style.cursor = 'grab'; stage.style.touchAction = 'none';
    var s = 1, tx = 0, ty = 0, sB = 1, txB = 0, tyB = 0;
    var dpr = window.devicePixelRatio || 1, ready = false, timer = null, moveQueued = false;
    function paint() {
      if (!ready) return;
      var r = stage.getBoundingClientRect();
      canvas.width = Math.round(r.width * dpr); canvas.height = Math.round(r.height * dpr);
      canvas.style.width = r.width + 'px'; canvas.style.height = r.height + 'px';
      ctx.setTransform(dpr * s, 0, 0, dpr * s, dpr * tx, dpr * ty);
      ctx.clearRect(-tx / s, -ty / s, r.width / s, r.height / s);
      ctx.drawImage(img, 0, 0);
      sB = s; txB = tx; tyB = ty; canvas.style.transform = '';
    }
    function move() {
      moveQueued = false;
      var k = s / sB;
      canvas.style.transform = 'translate(' + (tx - k * txB) + 'px,' + (ty - k * tyB) + 'px) scale(' + k + ')';
    }
    function update() {
      if (!moveQueued) { moveQueued = true; requestAnimationFrame(move); }
      clearTimeout(timer); timer = setTimeout(paint, 150);
    }
    function zoomAt(factor, cx, cy) {
      var r = stage.getBoundingClientRect(), x = cx - r.left, y = cy - r.top;
      tx = x - (x - tx) * factor; ty = y - (y - ty) * factor; s *= factor; update();
    }
    function zoomCenter(factor) { var r = stage.getBoundingClientRect(); zoomAt(factor, r.left + r.width / 2, r.top + r.height / 2); }
    function fit() { var r = stage.getBoundingClientRect(); s = Math.min(r.width / W, r.height / H); tx = 0; ty = 0; update(); }
    var pending = 0, px = 0, py = 0, wheelQueued = false;
    stage.addEventListener('wheel', function (e) {
      e.preventDefault();
      pending += e.deltaY * (e.deltaMode === 1 ? 25 : 1); px = e.clientX; py = e.clientY;
      if (wheelQueued) return;
      wheelQueued = true;
      requestAnimationFrame(function () { wheelQueued = false; var d = pending; pending = 0; zoomAt(Math.exp(-d * 0.002), px, py); });
    }, {passive: false});
    var drag = null;
    stage.addEventListener('pointerdown', function (e) { drag = {x: e.clientX, y: e.clientY}; stage.setPointerCapture(e.pointerId); stage.style.cursor = 'grabbing'; });
    stage.addEventListener('pointermove', function (e) {
      if (!drag) return;
      tx += e.clientX - drag.x; ty += e.clientY - drag.y; drag = {x: e.clientX, y: e.clientY}; update();
    });
    function up() { drag = null; stage.style.cursor = 'grab'; }
    stage.addEventListener('pointerup', up); stage.addEventListener('pointercancel', up);
    stage.addEventListener('dblclick', function (e) { zoomAt(2, e.clientX, e.clientY); });
    var bar = stage.previousElementSibling;
    if (bar && bar.classList.contains('flowbar')) {
      bar.querySelector('.fit').addEventListener('click', fit);
      bar.querySelector('.zin').addEventListener('click', function () { zoomCenter(1.5); });
      bar.querySelector('.zout').addEventListener('click', function () { zoomCenter(1 / 1.5); });
    }
    img.onload = function () { ready = true; fit(); paint(); };
    img.onerror = function () { svg.style.display = ''; canvas.remove(); };
    window.addEventListener('resize', function () { fit(); paint(); });
  });
})();
</script>
"""

FLOW_CSS = """
  ul.legend { list-style:none; padding:0; margin:0 0 8px; display:flex; flex-wrap:wrap; gap:6px 18px; font-size:13px; }
  ul.legend li { display:flex; align-items:center; gap:6px; }
  .sw { display:inline-block; width:18px; height:14px; border:2px solid; border-radius:3px; }
  .flowbar { display:flex; gap:8px; align-items:center; padding:0 0 8px; font-size:13px; color:#475569; }
  .flowbar button { font:inherit; padding:4px 10px; border:1px solid #cbd5e1; background:#fff; border-radius:6px; cursor:pointer; }
  .flowstage { border:1px solid #cbd5e1; border-radius:10px; background:#fff; overflow:hidden; position:relative; contain:strict; }
  .flowcanvas { position:absolute; left:0; top:0; transform-origin:0 0; will-change:transform; }
"""


def render_svg():
    """Run d2 and return the SVG text ready to sit inline in a page."""
    if not shutil.which("d2"):
        sys.exit("d2 is not installed: brew install d2")
    subprocess.run(["d2", str(D2), str(SVG)], check=True)
    svg = SVG.read_text(encoding="utf-8")
    if svg.startswith("<?xml"):
        svg = svg.split("?>", 1)[1]
    return svg


def render():
    svg = render_svg()
    stamp = dt.datetime.now().strftime("%Y-%m-%d %H:%M")
    legend = "<ul class='legend'>" + "".join(
        f'<li><span class="sw" style="background:{bg};border-color:{line}"></span>{text}</li>' for bg, line, text in LEGEND) + "</ul>"
    page = f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Feed the Towers: the moving pieces</title>
<style>
  body {{ margin:0; background:#f8fafc; color:#0f172a; font-family: system-ui, -apple-system, sans-serif; line-height:1.45; }}
  header {{ padding:16px 20px 8px; }}
  h1 {{ font-size:24px; margin:0 0 4px; }}
  .sub {{ color:#475569; margin:0 0 8px; }}
  main {{ padding:0 20px 20px; }}
{FLOW_CSS}
</style></head>
<body>
<header>
  <h1>Feed the Towers: the moving pieces</h1>
  <p class="sub">Three levels of boxes: where it lives, which part, what it does. Arrows follow the data: from the data files, through the rules and the bridge, to what is drawn and shown, and back as orders. The red part is the workshop of checks. Rendered {stamp} from docs/flow.d2 with <code>make flow</code>.</p>
</header>
<main>{legend}
<div class="flowbar"><button class="fit">Fit to screen</button><button class="zin">+</button><button class="zout">-</button><span>Scroll to zoom where the mouse is, drag to move, double click to zoom in.</span></div>
<div class="flowstage" style="height:calc(100vh - 190px)">{svg}</div></main>
{PANZOOM_JS}
</body></html>
"""
    HTML.write_text(page, encoding="utf-8")
    return HTML


if __name__ == "__main__":
    print(render())
