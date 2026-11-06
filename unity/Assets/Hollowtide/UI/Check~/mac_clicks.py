#!/usr/bin/env python3
"""Plays the Mac game with real mouse clicks and key presses, then reads the run log for the result.

The clicks are macOS events (Quartz), the same ones a real mouse makes, so they travel the whole way:
Unity's input, the UI's over-a-button test, the tools, the sim. Nothing in the game knows about this file.
The game must already be open in a visible window, with the screen on. This moves the real cursor, so
nobody can use the Mac while it runs. It refuses to click when another window covers the spot, and when
more than one game is running. It never stops a game.

Needs Accessibility permission for the app that runs it (Terminal or iTerm), in System Settings, Privacy
and Security, Accessibility. Without it macOS drops the events in silence, so the script checks first.

Spots are fractions of the window: 0 0 is its top left, 1 1 its bottom right.

  python3 -I mac_clicks.py trust                 is the permission there?
  python3 -I mac_clicks.py window                where is the game window?
  python3 -I mac_clicks.py right 0.6 0.45        one right click
  python3 -I mac_clicks.py left 0.45 0.5         one press and lift
  python3 -I mac_clicks.py drag 0.4 0.5 0.6 0.5  press, slide, lift
  python3 -I mac_clicks.py key b                 one key press
  python3 -I mac_clicks.py smoke [--bar X Y]     moves the hero, lays a belt, checks both in the run log

smoke exits 0 when both landed, 1 when one did not, 2 when it could not try. --bar clicks that spot of the
window to pick the belt instead of pressing B, to prove a real bar button.
"""
import ctypes
import glob
import json
import os
import subprocess
import sys
import time
from ctypes import POINTER, Structure, byref, c_bool, c_char_p, c_double, c_int, c_long, c_uint16, c_uint32, c_uint64, c_void_p

OWNER = "Hollowtide"
RUNS = os.path.expanduser("~/Library/Logs/hollowtide/runs")
ANSWER_SECONDS = 6.0   # a command lands in the log on the next tick

LEFT_DOWN, LEFT_UP, RIGHT_DOWN, RIGHT_UP, MOVED, LEFT_DRAGGED = 1, 2, 3, 4, 5, 6
BUTTON_LEFT, BUTTON_RIGHT = 0, 1
KEYS = {"b": 11, "escape": 53, "r": 15}


class Point(Structure):
    _fields_ = [("x", c_double), ("y", c_double)]


class Size(Structure):
    _fields_ = [("width", c_double), ("height", c_double)]


class Rect(Structure):
    _fields_ = [("origin", Point), ("size", Size)]


FRAMEWORKS = "/System/Library/Frameworks/"
cf = ctypes.CDLL(FRAMEWORKS + "CoreFoundation.framework/CoreFoundation")
cg = ctypes.CDLL(FRAMEWORKS + "CoreGraphics.framework/CoreGraphics")
ax = ctypes.CDLL(FRAMEWORKS + "ApplicationServices.framework/ApplicationServices")

cf.CFStringCreateWithCString.restype = c_void_p
cf.CFStringCreateWithCString.argtypes = [c_void_p, c_char_p, c_uint32]
cf.CFStringGetCString.restype = c_bool
cf.CFStringGetCString.argtypes = [c_void_p, ctypes.c_char_p, c_long, c_uint32]
cf.CFArrayGetCount.restype = c_long
cf.CFArrayGetCount.argtypes = [c_void_p]
cf.CFArrayGetValueAtIndex.restype = c_void_p
cf.CFArrayGetValueAtIndex.argtypes = [c_void_p, c_long]
cf.CFDictionaryGetValue.restype = c_void_p
cf.CFDictionaryGetValue.argtypes = [c_void_p, c_void_p]
cf.CFNumberGetValue.restype = c_bool
cf.CFNumberGetValue.argtypes = [c_void_p, c_int, c_void_p]
cf.CFRelease.argtypes = [c_void_p]
cg.CGWindowListCopyWindowInfo.restype = c_void_p
cg.CGWindowListCopyWindowInfo.argtypes = [c_uint32, c_uint32]
cg.CGRectMakeWithDictionaryRepresentation.restype = c_bool
cg.CGRectMakeWithDictionaryRepresentation.argtypes = [c_void_p, POINTER(Rect)]
cg.CGEventCreateMouseEvent.restype = c_void_p
cg.CGEventCreateMouseEvent.argtypes = [c_void_p, c_uint32, Point, c_uint32]
cg.CGEventCreateKeyboardEvent.restype = c_void_p
cg.CGEventCreateKeyboardEvent.argtypes = [c_void_p, c_uint16, c_bool]
cg.CGEventSetFlags.argtypes = [c_void_p, c_uint64]
cg.CGEventPost.argtypes = [c_uint32, c_void_p]
ax.AXIsProcessTrusted.restype = c_bool


