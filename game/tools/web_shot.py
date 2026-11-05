#!/usr/bin/env python3
"""Open a web build in Chrome, time how long until it draws, wait, and save a screenshot.

Usage: web_shot.py <url> <out.png> [seconds to wait after load] [number of shots] [seconds between shots]
With more than one shot, files are named out-1.png, out-2.png and so on.
Prints the load time, which is how the Godot and Unity web builds are compared.
"""
import sys
import time

from playwright.sync_api import sync_playwright


def log(msg: str) -> None:
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def main() -> None:
    url, out = sys.argv[1], sys.argv[2]
    url += ("&" if "?" in url else "?") + "mute=1"   # a check is silent (Bridge/TestRun.cs)
    wait = float(sys.argv[3]) if len(sys.argv) > 3 else 6.0
    count = int(sys.argv[4]) if len(sys.argv) > 4 else 1
    gap = float(sys.argv[5]) if len(sys.argv) > 5 else 0.2
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", args=["--use-angle=metal", "--ignore-gpu-blocklist"])
        page = browser.new_page(viewport={"width": 1600, "height": 900})
        errors = []
        page.on("pageerror", lambda e: errors.append(str(e)))
        # Console lines worth reading: errors, exceptions, and lines a scene prints on purpose.
        import os
        pattern = os.environ.get("CONSOLE", "Exception|Error|error|WorldGame|MainBoot|sim started")
        import re
        page.on("console", lambda m: re.search(pattern, m.text) and log("console: " + m.text[:300]))
        start = time.time()
        log(f"opening {url}")
        page.goto(url, wait_until="load")
        log(f"page loaded in {time.time() - start:.1f}s, waiting {wait:.0f}s for the scene")
        time.sleep(wait)
        for i in range(count):
            path = out if count == 1 else out.replace(".png", f"-{i + 1}.png")
            page.screenshot(path=path)
            log(f"screenshot saved: {path}")
            time.sleep(gap)
        for e in errors[:5]:
            log(f"page error: {e}")
        browser.close()


if __name__ == "__main__":
    main()
