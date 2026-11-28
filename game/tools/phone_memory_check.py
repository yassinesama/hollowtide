#!/usr/bin/env python3
"""The iPhone memory check (21 Nov): does the web game fit in an iPhone's memory from the menu to a playing replay?

Why: on 21 Nov the live game crashed on his iPhone each time a replay loaded ("A problem repeatedly occurred"). Safari kills a
page that takes too much memory, and our earlier check ran in Chrome's engine on the Mac, where there is room to spare. The
game's own memory (the WebAssembly heap Unity asks the browser for) was 783 MB at the menu, 1360 MB in a game and 1944 MB in
the replay: every world the game built kept the meshes of the worlds before it.

What it does: opens the game in real WebKit (Safari's engine, from Playwright) at iPhone size (852 x 393 sideways, 3x, touch,
an iPhone user agent), follows the path he took (the iPhone note, "No, just play", the game menu, back to the start menu,
Replays, the first film), lets the replay play, and every second writes down the game's memory. A picture after each tap.

It fails (exit 1) when the page crashed, when the path did not reach a playing replay, or when the game's memory went over
the limit (HEAP_LIMIT_MB, 1000 by default: the number we start with, to tune once a build under it plays on his iPhone).

Usage: python3 -I game/tools/phone_memory_check.py <page url> <out folder> [heap limit MB]
Writes memory.csv (second, step, game memory MB), console.txt and the pictures into the out folder.

28 Nov (FTT-446, his call: laptop only for now, the iPhone parts kept but off): the same check has a laptop mode, the default of
web_deploy.py. --laptop opens the page with ?map=<map> in desktop Chrome (Playwright's Chromium, 1440 x 900, mouse, no touch), waits
for that map's game to start and its rules to step ("sim started: ... map maps/<map>", then a "perf:" line with steps), and prints
the game's memory and frame time (the game's own "perf:" lines: average and p95 frame time). It fails when the page crashed, the game
never started or never stepped, or the memory went over the limit.
    python3 -I game/tools/phone_memory_check.py --laptop <page url> <out folder> [map, default abbey] [heap limit MB]
"""
import re
import csv
import os
import sys
import time

from playwright.sync_api import sync_playwright

# The path, as fractions of the screen, with the seconds to wait after each tap.
PATH = [
    ("close the iPhone note", 0.724, 0.074, 2),
    ("No, just play", 0.599, 0.623, 20),
    ("game menu", 0.615, 0.046, 3),
    ("back to the start menu", 0.5, 0.74, 15),   # 24 Nov 17:38: the menu came back at the 8th second and the Replays tap was missed
    ("Replays", 0.569, 0.916, 4),
    # 24 Nov: the list gained groups and 0.608 fell on a heading; then the first row was a film of the old shape, refused on the
    # web. The row tapped is the first command record ("Blank none, 10 rounds"), the replay he plays on his phone.
    # 24 Nov evening: the web ships records only, so the first row under the first heading is a record.
    ("the first record", 0.25, 0.28, 60),   # 24 Nov 16:31: screens' 3947be24 rows: the first row is centred at 0.28
]
W, H = 852, 393
# The log line each step's screen writes, when it has one (to tap once more when it did not come).
SIGNS = {"Replays": "replay list shown", "the first record": "replay: rec:"}
# The game's memory: the WebAssembly memory Unity's code exports, kept when the page instantiates it.
KEEP = """
(() => {
  const keep = r => { const i = r.instance || r; for (const v of Object.values(i.exports || {})) if (v instanceof WebAssembly.Memory) window.__mem = v; return r; };
  const a = WebAssembly.instantiate, b = WebAssembly.instantiateStreaming;
  WebAssembly.instantiate = function () { return a.apply(this, arguments).then(keep); };
  if (b) WebAssembly.instantiateStreaming = function () { return b.apply(this, arguments).then(keep); };
})();
"""
HEAP = "() => window.__mem ? window.__mem.buffer.byteLength : 0"