def say(text):
    print(time.strftime("%H:%M:%S") + " mac clicks: " + text, flush=True)


def cf_string(text):
    return cf.CFStringCreateWithCString(None, text.encode(), 0x08000100)


KEY_OWNER, KEY_BOUNDS, KEY_LAYER = cf_string("kCGWindowOwnerName"), cf_string("kCGWindowBounds"), cf_string("kCGWindowLayer")


def windows():
    """Every window on screen, front to back, as (owner, x, y, width, height). Ordinary windows only."""
    found = []
    listed = cg.CGWindowListCopyWindowInfo(1 | 16, 0)   # on screen only, no desktop
    if not listed:
        return found
    for i in range(cf.CFArrayGetCount(listed)):
        one = cf.CFArrayGetValueAtIndex(listed, i)
        layer = c_int(0)
        cf.CFNumberGetValue(cf.CFDictionaryGetValue(one, KEY_LAYER), 9, byref(layer))
        if layer.value != 0:
            continue   # the menu bar and the like
        name = ctypes.create_string_buffer(256)
        owner = cf.CFDictionaryGetValue(one, KEY_OWNER)
        if not owner or not cf.CFStringGetCString(owner, name, 256, 0x08000100):
            continue
        box = Rect()
        if cg.CGRectMakeWithDictionaryRepresentation(cf.CFDictionaryGetValue(one, KEY_BOUNDS), byref(box)):
            found.append((name.value.decode(), box.origin.x, box.origin.y, box.size.width, box.size.height))
    cf.CFRelease(listed)
    return found


def game_processes():
    """The pids of every running game, one that is still starting included. None if ps cannot say."""
    try:
        listed = subprocess.run(["ps", "-ax", "-o", "pid=,comm="], capture_output=True, text=True, timeout=10)
    except (OSError, subprocess.SubprocessError):
        return None
    if listed.returncode != 0 or not listed.stdout.strip():
        return None
    pids = []
    for line in listed.stdout.splitlines():
        pid, _, name = line.strip().partition(" ")
        if os.path.basename(name.strip()) == OWNER:
            pids.append(pid)
    return pids


def one_game_only():
    """Two game windows at once took the Mac down (kernel panic, 6 Nov), so never drive one beside
    another. This file only looks: it stops no process, not even one that is still starting."""
    pids = game_processes()
    if pids is None:
        say("cannot read the process list, not clicking")
        return False
    if len(pids) > 1:
        say(f"{len(pids)} games are running ({', '.join(pids)}), not clicking and not stopping any")
        return False
    return True


def game_window():
    for w in windows():
        if w[0] == OWNER and w[3] > 100 and w[4] > 100:
            return w
    return None


def spot(fx, fy):
    """Fractions of the window to a place on the screen, after checking the game is on top there."""
    w = game_window()
    if w is None:
        raise SystemExit(say("no game window on screen") or 2)
    x, y = w[1] + w[3] * fx, w[2] + w[4] * fy
    for o in windows():
        if o[1] <= x <= o[1] + o[3] and o[2] <= y <= o[2] + o[4]:
            if o[0] != OWNER:
                raise SystemExit(say(f"{o[0]} covers the game at that spot, not clicking") or 2)
            break
    return Point(x, y)


