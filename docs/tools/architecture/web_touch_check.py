#!/usr/bin/env python3
"""A command record on the web game at phone size with touch on: does a drag move the camera, does a pinch zoom it? (24 Nov, his order:
the replay from commands in the web version on his phone.)

Opens <page>?play=<record id>&camlog=1&mute=1&touch=1 (world's 067466a4: play opens the record as Replays would, at 1x; camlog writes
"camera: at X Y zoom Z" once the camera has held still after a touch) in Chrome, sideways iPhone size (852 x 393, 3x, touch, mobile),
waits for "play: record <id> playing", then sends real touch events through Chrome's DevTools protocol:
  a one finger drag across the middle of the screen: the point the camera looks at must move;
  a two finger pinch outwards: the camera's distance must change.
Pictures before and after each gesture go to <out folder>. Exit 0 when both moved, 1 when one did not, 2 when the record never played.
Usage: web_touch_check.py <page url> <record id> <out folder>
"""
import os
import re
import sys
import time

from playwright.sync_api import sync_playwright

W, H = (int(v) for v in os.environ.get("TOUCH_SIZE", "852x393").split("x"))   # TOUCH_SIZE=393x852: upright (24 Nov)
CAM = re.compile(r"camera: at (-?[\d.]+) (-?[\d.]+) zoom (-?[\d.]+)")


def say(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def touch(cdp, kind, points):
    cdp.send("Input.dispatchTouchEvent", {"type": kind, "touchPoints": [{"x": x, "y": y, "id": i} for i, (x, y) in enumerate(points)]})


def gesture(cdp, start, end, steps=12):
    """Moves fingers from start points to end points in steps (each a list of (x, y)), then lifts them."""
    touch(cdp, "touchStart", start)
    for s in range(1, steps + 1):
        f = s / steps
        touch(cdp, "touchMove", [(a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f) for a, b in zip(start, end)])
        time.sleep(0.03)
    touch(cdp, "touchEnd", [])


def main():
    url, rec, out = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(out, exist_ok=True)
    url += ("&" if "?" in url else "?") + f"play={rec}&camlog=1&mute=1&touch=1"
    lines = []
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", args=["--use-angle=metal", "--ignore-gpu-blocklist", "--mute-audio"])
        # 24 Nov (screens): an iPhone user agent, so the page takes its phone branch as on his phone.
        ua = ("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 "
              "Mobile/15E148 Safari/604.1")
        ctx = browser.new_context(viewport={"width": W, "height": H}, device_scale_factor=3, is_mobile=True, has_touch=True, user_agent=ua)
        page = ctx.new_page()
        page.on("console", lambda m: lines.append(m.text))
        say(f"opening {url}")
        page.goto(url, wait_until="load", timeout=180000)
        t0 = time.time()
        while time.time() - t0 < 150 and not any("play: record" in l for l in lines):
            page.wait_for_timeout(1000)
        said = [l for l in lines if "play:" in l]
        say(said[-1] if said else "no play line")
        if not any("playing" in l for l in said):
            page.screenshot(path=os.path.join(out, "0-no-play.png")); browser.close(); return 2
        page.wait_for_timeout(6000)   # the world is drawn and the replay runs
        cdp = ctx.new_cdp_session(page)

        def camera_after(name, start, end):
            before = len(lines)
            page.screenshot(path=os.path.join(out, f"{name}-before.png"))
            gesture(cdp, start, end)
            page.wait_for_timeout(1500)
            page.screenshot(path=os.path.join(out, f"{name}-after.png"))
            got = [CAM.search(l) for l in lines[before:]]
            got = [m for m in got if m]
            return tuple(float(v) for v in got[-1].groups()) if got else None

        # A first touch lets go of the hero follow (world's note); its line is the start point.
        # 24 Nov, live: the page shows its "Tap to play full screen" cover on a phone (web_deploy.py), which takes the first touch;
        # a tap writes no camera line, so after the cover the first drag is the start point and the second drag must move it.
        page.screenshot(path=os.path.join(out, "0-cover.png"))
        gesture(cdp, [(W * 0.5, H * 0.5)], [(W * 0.5, H * 0.5)], steps=1)
        page.wait_for_timeout(2500)
        start = camera_after("0-drag", [(W * 0.6, H * 0.55)], [(W * 0.5, H * 0.55)])
        drag = camera_after("1-drag", [(W * 0.65, H * 0.5)], [(W * 0.35, H * 0.45)])
        pinch = camera_after("2-pinch", [(W * 0.45, H * 0.5), (W * 0.55, H * 0.5)], [(W * 0.3, H * 0.5), (W * 0.7, H * 0.5)])
        browser.close()
    say(f"camera after a first drag {start}, after the drag {drag}, after the pinch {pinch}")
    ok_drag = start is not None and drag is not None and (abs(drag[0] - start[0]) + abs(drag[1] - start[1])) > 0.5
    ok_pinch = drag is not None and pinch is not None and abs(pinch[2] - drag[2]) > 0.2
    say(f"drag moves the camera: {'yes' if ok_drag else 'NO'}; pinch zooms: {'yes' if ok_pinch else 'NO'}; pictures in {out}")
    return 0 if ok_drag and ok_pinch else 1


if __name__ == "__main__":
    sys.exit(main())
