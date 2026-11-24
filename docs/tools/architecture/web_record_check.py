#!/usr/bin/env python3
"""Plays a bot's command record in the WEB build, in a real Chrome on this Mac, and checks its end against headless .NET.

24 Nov (his order: the replay from commands, in the web version, on his phone; design: prove it in a browser before deploying, and
never deploy a wrong replay as right). The web build is IL2CPP like the exact Mac app, which matched headless .NET on 24 Nov; this
proves the browser's copy computes the same game too.

It opens the page with the record check in its address, reads the console, and waits for the scene's line
"parade record record exact: ok|FAIL ...". It also keeps every "record keyframe <tick>: hash <h>" line, so when the end differs it
says the first keyframe where the browser parts from the record (compare with the record's keys).

Usage: web_record_check.py <page url> <record id> <end tick> <end hash> [--query TEMPLATE] [--timeout SECONDS] [--keys FILE]
  TEMPLATE: the address part that starts the check, {id} replaced by the record id (default "parade=record&replaypick={id}&mute=1").
  --save: every console line to a file, for tick_hash_compare.py (with &tickhash=<from>-<to> in the query).
  --keys: a file of "<tick> <hash>" lines from headless .NET, to name the first tick and value where the browser parts.
Exit 0 only when the end tick and hash both match; 1 when they differ or the scene says FAIL; 2 when no answer came in time.
"""
import argparse
import re
import sys
import time

from playwright.sync_api import sync_playwright


def say(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("url"); ap.add_argument("record"); ap.add_argument("tick", type=int); ap.add_argument("hash")
    ap.add_argument("--query", default="parade=record&replaypick={id}&mute=1")
    ap.add_argument("--timeout", type=float, default=1500)
    ap.add_argument("--keys")
    ap.add_argument("--save", help="write every console line to this file (for tick_hash_compare.py)")
    a = ap.parse_args()
    url = a.url + ("&" if "?" in a.url else "?") + a.query.format(id=a.record)
    lines, frames = [], {}
    exact = re.compile(r"record exact: (ok|FAIL)\b(.*)")
    frame = re.compile(r"record keyframe (\d+): hash ([0-9a-f]+)")
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="chrome", args=["--use-angle=metal", "--ignore-gpu-blocklist", "--mute-audio"])
        page = browser.new_page(viewport={"width": 1280, "height": 720})
        page.on("console", lambda m: lines.append(m.text))
        page.on("pageerror", lambda e: lines.append("PAGE ERROR " + str(e)))
        say(f"opening {url}")
        t0 = time.time()
        page.goto(url, wait_until="load", timeout=120000)
        verdict, seen, last_say = None, 0, t0
        while time.time() - t0 < a.timeout and verdict is None:
            page.wait_for_timeout(1000)
            for text in lines[seen:]:
                if ("parade record" in text or "record keyframe" in text or "PAGE ERROR" in text) and not text.startswith("tick "):
                    say(text[:300])
                m = frame.search(text)
                if m:
                    frames[int(m.group(1))] = m.group(2)
                m = exact.search(text)
                if m:
                    verdict = (m.group(1), m.group(2))
            seen = len(lines)
            if time.time() - last_say > 60:
                say(f"still playing, {int(time.time() - t0)} s, {len(frames)} keyframes seen"); last_say = time.time()
        browser.close()
    if a.save:
        open(a.save, "w").write("\n".join(lines) + "\n")
        say(f"console saved: {a.save}, {len(lines)} lines")
    took = int(time.time() - t0)
    if verdict is None:
        say(f"NO ANSWER after {took} s: the page never printed 'record exact' (check the address form with world)")
        return 2
    words = verdict[1]
    ticks = re.search(r"end tick (\d+)", words); hashes = re.search(r"end hash ([0-9a-f]+)", words)
    got_tick = int(ticks.group(1)) if ticks else None
    got_hash = hashes.group(1) if hashes else None
    same = got_tick == a.tick and got_hash == a.hash
    say(f"{a.record}: browser end tick {got_tick}, hash {got_hash}; headless .NET {a.tick}, {a.hash}: {'SAME' if same else 'DIFFERENT'} ({took} s)")
    if not same and a.keys:
        want = {}
        for row in open(a.keys):
            parts = row.split()
            if len(parts) >= 2 and parts[0].isdigit():
                want[int(parts[0])] = parts[1]
        for t in sorted(set(want) & set(frames)):
            if want[t] != frames[t]:
                say(f"parts first at keyframe tick {t}: browser {frames[t]}, headless {want[t]}")
                break
        else:
            say("every shared keyframe agrees; it parts after the last one")
    return 0 if same and verdict[0] == "ok" else 1


if __name__ == "__main__":
    sys.exit(main())
