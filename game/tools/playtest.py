#!/usr/bin/env python3
"""Play the real game hidden, in a browser nobody sees, and keep what happened.

Opens the Main web build (make main-web-serve on 8767) with a playtest setting, saves a screenshot
every few seconds and every "playtest:" console line (phases, placements, kills, the Hearthfire,
the bot's own lines, errors) into tmp/playtest/<yyyy-mm-dd-hhmm>-<mode>/ (his rule, 21 Nov: throwaway output lives in tmp/), and stops when the run
ends or the time is up.

Usage: playtest.py bot [speed] [minutes] [game seconds between shots]
       playtest.py admin
"""
import os
import re
import sys
import time

from playwright.sync_api import sync_playwright

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))


def main() -> None:
    mode = sys.argv[1] if len(sys.argv) > 1 else "bot"
    speed = int(sys.argv[2]) if len(sys.argv) > 2 else 3
    minutes = float(sys.argv[3]) if len(sys.argv) > 3 else 12
    every_game_s = float(sys.argv[4]) if len(sys.argv) > 4 else 15
    stamp = time.strftime("%Y-%m-%d-%H%M")
    world = os.environ.get("MAP", "").strip()
    out = os.path.join(REPO, "tmp", "playtest", f"{stamp}-{mode}" + (f"-{world}" if world else ""))
    os.makedirs(out, exist_ok=True)
    log_path = os.path.join(out, "log.txt")
    log = open(log_path, "w", buffering=1)

    def note(line: str) -> None:
        stamp_line = time.strftime("%H:%M:%S") + " " + line
        print(stamp_line, flush=True)
        log.write(stamp_line + "\n")

    url = f"http://127.0.0.1:8767/index.html?playtest={mode}&speed={speed if mode == 'bot' else 1}&zoom=46"
    if world:
        url += "&map=" + world   # make playtest MAP=equilibrium
    ended = {"done": False}
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", args=["--use-angle=metal", "--ignore-gpu-blocklist"])
        page = browser.new_page(viewport={"width": 1600, "height": 900})

        def on_console(m):
            text = m.text.strip()
            if text.startswith("playtest:") or re.search(r"Exception|NullReference", text):
                note(text)
                if "RUN WON" in text or "RUN LOST" in text:
                    ended["done"] = True

        page.on("console", on_console)
        page.on("pageerror", lambda e: note("page error: " + str(e)))
        note(f"opening {url}, shots into {out}")
        page.goto(url, wait_until="load")
        start = time.time()
        if mode == "admin":
            times = [2.5, 4.5, 7.5, 10.5, 13.5, 18, 24]
            for i, t in enumerate(times):
                time.sleep(max(0, t - (time.time() - start)))
                path = os.path.join(out, f"shot-{i + 1:02d}-at-{t:.0f}s.png")
                page.screenshot(path=path)
                note(f"screenshot {os.path.basename(path)}")
        else:
            gap = every_game_s / max(1, speed)
            n = 0
            while time.time() - start < minutes * 60 and not ended["done"]:
                time.sleep(gap)
                n += 1
                path = os.path.join(out, f"shot-{n:03d}.png")
                page.screenshot(path=path)
            page.screenshot(path=os.path.join(out, "shot-final.png"))
            note(f"stopped after {time.time() - start:.0f}s real time, {n} screenshots, run ended: {ended['done']}")
        browser.close()
    log.close()
    print(out)


if __name__ == "__main__":
    main()
