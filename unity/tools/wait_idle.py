#!/usr/bin/env python3
"""Waits until nobody has touched the Mac for a while, so a click test does not spend its grant on a refusal.

Usage: wait_idle.py <idle seconds wanted> <most seconds to wait>
Exit 0 once the Mac has been idle that long, 1 if the wait ran out, 2 if the screen is locked
(clicks cannot reach a locked Mac, and a locked Mac only looks idle).
"""
import ctypes
import plistlib
import subprocess
import sys
import time


def locked():
    """True when macOS shows the lock screen."""
    root = subprocess.run(["ioreg", "-n", "Root", "-d1", "-a"], capture_output=True).stdout
    return bool(plistlib.loads(root).get("IOConsoleLocked"))


def idle_seconds():
    """Seconds since the last mouse or keyboard event on this Mac."""
    graphics = ctypes.CDLL("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")
    since = graphics.CGEventSourceSecondsSinceLastEventType
    since.restype = ctypes.c_double
    since.argtypes = [ctypes.c_int32, ctypes.c_uint32]
    return since(0, 0xFFFFFFFF)


def main():
    wanted, most = float(sys.argv[1]), float(sys.argv[2])
    start = time.time()
    while True:
        if locked():
            print(time.strftime("%H:%M:%S") + " wait idle: the screen is locked, not starting", flush=True)
            return 2
        quiet = idle_seconds()
        if quiet >= wanted:
            print(time.strftime("%H:%M:%S") + f" wait idle: idle for {quiet:.0f}s", flush=True)
            return 0
        if time.time() - start >= most:
            print(time.strftime("%H:%M:%S") + f" wait idle: gave up, last input {quiet:.0f}s ago", flush=True)
            return 1
        time.sleep(5)


sys.exit(main())
