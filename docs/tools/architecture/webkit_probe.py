#!/usr/bin/env python3
"""Opens a web build in WebKit (Safari's engine) at iPhone size and writes down what the page says and shows (24 Nov: the live game
showed the loading screen, then a black screen on his iPhone; the checks before had run in Chrome).

For each shape (landscape 852 x 393, portrait 393 x 852; scale 3, touch, an iPhone user agent): every console line and page error,
the game's memory (the WebAssembly memory the page instantiates) each second, and a picture every 10 s; then one tap in the middle
(the full screen cover) and 20 s more.
Usage: webkit_probe.py <page url> <out folder> [seconds before the tap, 60]
Writes <shape>-console.txt and <shape>-<second>.png into the out folder; prints the errors and the memory peak.
"""
import os
import sys
import time

from playwright.sync_api import sync_playwright

UA = ("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 "
      "Safari/604.1")
KEEP = """
(() => {
  const keep = r => { const i = r.instance || r; for (const v of Object.values(i.exports || {})) if (v instanceof WebAssembly.Memory) window.__mem = v; return r; };
  const a = WebAssembly.instantiate, b = WebAssembly.instantiateStreaming;
  WebAssembly.instantiate = function () { return a.apply(this, arguments).then(keep); };
  if (b) WebAssembly.instantiateStreaming = function () { return b.apply(this, arguments).then(keep); };
})();
"""


def run(p, url, out, shape, w, h, wait):
    browser = p.webkit.launch()
    ctx = browser.new_context(viewport={"width": w, "height": h}, device_scale_factor=3, is_mobile=True, has_touch=True, user_agent=UA)
    ctx.add_init_script(KEEP)
    page = ctx.new_page()
    lines, peak = [], 0
    page.on("console", lambda m: lines.append(f"{m.type}: {m.text}"))
    page.on("pageerror", lambda e: lines.append(f"PAGE ERROR: {e}"))
    page.on("crash", lambda: lines.append("PAGE CRASHED"))
    t0 = time.time()
    page.goto(url, wait_until="load", timeout=120000)
    for second in range(wait + 20):
        if second == wait:
            page.touchscreen.tap(w / 2, h / 2)
            lines.append(f"--- tapped the middle at {second} s")
        try:
            mb = page.evaluate("window.__mem ? Math.round(window.__mem.buffer.byteLength / 1048576) : 0")
            peak = max(peak, mb)
        except Exception as e:
            lines.append(f"PROBE: {e}")
            break
        if second % 10 == 0:
            page.screenshot(path=os.path.join(out, f"{shape}-{second:03d}.png"))
        page.wait_for_timeout(1000)
    open(os.path.join(out, f"{shape}-console.txt"), "w").write("\n".join(lines) + "\n")
    errors = [l for l in lines if l.startswith(("error", "PAGE", "PROBE")) or "xception" in l]
    print(f"{shape}: {len(lines)} console lines, {len(errors)} errors, game memory peak {peak} MB, {int(time.time() - t0)} s")
    for l in errors[:12]:
        print("  " + l[:240])
    browser.close()


def main():
    url, out = sys.argv[1], sys.argv[2]
    wait = int(sys.argv[3]) if len(sys.argv) > 3 else 60
    os.makedirs(out, exist_ok=True)
    with sync_playwright() as p:
        run(p, url, out, "landscape", 852, 393, wait)
        run(p, url, out, "portrait", 393, 852, wait)


if __name__ == "__main__":
    main()
