#!/usr/bin/env python3
"""shift-world: put the side build in his game's place, only when his game is closed.

Two checks 11 s apart must both find no running Hollowtide game. Then build/mac-mono goes to the Trash
(~/.Trash/hollowtide-mac-mono-HHMMSS) and build/<side> is renamed to build/mac-mono. Never launches anything.
Stamp it afterwards: bash unity/tools/last_good.sh passed <root>/unity/build/mac-mono quick
Usage: python3 -I unity/tools/swap_side.py [side folder name, default mac-side]
"""
import os
import subprocess
import sys
import time

ROOT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/build"


def running():
    # The executable path of each process (ps comm), never a command line that only mentions the name (19 Nov 16:45).
    r = subprocess.run(["ps", "-Ao", "pid=,comm="], capture_output=True, text=True)
    return [line for line in r.stdout.splitlines() if line.strip().endswith("Hollowtide.app/Contents/MacOS/Hollowtide")]


def main():
    side = os.path.join(ROOT, sys.argv[1] if len(sys.argv) > 1 else "mac-side")
    mono = os.path.join(ROOT, "mac-mono")
    if not os.path.isfile(os.path.join(side, "Hollowtide.app", "Contents", "MacOS", "Hollowtide")):
        print(f"no app in {side}: nothing swapped")
        return 1
    first = running()
    t1 = time.strftime("%H:%M:%S")
    time.sleep(11)
    second = running()
    t2 = time.strftime("%H:%M:%S")
    print(f"check {t1}: {len(first)} running, check {t2}: {len(second)} running")
    if first or second:
        print("a game is running: nothing swapped")
        return 2
    if os.path.isdir(mono):
        os.rename(mono, os.path.expanduser("~/.Trash/hollowtide-mac-mono-" + time.strftime("%H%M%S")))
    os.rename(side, mono)
    print(f"swapped {os.path.basename(side)} into mac-mono")
    return 0


if __name__ == "__main__":
    sys.exit(main())