def post(kind, where, button):
    event = cg.CGEventCreateMouseEvent(None, kind, where, button)
    cg.CGEventPost(0, event)
    cf.CFRelease(event)


def press(where, down, up, button):
    post(MOVED, where, 0)
    time.sleep(0.15)   # the game reads the spot before the press
    post(down, where, button)
    time.sleep(0.08)
    post(up, where, button)
    time.sleep(0.15)


def right(fx, fy):
    press(spot(fx, fy), RIGHT_DOWN, RIGHT_UP, BUTTON_RIGHT)


def left(fx, fy):
    press(spot(fx, fy), LEFT_DOWN, LEFT_UP, BUTTON_LEFT)


def drag(fx0, fy0, fx1, fy1, steps=12):
    start, end = spot(fx0, fy0), spot(fx1, fy1)
    post(MOVED, start, 0)
    time.sleep(0.15)
    post(LEFT_DOWN, start, BUTTON_LEFT)
    for i in range(1, steps + 1):
        t = i / steps
        post(LEFT_DRAGGED, Point(start.x + (end.x - start.x) * t, start.y + (end.y - start.y) * t), BUTTON_LEFT)
        time.sleep(0.03)
    post(LEFT_UP, end, BUTTON_LEFT)
    time.sleep(0.15)


def key(name):
    for down in (True, False):
        event = cg.CGEventCreateKeyboardEvent(None, KEYS[name], down)
        cg.CGEventSetFlags(event, 0)
        cg.CGEventPost(0, event)
        cf.CFRelease(event)
        time.sleep(0.06)


def newest_log():
    logs = glob.glob(os.path.join(RUNS, "*.jsonl"))
    return max(logs, key=os.path.getmtime) if logs else None


def commands(path):
    """The commands in a run log, in order."""
    found = []
    with open(path, errors="replace") as f:
        for line in f:
            try:
                row = json.loads(line)
            except ValueError:
                continue
            if isinstance(row.get("cmd"), str):
                found.append(row["cmd"])
    return found


def wait_for(names, path, before):
    """Waits for one of these commands past the first `before` lines. Returns its name, or None."""
    end = time.time() + ANSWER_SECONDS
    while time.time() < end:
        for name in commands(path)[before:]:
            if name in names:
                return name
        time.sleep(0.2)
    return None


def smoke(bar):
    path = newest_log()
    if path is None:
        return say("no run log yet") or 2
    say("run log " + path)
    before = len(commands(path))
    right(0.62, 0.45)
    moved = wait_for({"HeroMove", "HeroGather"}, path, before)
    say("right click: " + (moved + " in the log" if moved else "NOTHING in the log"))

    before = len(commands(path))
    if bar:
        left(bar[0], bar[1])
    else:
        key("b")
    time.sleep(0.3)
    left(0.45, 0.5)
    laid = wait_for({"PlaceBeltPiece", "PlaceBelt"}, path, before)
    say("belt press and lift: " + (laid + " in the log" if laid else "NOTHING in the log"))
    key("escape")   # the belt back out of the hand
    return 0 if moved and laid else 1


def main(args):
    if not args or args[0] in ("-h", "help"):
        print(__doc__)
        return 0
    what, rest = args[0], args[1:]
    if what == "window":
        say(str(game_window() or "no game window on screen"))
        return 0
    trusted = ax.AXIsProcessTrusted()
    if what == "trust":
        say("permission is there" if trusted else "NO permission: macOS would drop every event")
        return 0 if trusted else 2
    if not trusted:
        say("NO permission for the app running this script: System Settings, Privacy and Security, Accessibility")
        return 2
    if not one_game_only():
        return 2
    if what == "smoke":
        bar = (float(rest[1]), float(rest[2])) if len(rest) == 3 and rest[0] == "--bar" else None
        return smoke(bar)
    if what == "key":
        key(rest[0])
    elif what in ("right", "left", "drag"):
        {"right": right, "left": left, "drag": drag}[what](*[float(a) for a in rest])
    else:
        print(__doc__)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
