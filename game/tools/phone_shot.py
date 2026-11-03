#!/usr/bin/env python3
"""The phone check, in a hidden browser: an iPhone 15 sized screen (852 x 393 landscape, 3x,
touch, mobile), the door page, the passphrase, the game, a screenshot. Then the same page in
portrait for the "turn your phone" sign. Uses Safari's engine (WebKit) when Playwright has it.

Usage: python3 -I game/tools/phone_shot.py <base url> <out folder> [seconds to wait for the game]
The passphrase comes from ~/.config/hollowtide/door.
"""
import os
import sys
import time

from playwright.sync_api import sync_playwright


def say(text):
    print(time.strftime("%H:%M:%S") + " phone shot: " + text, flush=True)


def main():
    base, out = sys.argv[1].rstrip("/"), sys.argv[2]
    wait = float(sys.argv[3]) if len(sys.argv) > 3 else 25
    os.makedirs(out, exist_ok=True)
    word = open(os.path.expanduser("~/.config/hollowtide/door")).read().strip()
    with sync_playwright() as p:
        engine = p.webkit
        try:
            browser = engine.launch()
            say("engine: webkit (Safari's)")
        except Exception as e:
            say("webkit not available (" + str(e).splitlines()[0][:80] + "), using chromium")
            engine = p.chromium
            browser = engine.launch(channel="chrome")
        phone = dict(viewport={"width": 852, "height": 393}, device_scale_factor=3, is_mobile=engine.name != "firefox" and engine.name == "chromium" or None, has_touch=True,
                     user_agent="Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1")
        if phone["is_mobile"] is None:
            del phone["is_mobile"]
        ctx = browser.new_context(**phone)
        page = ctx.new_page()
        errors = []
        notes = []
        console_path = os.path.join(out, "console.txt")
        console_file = open(console_path, "w", buffering=1)
        page_start = time.time()
        page.on("console", lambda m: console_file.write(f"{time.time() - page_start:6.1f}s {m.type}: {m.text}\n"))
        page.on("pageerror", lambda e: console_file.write(f"{time.time() - page_start:6.1f}s pageerror: {e}\n"))
        page.on("requestfailed", lambda r: console_file.write(f"{time.time() - page_start:6.1f}s request failed: {r.url} {r.failure}\n"))
        page.on("response", lambda r: console_file.write(f"{time.time() - page_start:6.1f}s http {r.status}: {r.url}\n") if r.status >= 400 else None)
        page.on("console", lambda m: errors.append(m.text) if m.type == "error" else (notes.append(m.text) if "camera" in m.text or "Exception" in m.text else None))
        page.on("pageerror", lambda e: errors.append(str(e)))
        page.goto(base + "/index.html")
        say("door page open")
        page.screenshot(path=os.path.join(out, "1-door.png"))
        page.fill("#w", "wrong")
        page.click("button")
        page.wait_for_timeout(500)
        say("wrong word: " + page.inner_text("#no"))
        page.fill("#w", word)
        page.click("button")
        page.wait_for_url(lambda u: "/game" in u, timeout=15000)   # Cloudflare Pages serves game.html as /game
        say(f"door opened at {page.url.rsplit('/', 1)[-1]}, game page loading")
        page.wait_for_timeout(1500)
        page.screenshot(path=os.path.join(out, "1b-tap-cover.png"))
        if page.is_visible("#go-full"):
            page.tap("#go-full")
            say("tapped the full screen cover")
        say(f"waiting {wait:.0f}s for the game")
        page.wait_for_timeout(wait * 1000)
        page.screenshot(path=os.path.join(out, "2-game-landscape.png"))
        for n in notes[-3:]:
            say("game: " + n[:240])
        say("page size " + str(page.evaluate("[innerWidth, innerHeight, !!document.fullscreenElement]")))
        say("landscape screenshot taken")
        page.set_viewport_size({"width": 393, "height": 852})
        page.wait_for_timeout(1500)
        page.screenshot(path=os.path.join(out, "3-portrait.png"))
        say("portrait screenshot taken")
        fresh = browser.new_context(**phone).new_page()
        fresh.goto(base + "/game.html", wait_until="commit")
        fresh.wait_for_timeout(1500)
        say("game page without the door sends back to: " + fresh.url.rsplit("/", 1)[-1])
        say(f"{len(errors)} console errors" + ("".join("\n    " + e[:160] for e in errors[:5])))
        console_file.close()
        say("every console line kept in " + console_path)
        browser.close()


if __name__ == "__main__":
    main()