def check(url, out, limit_mb=1000, first_wait=45):
    """Runs the path; returns (passed, one line saying why)."""
    os.makedirs(out, exist_ok=True)
    log, rows, step, crashed = [], [], ["load"], []
    start = time.time()
    with sync_playwright() as p:
        browser = p.webkit.launch()
        ctx = browser.new_context(viewport={"width": W, "height": H}, device_scale_factor=3, is_mobile=True, has_touch=True,
                                  user_agent="Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1")
        ctx.add_init_script(KEEP)
        page = ctx.new_page()
        page.on("console", lambda m: log.append(f"{time.time() - start:.0f} {m.text}"))
        page.on("crash", lambda: crashed.append(f"{time.time() - start:.0f}"))
        page.goto(url)

        def wait(seconds):
            end = time.time() + seconds
            while time.time() < end and not crashed:
                try:
                    rows.append((round(time.time() - start), step[0], round(page.evaluate(HEAP) / 1048576)))
                except Exception:
                    pass
                time.sleep(1)

        wait(first_wait)
        page.screenshot(path=os.path.join(out, "0-menu.png"))
        for i, (what, fx, fy, seconds) in enumerate(PATH, 1):
            if crashed:
                break
            step[0] = what
            page.touchscreen.tap(fx * W, fy * H)
            wait(seconds)
            # 24 Nov 17:44: a tap on Replays right after the start menu came back was lost now and then; a step whose screen
            # has its own log line is tapped once more when that line did not come.
            sign = SIGNS.get(what)
            if sign and not any(sign in line for line in log):
                page.touchscreen.tap(fx * W, fy * H)
                wait(seconds)
            try:
                page.screenshot(path=os.path.join(out, f"{i}-{what.replace(' ', '-').replace(',', '')}.png"))
            except Exception:
                pass
        browser.close()
    with open(os.path.join(out, "memory.csv"), "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["second", "step", "game memory MB"])
        w.writerows(rows)
    with open(os.path.join(out, "console.txt"), "w") as f:
        f.write("\n".join(log))
    peak = max(rows, key=lambda r: r[2]) if rows else (0, "none", 0)
    by_step = {}
    for _, s, mb in rows:
        by_step[s] = max(by_step.get(s, 0), mb)
    steps = ", ".join(f"{s} {mb} MB" for s, mb in by_step.items())
    played = any((" film: " in line and " ticks " in line) or "replay: rec:" in line for line in log)   # a film or a command record
    if crashed:
        return False, f"the page crashed at {crashed[0]} s (step: {step[0]}); game memory by step: {steps}"
    if not played:
        return False, f"the path did not reach a playing replay (no 'film: ... ticks' line), see the pictures in {out}; game memory by step: {steps}"
    if peak[2] > limit_mb:
        return False, f"game memory {peak[2]} MB at {peak[0]} s ({peak[1]}), over the {limit_mb} MB limit; by step: {steps}"
    return True, f"game memory peak {peak[2]} MB ({peak[1]}), under the {limit_mb} MB limit; by step: {steps}"


PERF = re.compile(r"perf: (\d+) frames, ([\d.]+) ms average, p95 ([\d.]+).*?, (\d+) steps")


def laptop(url, out, map_name="abbey", limit_mb=1500, play_seconds=40, first_wait=90):
    """The laptop check: (passed, one line). The game on map_name in desktop Chrome, from load to its rules stepping."""
    os.makedirs(out, exist_ok=True)
    log, rows, crashed = [], [], []
    start = time.time()
    sep = "&" if "?" in url else "?"
    with sync_playwright() as p:
        # The Mac's graphics chip (Metal through ANGLE): without it headless Chrome draws in software, and the first proof measured
        # 5 frames a second, a number about the software drawer, not about his laptop (28 Nov).
        browser = p.chromium.launch(args=["--enable-gpu", "--use-angle=metal", "--ignore-gpu-blocklist"])
        page = browser.new_context(viewport={"width": 1440, "height": 900}).new_page()
        page.add_init_script(KEEP)
        page.on("console", lambda m: log.append(f"{time.time() - start:.0f} {m.text}"))
        page.on("crash", lambda: crashed.append(f"{time.time() - start:.0f}"))
        page.goto(f"{url}{sep}map={map_name}")

        def heap():
            try:
                rows.append((round(time.time() - start), "game", round(page.evaluate(HEAP) / 1048576)))
            except Exception:
                pass

        started = lambda: any("sim started:" in line and f"maps/{map_name}" in line for line in log)
        end = time.time() + first_wait
        while time.time() < end and not crashed and not started():
            heap(); time.sleep(1)
        page.screenshot(path=os.path.join(out, "1-started.png"))
        seen = len(log)
        end = time.time() + play_seconds
        while time.time() < end and not crashed:
            heap(); time.sleep(1)
        page.screenshot(path=os.path.join(out, "2-playing.png"))
        browser.close()
    with open(os.path.join(out, "console.txt"), "w") as f:
        f.write("\n".join(log))
    perf = [m for line in log[seen:] for m in [PERF.search(line)] if m]
    stepping = [m for m in perf if int(m.group(4)) > 0]
    peak = max((r[2] for r in rows), default=0)
    avg = sum(float(m.group(2)) for m in stepping) / len(stepping) if stepping else 0
    p95 = max((float(m.group(3)) for m in stepping), default=0)
    numbers = f"memory peak {peak} MB, frame time {avg:.1f} ms on average (about {1000 / avg:.0f} frames a second), worst p95 {p95:.0f} ms" if avg else f"memory peak {peak} MB"
    if crashed:
        return False, f"the page crashed at {crashed[0]} s; {numbers}"
    if not started():
        return False, f"the game on maps/{map_name} never started (no 'sim started' line in {first_wait} s), see {out}; {numbers}"
    if not stepping:
        return False, f"the game started but its rules never stepped in {play_seconds} s, see {out}; {numbers}"
    if peak > limit_mb:
        return False, f"{numbers}: over the {limit_mb} MB limit"
    return True, f"maps/{map_name} plays in desktop Chrome: {numbers}"


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--laptop":
        a = sys.argv[2:]
        if len(a) < 2:
            sys.exit(__doc__)
        ok, line = laptop(a[0], a[1], a[2] if len(a) > 2 else "abbey", int(a[3]) if len(a) > 3 else 1500)
        print(("laptop check passed: " if ok else "laptop check FAILED: ") + line)
        sys.exit(0 if ok else 1)
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    ok, line = check(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 1000)
    print(("iPhone memory check passed: " if ok else "iPhone memory check FAILED: ") + line)
    sys.exit(0 if ok else 1)
