"""Did the game draw at the screen's true size from its first frame? (13 Nov, Yassine: "started in a small window, then full
screen, and the quality is not great").

Reads a Player.log (his own launch by default) and checks four things:
1. the first frame was already fullscreen at the display's width (FrameCap's "screen: first frame" line), not a small window
   made bigger afterwards;
2. no later resize ("screen: now" lines), so there was no small first frame followed by a jump;
3. every window surface macOS gave the game ("Metal RecreateSurface ... surface size W x H") equals the size the game draws at,
   so no frame is stretched into the window (the soft picture: a 3456 x 2234 frame squeezed into a 3456 x 2168 window).
4. the window keys the next launch starts from are fullscreen at the display's width (checked once no copy of the game runs).
Prints one line per check and exits 1 when one fails.
Usage: python3 -I unity/tools/screen_check.py [Player.log]
"""
import os
import re
import sys

log = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser("~/Library/Logs/hollowtide/Hollowtide/Player.log")
first = None
later = []
surfaces = []
for line in open(log, errors="replace"):
    m = re.search(r"screen: (first frame|now) (\d+) x (\d+), fullscreen (\w+), display (\d+) x (\d+)", line)
    if m:
        row = (int(m.group(2)), int(m.group(3)), m.group(4) == "True", int(m.group(5)), int(m.group(6)))
        if m.group(1) == "first frame" and first is None:
            first = row
        else:
            later.append(row)
    m = re.search(r"RecreateSurface\[[^\]]*\]: surface size (\d+)x(\d+)", line)
    if m:
        surfaces.append((int(m.group(1)), int(m.group(2))))

if first is None:
    print(f"no 'screen: first frame' line in {log} (a build before 13 Nov, or a scripted run)")
    sys.exit(1)
bad = 0
w, h, full, dw, dh = first
ok = full and w == dw
bad += not ok
print(f"{'ok  ' if ok else 'FAIL'} first frame {w} x {h}, fullscreen {full}, display {dw} x {dh}")
ok = not later
bad += not ok
print(f"{'ok  ' if ok else 'FAIL'} resizes after the first frame: {len(later)}" + "".join(f"; {r[0]} x {r[1]} fullscreen {r[2]}" for r in later))
final = later[-1][:2] if later else (w, h)
ok = bool(surfaces) and surfaces[-1] == final
bad += not ok
print(f"{'ok  ' if ok else 'FAIL'} window surface {surfaces[-1][0] if surfaces else '?'} x {surfaces[-1][1] if surfaces else '?'} against the drawn size {final[0]} x {final[1]}")
# 4. The saved window keys his next launch starts from (13 Nov: a tool run's 960 x 540 window was left there, so the app booted
# as a small window and the guard only fixed it on frame 2). Read after every app has fully exited: fullscreen (mode 1) at the
# display's width, or absent (the Player default, fullscreen at native size).
import subprocess
def key(k):
    r = subprocess.run(["defaults", "read", "com.hollowtide.game", "Screenmanager " + k], capture_output=True, text=True)
    return r.stdout.strip() if r.returncode == 0 else None
running = subprocess.run(["pgrep", "-f", "Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide"], capture_output=True).returncode == 0
kw, kh, km = key("Resolution Width"), key("Resolution Height"), key("Fullscreen mode")
if running:
    print(f"wait the game is still open, its keys are written when it quits (now {kw} x {kh} mode {km})")
else:
    ok = km is None or (km == "1" and kw == str(dw))
    bad += not ok
    print(f"{'ok  ' if ok else 'FAIL'} saved window keys for the next launch: {kw} x {kh}, mode {km} (want mode 1 at width {dw}, or none)")
sys.exit(1 if bad else 0)
