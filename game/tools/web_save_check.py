#!/usr/bin/env python3
"""Checks save and resume on a web build, in a hidden Chrome with its audio off.

Opens the game with no test switches, so it saves as a player's game does, waits for the save to
appear in the browser's local storage, reloads, and looks for the game's resume line. A fresh
browser profile each run, so no real save is touched.

Usage: python3 -I game/tools/web_save_check.py <url> [seconds to wait for the save]
"""
import sys
import time

from playwright.sync_api import sync_playwright


def main() -> int:
    url = sys.argv[1]
    wait = float(sys.argv[2]) if len(sys.argv) > 2 else 40.0
    lines = []
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", args=["--use-angle=metal", "--ignore-gpu-blocklist", "--mute-audio"])
        page = browser.new_page(viewport={"width": 1280, "height": 720})
        page.on("console", lambda m: lines.append(m.text))
        page.on("pageerror", lambda e: lines.append("page error: " + str(e)))
        page.goto(url, wait_until="load")
        start = time.time()
        size = 0
        while time.time() - start < wait and size == 0:
            page.wait_for_timeout(2000)
            size = page.evaluate("(localStorage.getItem('hollowtide-save-2') || '').length")
        print(f"save in local storage after {time.time() - start:.0f}s: {size} characters", flush=True)
        if size == 0:
            browser.close()
            print("FAILED: no save appeared")
            return 1
        lines.clear()
        page.reload(wait_until="load")
        start = time.time()
        found = None
        while time.time() - start < wait and found is None:
            page.wait_for_timeout(2000)
            found = next((l for l in lines if "save:" in l), None)
        browser.close()
    bad = [l for l in lines if "Exception" in l or "page error" in l]
    print("after reload:", found, flush=True)
    for l in bad[:5]:
        print("  " + l[:200])
    return 0 if found and "resumed" in found and not bad else 1


if __name__ == "__main__":
    sys.exit(main())
