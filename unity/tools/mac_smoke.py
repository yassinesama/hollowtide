#!/usr/bin/env python3
"""Launches the built Mac app hidden (no window, no graphics) for a few seconds and reads its log.

Passes when the log shows the game booting and has no "corrupted", exception or error line.
Usage: python3 -I unity/tools/mac_smoke.py [app path] [seconds]

With --clicks (make mac-clicks): plays the app in a real window with real mouse events instead. A fresh
muted game with no save, then shift-ui's mac_clicks.py: a right click must move the hero, a press must
lay a belt, the 2x button must change the speed. No build counts as reviewable until this passes. It
moves the real cursor, so it refuses to start while someone is using the Mac or the game is open.
Exits 0 passed, 1 failed, 2 could not try.
"""
import ctypes
import glob
import json
import os
import re
import signal
import subprocess
import sys
import time

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
clicks = "--clicks" in sys.argv
args = [a for a in sys.argv[1:] if a != "--clicks"]
app = args[0] if len(args) > 0 else os.path.join(here, "build/mac/Hollowtide.app")
seconds = float(args[1]) if len(args) > 1 else 10
binary = os.path.join(app, "Contents/MacOS/Hollowtide")
log = os.path.join(here, "Logs/mac-smoke.log")
CLICKER = os.path.join(here, "Assets/Hollowtide/UI/Check~/mac_clicks.py")
RUNS = os.path.expanduser("~/Library/Logs/hollowtide/runs")
QUIET_SECONDS = 60     # nobody touched the mouse or keyboard for this long
BOOT_SECONDS = 40
SPEED_BUTTON = ("0.9075", "0.022")   # the top strip's 2x, as a share of a 1600 by 900 window


def say(text):
    print(time.strftime("%H:%M:%S") + " mac smoke: " + text, flush=True)


def idle_seconds():
    """Seconds since the last mouse or keyboard event on this Mac."""
    graphics = ctypes.CDLL("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")
    since = graphics.CGEventSourceSecondsSinceLastEventType
    since.restype = ctypes.c_double
    since.argtypes = [ctypes.c_int32, ctypes.c_uint32]
    return since(0, 0xFFFFFFFF)


def alive(pid):
    try:
        os.kill(pid, 0)
        return True
    except OSError:
        return False


def game_pid():
    """The game open started, once macOS has it running, or None."""
    end = time.time() + 30
    while time.time() < end:
        found = subprocess.run(["pgrep", "-n", "-f", "Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide"], capture_output=True, text=True).stdout.strip()
        if found:
            return int(found)
        time.sleep(0.5)
    return None


def click(*what):
    return subprocess.run([sys.executable, "-I", CLICKER, *what]).returncode


def newest_run(after):
    """The newest run log written since this launch, or None."""
    logs = [p for p in glob.glob(os.path.join(RUNS, "*.jsonl")) if os.path.getmtime(p) >= after]
    return max(logs, key=os.path.getmtime) if logs else None


def speed_changed(path):
    """Waits a few seconds for a SetSpeed command in the run log."""
    end = time.time() + 6
    while time.time() < end:
        with open(path, errors="replace") as f:
            for line in f:
                try:
                    if json.loads(line).get("cmd") == "SetSpeed":
                        return True
                except ValueError:
                    pass
        time.sleep(0.2)
    return False


def play_with_clicks():
    quiet = idle_seconds()
    if quiet < QUIET_SECONDS:
        say(f"someone is using the Mac (last input {quiet:.0f}s ago), not starting")
        return 2
    if click("trust") != 0:
        return 2
    subprocess.run(["caffeinate", "-u", "-t", "3"])   # a window stalls with the screen off
    start = time.time()
    if os.path.exists(log):
        os.remove(log)
    # -map skips the save, -mute keeps it silent, herolog writes where the hero stands. Through open:
    # the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
    subprocess.run(["open", "-n", app, "--args", "-mute", "-map", "maps/mountain-hold", "-switch", "herolog=1", "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "900", "-ApplePersistenceIgnoreState", "YES", "-logFile", log])
    pid = game_pid()
    if pid is None:
        say("the game did not start")
        return 2
    awake = subprocess.Popen(["caffeinate", "-d", "-i", "-w", str(pid)])
    result = 2
    try:
        run = None
        end = time.time() + BOOT_SECONDS
        while time.time() < end and alive(pid):
            text = open(log, errors="replace").read() if os.path.exists(log) else ""
            run = newest_run(start)
            if run and "sounds:" in text and "hero:" in text:
                break
            time.sleep(0.5)
        if not run or not alive(pid):
            say("the game did not come up")
            return 2
        subprocess.run(["osascript", "-e", f'tell application "System Events" to set frontmost of (first process whose unix id is {pid}) to true'])
        time.sleep(2)
        played = click("smoke")
        if played == 2:
            return 2
        sped = click("left", *SPEED_BUTTON) == 0 and speed_changed(run)
        say("2x button: " + ("SetSpeed in the log" if sped else "NOTHING in the log"))
        time.sleep(2)   # the hero's next line in the log
        text = open(log, errors="replace").read()
        spots = {l for l in text.splitlines() if l.startswith("hero: ")}
        moved = len(spots) > 1
        say(f"hero: {'moved' if moved else 'NEVER MOVED'}, {len(spots)} different spots")
        bad = [l for l in text.splitlines() if re.search(r"corrupted|Exception|out of bounds|^Error|error CS", l)]
        for l in bad[:5]:
            say("  " + l[:200])
        result = 0 if played == 0 and sped and moved and not bad else 1
        return result
    finally:
        if alive(pid):
            os.kill(pid, signal.SIGTERM)
        end = time.time() + 5
        while time.time() < end and alive(pid):
            time.sleep(0.2)
        if alive(pid):
            os.kill(pid, signal.SIGKILL)
        awake.wait(timeout=5)
        say("passed" if result == 0 else "FAILED" if result == 1 else "could not try")


if not os.path.exists(binary):
    say("no app at " + binary)
    sys.exit(1)
if subprocess.run(["bash", os.path.join(os.path.dirname(here), "tools/one-game.sh")]).returncode != 0:
    sys.exit(2)
if clicks:
    sys.exit(play_with_clicks())
say(f"launching {app} hidden for {seconds:.0f}s")
extra = os.environ.get("SMOKE_ARGS", "").split()   # for example SMOKE_ARGS="-map maps/equilibrium.json"
proc = subprocess.Popen([binary, "-batchmode", "-nographics", "-ApplePersistenceIgnoreState", "YES", "-logFile", log] + extra, start_new_session=True)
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
