#!/usr/bin/env python3
"""Replay speed on the web game, in WebKit at iPhone size with an iPhone agent (24 Nov: his phone played every speed at about 1.5x to
3x; world's b9afdc50 lets a replay step as many ticks a frame as its speed asks).

Opens <page>?play=<record>&speed=<S>&mute=1 and reads world's lines: "play: tick N, speed S, T ticks a second (real)" every 5 s and,
with --to-end, "play: ended at tick N, hash H". For each speed it prints the real ticks a second (the median of its lines) against
the asked ones (20 a second at 1x), and at the end the record's end tick and hash against the expected.
Usage: web_speed_check.py <page url> <record id> [--speeds 1,2,3,5,10] [--seconds 30] [--size 852x393]
                          [--to-end <end tick> <end hash> (at the last speed listed)]
Exit 0 when every speed reached at least 80 percent of its asked rate and, with --to-end, the end tick and hash match.
"""
import argparse
import re
import statistics
import sys
import time

from playwright.sync_api import sync_playwright

UA = ("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 "
      "Safari/604.1")
RATE = re.compile(r"play: tick (\d+), speed ([\d.]+), ([\d.]+) ticks a second")
END = re.compile(r"play: ended at tick (\d+), hash ([0-9a-f]+)")


def say(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("url"); ap.add_argument("record")
    ap.add_argument("--speeds", default="1,2,3,5,10"); ap.add_argument("--seconds", type=int, default=30)
    ap.add_argument("--size", default="852x393"); ap.add_argument("--to-end", nargs=2)
    a = ap.parse_args()
    w, h = (int(v) for v in a.size.split("x"))
    speeds = [float(s) for s in a.speeds.split(",")]
    ok = True
    with sync_playwright() as p:
        for i, speed in enumerate(speeds):
            to_end = a.to_end and i == len(speeds) - 1
            browser = p.webkit.launch()
            ctx = browser.new_context(viewport={"width": w, "height": h}, device_scale_factor=3, is_mobile=True, has_touch=True, user_agent=UA)
            page = ctx.new_page()
            lines = []
            page.on("console", lambda m: lines.append(m.text))
            url = a.url + ("&" if "?" in a.url else "?") + f"play={a.record}&speed={speed:g}&mute=1"
            page.goto(url, wait_until="load", timeout=180000)
            t0 = time.time()
            while time.time() - t0 < 150 and not any("playing at" in l for l in lines):
                page.wait_for_timeout(1000)
            started = time.time()
            limit = 3600 if to_end else a.seconds
            end = None
            while time.time() - started < limit:
                page.wait_for_timeout(2000)
                end = next((END.search(l) for l in lines if END.search(l)), None)
                if end:
                    break
            rates = [float(m.group(3)) for m in (RATE.search(l) for l in lines) if m]
            real = statistics.median(rates) if rates else 0
            asked = 20 * speed
            fine = real >= 0.8 * asked
            ok = ok and fine
            pace = [l for l in lines if l.startswith("replay pace:")]
            say(f"{a.size} speed {speed:g}x: {real:.0f} ticks a second real against {asked:.0f} asked ({real / 20:.1f}x) "
                f"{'ok' if fine else 'SLOW'}; {pace[-1] if pace else 'no pace line'}")
            if to_end:
                if end:
                    same = int(end.group(1)) == int(a.to_end[0]) and end.group(2) == a.to_end[1]
                    ok = ok and same
                    say(f"{a.record} at {speed:g}x ended at tick {end.group(1)}, hash {end.group(2)}; record {a.to_end[0]}, {a.to_end[1]}: "
                        f"{'SAME' if same else 'DIFFERENT'} ({int(time.time() - started)} s)")
                else:
                    ok = False
                    say(f"{a.record} at {speed:g}x: no end line within {limit} s")
            browser.close()
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
