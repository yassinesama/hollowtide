#!/usr/bin/env python3
"""The web save check (21 Nov): does a game saved in the browser survive closing the tab?

A hidden browser with its own profile folder (so its database lasts between the two visits), phone sized, audio muted by
the browser (the game's own mute flag would switch its save off):
1. opens the game, clears the page's own covers (tap to play full screen, the iPhone note), taps the given spots one by one
   with a picture after each (the tutorial question, New game...), lets the game run, takes a picture;
2. lists what the browser's database (IndexedDB "/idbfs") holds: the save file and its game state should be there;
3. closes the browser, opens it again on the same profile, taps the second list of spots (to Continue) with a picture
   after each, then a picture of the resumed game.
The game's "save:" lines from both visits go to console.txt.

Usage: python3 -I game/tools/web_save_check.py <base url> <out folder> <taps to a new game> <taps to Continue> [seconds in game]
       a list of spots is "x,y;x,y", fractions of the screen (0.5,0.6 is the middle, a bit low).
"""
import os
import shutil
import sys
import tempfile
import time

from playwright.sync_api import sync_playwright

LIST_DB = """() => new Promise(done => {
  const open = indexedDB.open("/idbfs");
  open.onerror = () => done(["no database"]);
  open.onsuccess = () => {
    const db = open.result;
    if (!db.objectStoreNames.contains("FILE_DATA")) { done(["no FILE_DATA store"]); return; }
    const out = [];
    const cur = db.transaction("FILE_DATA").objectStore("FILE_DATA").openCursor();
    cur.onsuccess = e => { const c = e.target.result; if (!c) { done(out); return; }
      const v = c.value; out.push(c.key + (v && v.contents ? " " + v.contents.length + " bytes" : "")); c.continue(); };
  };
})"""


def say(text):
    print(time.strftime("%H:%M:%S") + " web save check: " + text, flush=True)


def spots(text):
    return [tuple(float(v) for v in s.split(",")) for s in text.split(";") if s.strip()]


def main():
    base, out = sys.argv[1].rstrip("/"), sys.argv[2]
    new_taps, cont_taps = spots(sys.argv[3]), spots(sys.argv[4])
    play = float(sys.argv[5]) if len(sys.argv) > 5 else 30
    os.makedirs(out, exist_ok=True)
    profile = tempfile.mkdtemp(prefix="hollowtide-web-save-")
    console = open(os.path.join(out, "console.txt"), "w", buffering=1)
    size = {"width": 852, "height": 393}
    ok = True
    with sync_playwright() as p:
        def visit(n):
            ctx = p.chromium.launch_persistent_context(profile, headless=True, channel="chrome", viewport=size, device_scale_factor=2,
                                                       has_touch=True, args=["--mute-audio", "--use-angle=metal", "--ignore-gpu-blocklist"])
            page = ctx.pages[0] if ctx.pages else ctx.new_page()
            start = time.time()
            page.on("console", lambda m: console.write(f"visit {n} {time.time() - start:6.1f}s {m.type}: {m.text}\n"))
            page.on("pageerror", lambda e: console.write(f"visit {n} {time.time() - start:6.1f}s pageerror: {e}\n"))
            page.goto(base + "/index.html")
            page.wait_for_timeout(2000)
            for cover in ("#home-note button", "#go-full"):
                if page.is_visible(cover):
                    page.click(cover)
                    say(f"visit {n}: cleared the page cover {cover}")
            say(f"visit {n}: page open, waiting for the start menu")
            page.wait_for_timeout(25000)
            return ctx, page

        def taps(page, n, list_):
            for i, at in enumerate(list_):
                page.screenshot(path=os.path.join(out, f"{n}-{i}-before-tap.png"))
                page.mouse.click(size["width"] * at[0], size["height"] * at[1])
                say(f"visit {n}: tapped {at[0]:.2f},{at[1]:.2f}")
                page.wait_for_timeout(3000)

        ctx, page = visit(1)
        taps(page, 1, new_taps)
        say(f"playing {play:.0f}s (the game saves every 10 s)")
        page.wait_for_timeout(play * 1000)
        page.screenshot(path=os.path.join(out, "1-playing.png"))
        held = page.evaluate(LIST_DB)
        say("the browser's database holds: " + "; ".join(held))
        if not any("save-2.txt" in h for h in held):
            say("FAIL: no save-2.txt in the database"); ok = False
        if not any("save-2.txt.state" in h for h in held):
            say("FAIL: no game state beside the save"); ok = False
        ctx.close()
        say("browser closed")

        ctx, page = visit(2)
        held = page.evaluate(LIST_DB)
        say("after reopening the database holds: " + "; ".join(held))
        if not any("save-2.txt" in h for h in held):
            say("FAIL: the save is gone after reopening"); ok = False
        taps(page, 2, cont_taps)
        page.wait_for_timeout(20000)
        page.screenshot(path=os.path.join(out, "2-continued.png"))
        ctx.close()
    shutil.rmtree(profile, ignore_errors=True)
    console.close()
    saves = [l.strip() for l in open(os.path.join(out, "console.txt")) if "save:" in l]
    for l in saves[-12:]:
        say("  " + l[:220])
    say(("done" if ok else "FAILED") + ", pictures and console.txt in " + out)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
