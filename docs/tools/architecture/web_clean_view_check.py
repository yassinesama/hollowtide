#!/usr/bin/env python3
"""The clean replay view on a phone (24 Nov, screens' 65e9fe4d): while a replay plays on a touch screen, its top line and slim bar fade
3 s after the last touch and come back on a tap. In WebKit with an iPhone agent at <size>: opens ?play=<record>, takes a picture once the
bar has faded, taps the middle once, takes a picture with the bar back, and reads screens' console lines "replay bar: hidden" and
"replay bar: shown".
Usage: web_clean_view_check.py <page url> <record id> <out folder> [--size 852x393]
Exit 0 when the bar hid and came back on the tap.
"""
import argparse
import os
import sys
import time

from playwright.sync_api import sync_playwright

UA = ("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 "
      "Safari/604.1")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("url"); ap.add_argument("record"); ap.add_argument("out"); ap.add_argument("--size", default="852x393")
    a = ap.parse_args()
    w, h = (int(v) for v in a.size.split("x"))
    os.makedirs(a.out, exist_ok=True)
    with sync_playwright() as p:
        browser = p.webkit.launch()
        ctx = browser.new_context(viewport={"width": w, "height": h}, device_scale_factor=3, is_mobile=True, has_touch=True, user_agent=UA)
        page = ctx.new_page()
        lines = []
        page.on("console", lambda m: lines.append(m.text))
        page.goto(a.url + ("&" if "?" in a.url else "?") + f"play={a.record}&mute=1", wait_until="load", timeout=180000)
        t0 = time.time()
        while time.time() - t0 < 150 and not any("playing at" in l for l in lines):
            page.wait_for_timeout(1000)
        page.wait_for_timeout(8000)
        hidden = any("replay bar: hidden" in l for l in lines)
        page.screenshot(path=os.path.join(a.out, f"{a.size}-1-clean.png"))
        before = len(lines)
        page.touchscreen.tap(w / 2, h / 2)
        page.wait_for_timeout(1200)
        shown = any("replay bar: shown" in l for l in lines[before:])
        page.screenshot(path=os.path.join(a.out, f"{a.size}-2-after-tap.png"))
        browser.close()
    print(f"{a.size}: bar hidden after the fade: {'yes' if hidden else 'NO'}; back on a tap: {'yes' if shown else 'NO'}; pictures in {a.out}")
    return 0 if hidden and shown else 1


if __name__ == "__main__":
    sys.exit(main())
