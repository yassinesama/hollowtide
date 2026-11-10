"""Open a sound page in the real Chrome and report, for each game moment clip, whether it loaded.

Usage: video_probe.py <page.html>
One line per clip that the page shows: its file, readyState (4 is fully loaded), its width in pixels, an error code
if it failed. The last line counts the clips that did not load. Uses the installed Google Chrome, since playwright's
own browser is not installed on this Mac.
"""
import sys

from playwright.sync_api import sync_playwright

CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"

with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=CHROME, args=["--allow-file-access-from-files"])
    page = browser.new_page(viewport={"width": 390, "height": 900})
    page.goto("file://" + sys.argv[1])
    page.wait_for_timeout(3000)
    info = page.evaluate("() => [...document.querySelectorAll('video.moment')].map(v => [v.getAttribute('src'), v.readyState, v.videoWidth, v.error ? v.error.code : null])")
    seen = {}
    for src, ready, width, error in info:
        seen.setdefault(src, []).append((ready, width, error))
    bad = 0
    for src, rows in seen.items():
        ok = all(r == 4 and w > 0 and e is None for r, w, e in rows)
        bad += 0 if ok else 1
        print(f"{src:50} {len(rows)} cards  {'loaded' if ok else 'NOT LOADED ' + str(rows)}")
    print(f"clips not loaded: {bad} of {len(seen)}")
    browser.close()
