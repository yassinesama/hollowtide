#!/usr/bin/env python3
"""Launches the built Mac app hidden (no window, no graphics) for a few seconds and reads its log.

Passes when the log shows the game booting and has no "corrupted", exception or error line.
Usage: python3 -I unity/tools/mac_smoke.py [app path] [seconds]
"""
import os
import re
import subprocess
import sys
import time

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
app = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "build/mac/Hollowtide.app")
seconds = float(sys.argv[2]) if len(sys.argv) > 2 else 10
binary = os.path.join(app, "Contents/MacOS/Hollowtide")
log = os.path.join(here, "Logs/mac-smoke.log")


def say(text):
    print(time.strftime("%H:%M:%S") + " mac smoke: " + text, flush=True)


if not os.path.exists(binary):
    say("no app at " + binary)
    sys.exit(1)
say(f"launching {app} hidden for {seconds:.0f}s")
extra = os.environ.get("SMOKE_ARGS", "").split()   # for example SMOKE_ARGS="-map maps/equilibrium.json"
proc = subprocess.Popen([binary, "-batchmode", "-nographics", "-ApplePersistenceIgnoreState", "YES", "-logFile", log] + extra)
try:
    proc.wait(timeout=seconds)
    early = True
except subprocess.TimeoutExpired:
    early = False
    proc.terminate()
    try:
        proc.wait(timeout=5)
    except subprocess.TimeoutExpired:
        proc.kill()

text = open(log, errors="replace").read() if os.path.exists(log) else ""
bad = [l for l in text.splitlines() if re.search(r"corrupted|Exception|out of bounds|^Error|error CS", l)]
booted = "MainBoot" in text or "sounds:" in text or "art table" in text
say(f"log {log}: {len(text.splitlines())} lines, booted {booted}, exited early {early}, {len(bad)} bad lines")
for l in bad[:5]:
    say("  " + l[:200])
if bad or not booted or (early and proc.returncode not in (0, None)):
    say("FAILED")
    sys.exit(1)
say("passed")
