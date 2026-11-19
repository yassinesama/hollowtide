#!/usr/bin/env python3
"""Launches the built Mac app hidden (no window, no graphics) for a few seconds and reads its log.

Passes when the log shows the game booting and has no "corrupted", exception or error line.
Usage: python3 -I unity/tools/mac_smoke.py [app path] [seconds]

With --clicks (make mac-clicks): plays the app in a real window with real mouse events instead. A fresh
muted game with no save, then shift-ui's mac_clicks.py: a right click must move the hero, a press must
lay a belt, the 2x button must change the speed. No build counts as reviewable until this passes. It
moves the real cursor, so it refuses to start while someone is using the Mac or the game is open.
Every second of the clicking leaves a picture with the cursor in unity/Logs/clicks, so a fail can be seen.
Exits 0 passed, 1 failed, 2 could not try.
"""
import ctypes
import glob
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import threading
import time

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
clicks = "--clicks" in sys.argv
# 18 Nov (Yassine: two tiers; QUICK is the default for every pass): one window, his abbey, the quick scene (Parade.QuickScene), well
# under a minute. FULL is this script without --quick.
quick = "--quick" in sys.argv
args = [a for a in sys.argv[1:] if a not in ("--clicks", "--quick")]
app = args[0] if len(args) > 0 else os.path.join(here, "build/mac/Hollowtide.app")

# The player's window settings back after every run of this smoke (13 Nov: its 960 x 540 parade window stayed in his keys and his
# next launch booted in it). Saved now, restored at exit once the app has fully quit, read back (window_keys.sh).
import atexit
import tempfile
_keys = tempfile.mkstemp(prefix="hollowtide-winkeys-")[1]
subprocess.run(["bash", os.path.join(here, "tools/window_keys.sh"), "save", _keys])
atexit.register(lambda: subprocess.run(["bash", os.path.join(here, "tools/window_keys.sh"), "restore", _keys]))
seconds = float(args[1]) if len(args) > 1 else 10
binary = os.path.join(app, "Contents/MacOS/Hollowtide")
log = os.path.join(here, "Logs/mac-smoke.log")
CLICKER = os.path.join(here, "Assets/Hollowtide/UI/Check~/mac_clicks.py")
RUNS = os.path.expanduser("~/Library/Logs/hollowtide/runs")
QUIET_SECONDS = 60     # nobody touched the mouse or keyboard for this long
BOOT_SECONDS = 40
SHOTS = os.path.join(here, "Logs/clicks")
SPEED_BUTTON = (0.9075, 0.022)   # the top strip's 2x, as a share of the game's 16:9 picture
TALLEST_TITLE_BAR = 60           # points; more than this means the window is not the 16:9 picture we asked for


# A bad line in any log of the smoke (13 Nov night: a draw step caught its NullReferenceException and logged "step 7 threw" every
# frame of his game): any Exception, anything that threw, any NullReference, caught or not, fails the build.
BAD = r"corrupted|Exception|NullReference|threw|out of bounds|^Error|error CS"


def is_bad(line):
    """BAD, except a parade check that passed (its own words name what it looked for: "0 exceptions or draw steps that threw")."""
    return bool(re.search(BAD, line)) and not re.match(r"parade \S+ .*: ok ", line)


def bad_lines(path):
    """The bad lines of a log (BAD), the first few said."""
    lines = open(path, errors="replace").read().splitlines() if os.path.exists(path) else []
    return [l for l in lines if is_bad(l)]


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


def game_box():
    """The game window on screen as (x, y, width, height) in points, title bar included, or None."""
    told = subprocess.run([sys.executable, "-I", CLICKER, "window"], capture_output=True, text=True)
    found = re.search(r"\('Hollowtide', ([-\d.]+), ([-\d.]+), ([\d.]+), ([\d.]+)\)", told.stdout + told.stderr)
    return tuple(float(n) for n in found.groups()) if found else None


def in_picture(box, share):
    """A share of the game's picture as the share of the whole window mac_clicks.py wants, or None.
    The window's height counts the title bar and the picture sits below it: the bar is what is left
    of the height once the picture, 16:9 at the window's width, is taken out."""
    picture = box[2] * 9 / 16
    bar = box[3] - picture
    if not 0 <= bar <= TALLEST_TITLE_BAR:
        return None
    return share[0], (bar + picture * share[1]) / box[3]


def screen_shots_allowed():
    graphics = ctypes.CDLL("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")
    graphics.CGPreflightScreenCaptureAccess.restype = ctypes.c_bool
    return graphics.CGPreflightScreenCaptureAccess()


class Shots:
    """Takes a picture of the window each second until stopped, named after the step being played."""

    def __init__(self, box):
        os.makedirs(SHOTS, exist_ok=True)
        for old in glob.glob(os.path.join(SHOTS, "*.png")):
            os.remove(old)
        self.box, self.step, self.done, self.count = box, "start", threading.Event(), 0
        self.thread = threading.Thread(target=self.run, daemon=True)
        self.thread.start()

    def run(self):
        area = ",".join(str(round(n)) for n in self.box)
        while not self.done.is_set():
            self.count += 1
            name = os.path.join(SHOTS, f"{self.count:02d}-{self.step}.png")
            subprocess.run(["screencapture", "-x", "-C", "-R", area, name])   # -C draws the cursor
            self.done.wait(1)

    def stop(self):
        self.done.set()
        self.thread.join(timeout=5)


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
    # The app wakes the screen and keeps it on itself (KeepAwake.cs, 13 Nov): no caffeinate beside it, see the kernel lockups.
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
    result = 2
    shots = None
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
        box = game_box()
        spot = in_picture(box, SPEED_BUTTON) if box else None
        if spot is None:
            say(f"the window is not a 16:9 picture under a title bar: {box}, not clicking")
            return 2
        say(f"window {box}, 2x at {spot[0]:.4f} {spot[1]:.4f} of it")
        if not screen_shots_allowed():
            say("no Screen Recording permission: the pictures will show the desktop, not the game")
        shots = Shots(box)
        shots.step = "smoke"
        played = click("smoke")
        if played == 2:
            return 2
        shots.step = "2x"
        sped = click("left", *(str(n) for n in spot)) == 0 and speed_changed(run)
        say("2x button: " + ("SetSpeed in the log" if sped else "NOTHING in the log"))
        time.sleep(2)   # the hero's next line in the log
        text = open(log, errors="replace").read()
        spots = {l for l in text.splitlines() if l.startswith("hero: ")}
        moved = len(spots) > 1
        say(f"hero: {'moved' if moved else 'NEVER MOVED'}, {len(spots)} different spots")
        bad = [l for l in text.splitlines() if is_bad(l)]
        for l in bad[:5]:
            say("  " + l[:200])
        result = 0 if played == 0 and sped and moved and not bad else 1
        return result
    finally:
        if shots:
            shots.stop()
            say(f"{shots.count} pictures in {SHOTS}")
        if alive(pid):
            os.kill(pid, signal.SIGTERM)
        end = time.time() + 5
        while time.time() < end and alive(pid):
            time.sleep(0.2)
        if alive(pid):
            os.kill(pid, signal.SIGKILL)
        say("passed" if result == 0 else "FAILED" if result == 1 else "could not try")


if not os.path.exists(binary):
    say("no app at " + binary)
    sys.exit(1)
# 19 Nov (Yassine: the new buildings show no picture): every content kind has a real icon, or the smoke fails.
if subprocess.run([sys.executable, "-I", os.path.join(here, "tools/icon_check.py")]).returncode != 0:
    say("FAILED: a content kind has no icon or only the ? tile (icon_check.py)")
    sys.exit(1)
if subprocess.run(["bash", os.path.join(os.path.dirname(here), "tools/one-game.sh")]).returncode != 0:
    sys.exit(2)
if clicks:
    sys.exit(play_with_clicks())
say(f"launching {app} hidden for {seconds:.0f}s")
extra = os.environ.get("SMOKE_ARGS", "").split()   # for example SMOKE_ARGS="-map maps/equilibrium.json"
# 19 Nov (the 10 s boot timeouts beside his game, and his "the menu shouldn't load" ): the hidden boot check starts on the small empty
# arena, not mountain hold's 2885 rocks; the maps themselves are proven by the quick scene and the parade.
if "-map" not in extra:
    extra += ["-map", "maps/test-flat-arena"]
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
bad = [l for l in text.splitlines() if is_bad(l)]
booted = "MainBoot" in text or "sounds:" in text or "art table" in text
say(f"log {log}: {len(text.splitlines())} lines, booted {booted}, exited early {early}, {len(bad)} bad lines")
for l in bad[:5]:
    say("  " + l[:200])
if bad or not booted or (early and proc.returncode not in (0, None)):
    say("FAILED")
    sys.exit(1)


# The world drawn, not black (15 Nov: three shaders failed to compile, the build "passed" and drew the whole world black; a failed shader
# throws nothing). The game measures the middle of its own picture in the windowed parade run (brightcheck=1), average brightness 0 to
# 255, over a floor: a day of green ground measured 158 (closeshots), the black world 70 (lookshots, 15 Nov).
WORLD_BRIGHTNESS_FLOOR = 100
# The main base's share of its own check picture (16 Nov): a building drawn fills far more than this; the gates and plinth alone, or nothing, less.
BASE_DRAWN_FLOOR = 8


def parade_seconds():
    """12 Nov: the hidden run above has no graphics, so nothing is drawn and a draw that throws every frame passed it (the
    crossbow material blanked the crowd, the hero and the units). Now a real small window, opened behind the others and never
    focused, muted: one of every enemy kind (parade=1, baked, live and bosses), the hero and one unit of each kind, close to the
    camera, for PARADE_SECONDS. Any exception line fails it. The seed of make parade."""
    plog = os.path.join(here, "Logs/mac-smoke-parade.log")
    if os.path.exists(plog):
        os.remove(plog)
    # The app wakes the screen and keeps it on itself (KeepAwake.cs, 13 Nov): no caffeinate beside it, see the kernel lockups.
    # Never takes the focus (Yassine, 11 and 12 Nov): Unity may still bring itself to the front, so whatever was in front
    # gets it straight back, every half second while the stage runs.
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    subprocess.run(["open", "-g", "-n", app, "--args", "-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                    "-ApplePersistenceIgnoreState", "YES", "-logFile", plog, "-switch", "map=maps/valley", "-switch", "reveal=1",
                    "-switch", "parade=1", "-switch", "spawnat=-21_-34", "-switch", "camera=0_-30_45",
                    "-switch", "unit=archer_1", "-switch", "unit=knight_1", "-switch", "unit=pyromancer_1", "-switch", "brightcheck=1"])
    pid = game_pid()
    if pid is None:
        say("parade: the game did not start")
        return 1
    try:
        end = time.time() + PARADE_SECONDS
        while time.time() < end:
            if front:
                now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                     capture_output=True, text=True).stdout.strip()
                if now == str(pid):
                    subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
            time.sleep(0.5)
    finally:
        if alive(pid):
            os.kill(pid, signal.SIGTERM)
        end = time.time() + 5
        while time.time() < end and alive(pid):
            time.sleep(0.2)
        if alive(pid):
            os.kill(pid, signal.SIGKILL)
    ptext = open(plog, errors="replace").read() if os.path.exists(plog) else ""
    # The world drawn, not black (the game measures the middle of its own picture, brightcheck=1; see WORLD_BRIGHTNESS_FLOOR).
    m = re.search(r"world brightness: (\d+)", ptext)
    if not m:
        say("world brightness: FAIL, no measure in the log")
        bright_ok = False
    else:
        bright_ok = int(m.group(1)) >= WORLD_BRIGHTNESS_FLOOR
        say(f"world brightness: {'ok' if bright_ok else 'FAIL, the world looks black'}, {m.group(1)} (floor {WORLD_BRIGHTNESS_FLOOR})")
    # 16 Nov: the main base's building really drawn (its own camera, the picture with the base on and off; brightness missed it once).
    mb = re.search(r"base drawn: (\d+)% of the picture changes \(([^)]*)\)", ptext)
    base_ok = bool(mb) and int(mb.group(1)) >= BASE_DRAWN_FLOOR
    say(f"base drawn: {'ok' if base_ok else 'FAIL'}, " + (f"{mb.group(1)}% of its picture changes with it ({mb.group(2)}, floor {BASE_DRAWN_FLOOR}%)" if mb else "no measure in the log"))
    bright_ok = bright_ok and base_ok
    lines = ptext.splitlines()
    pbad = [l for l in lines if is_bad(l) or re.search(r"is not instanced|crowd bake:", l)]
    kinds = sum(1 for l in lines if l.startswith("parade ") and l.endswith(": ok"))
    tried = sum(1 for l in lines if l.startswith("parade "))
    say(f"parade: log {plog}: {len(lines)} lines, {kinds} of {tried} enemy kinds stood up, {len(pbad)} bad lines")
    for l in pbad[:5]:
        say("  " + l[:200])
    return 1 if pbad or tried == 0 or not bright_ok else 0


def save_check():
    """13 Nov: the quit save threw in every IL2CPP build (the linker stripped what the state save reads by reflection) and no
    check caught it. The app, with no window, writes a game state at tick 0, 300 and 1200 and reads each back (-savecheck);
    every line must say ok."""
    slog = os.path.join(here, "Logs/mac-smoke-save.log")
    if os.path.exists(slog):
        os.remove(slog)
    subprocess.run(["open", "-g", "-n", app, "--args", "-batchmode", "-nographics", "-mute", "-ApplePersistenceIgnoreState", "YES",
                    "-logFile", slog, "-savecheck"])
    pid = game_pid()
    if pid is None:
        say("save check: the game did not start")
        return 1
    end = time.time() + 180
    while time.time() < end and alive(pid):
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("save check: stopped after 120 s")
        return 1
    lines = [l for l in open(slog, errors="replace").read().splitlines() if l.startswith("savecheck:")] if os.path.exists(slog) else []
    for l in lines:
        say("save check: " + l[len("savecheck: "):][:200])
    sbad = bad_lines(slog)
    for l in sbad[:5]:
        say("save check bad line: " + l[:200])
    return 0 if any(l == "savecheck: done, 0 failed" for l in lines) and not sbad else 1


def resume_check():
    """14 Nov: his valley Continue threw after the state loaded and no check had ever resumed a save in the app. -resumecheck, on
    a save file of its own (never his): a bot game saved, offered, continued by the state and drawn 200 ticks; then a save of
    another sim must be deleted with no Continue. Hidden, no graphics, muted."""
    clog = os.path.join(here, "Logs/mac-smoke-resume.log")
    if os.path.exists(clog):
        os.remove(clog)
    subprocess.run(["open", "-g", "-n", app, "--args", "-batchmode", "-nographics", "-mute", "-ApplePersistenceIgnoreState", "YES",
                    "-logFile", clog, "-resumecheck"])
    pid = game_pid()
    if pid is None:
        say("resume check: the game did not start")
        return 1
    end = time.time() + 240
    while time.time() < end and alive(pid):
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("resume check: stopped after 240 s")
        return 1
    lines = [l for l in open(clog, errors="replace").read().splitlines() if l.startswith("resumecheck:")] if os.path.exists(clog) else []
    for l in lines:
        say("resume check: " + l[len("resumecheck: "):][:300])
    cbad = bad_lines(clog)
    for l in cbad[:5]:
        say("resume check bad line: " + l[:200])
    return 0 if any(l == "resumecheck: done, 0 failed" for l in lines) and not cbad else 1


def perf_check():
    """14 Nov, Yassine: memory and cpu logs always on. Parade scene "perf" on the flat arena, hidden: after 40 s the run's perf.jsonl has its
    header, 6 samples or more with every field, a memory sample, parts under the frame; Player.log has its perf lines; the UI's numbers are
    filled. The last sample is printed."""
    plog = os.path.join(here, "Logs/mac-smoke-perf.log")
    if os.path.exists(plog):
        os.remove(plog)
    subprocess.run(["open", "-g", "-n", app, "--args", "-batchmode", "-nographics", "-mute", "-ApplePersistenceIgnoreState", "YES",
                    "-logFile", plog, "-map", "maps/test-flat-arena", "-parade", "perf"])
    pid = game_pid()
    if pid is None:
        say("perf: the game did not start")
        return 1
    end = time.time() + 120
    while time.time() < end and alive(pid):
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("perf: stopped after 120 s")
        return 1
    lines = open(plog, errors="replace").read().splitlines() if os.path.exists(plog) else []
    for l in lines:
        if l.startswith("parade perf"):
            say("perf: " + l[:400])
    pbad = bad_lines(plog)
    for l in pbad[:5]:
        say("perf bad line: " + l[:200])
    return 0 if any(re.match(r"parade perf: \d+ checks, 0 failed", l) for l in lines) and not pbad else 1


def restart_check():
    """13 Nov night: the world kept two landing lights across a new run after they were destroyed with the first, and every frame
    of his game threw in the draw (ShowFlashes, 152400 times by night 6). This smoke never started a second run, so it never saw it.
    The parade scene "restart" (Parade.RestartScene) plays, starts a new run, plays again; it fails on any draw step that throws.
    Hidden, no graphics, muted."""
    rlog = os.path.join(here, "Logs/mac-smoke-restart.log")
    if os.path.exists(rlog):
        os.remove(rlog)
    subprocess.run(["open", "-g", "-n", app, "--args", "-batchmode", "-nographics", "-mute", "-ApplePersistenceIgnoreState", "YES",
                    "-logFile", rlog, "-map", "maps/test-flat-arena", "-parade", "restart"])
    pid = game_pid()
    if pid is None:
        say("restart: the game did not start")
        return 1
    end = time.time() + 90
    while time.time() < end and alive(pid):
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("restart: stopped after 90 s")
        return 1
    lines = open(rlog, errors="replace").read().splitlines() if os.path.exists(rlog) else []
    for l in lines:
        if l.startswith("parade restart") and ("FAIL" in l or "checks" in l):
            say("restart: " + l[:240])
    rbad = bad_lines(rlog)
    for l in rbad[:5]:
        say("restart bad line: " + l[:200])
    return 0 if any(re.match(r"parade restart: \d+ checks, 0 failed", l) for l in lines) and not rbad else 1


def drag_check():
    """13 Nov night: in his game every belt drag reached the sim as a straight two point line, while ui's bend test passed on the
    fake game. Parade scene "beltdrag" on the belt lab drives the UI's scripted mouse on the real bridge: press, 4 tiles east,
    3 north, release, from a mine and from open ground; each must reach the sim as 3 points and be built with its corner. A real
    window (the UI needs one), 960 x 540, behind the others and muted; focus handed straight back."""
    dlog = os.path.join(here, "Logs/mac-smoke-drag.log")
    if os.path.exists(dlog):
        os.remove(dlog)
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    subprocess.run(["open", "-g", "-n", app, "--args", "-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                    "-ApplePersistenceIgnoreState", "YES", "-logFile", dlog, "-map", "maps/test-belt-lab", "-parade", "beltdrag"])
    pid = game_pid()
    if pid is None:
        say("drag: the game did not start")
        return 1
    end = time.time() + 300   # 14 Nov: his three gestures each replay his valley game up to their tick
    while time.time() < end and alive(pid):
        if front:
            now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                 capture_output=True, text=True).stdout.strip()
            if now == str(pid):
                subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("drag: stopped after 300 s")
        return 1
    lines = open(dlog, errors="replace").read().splitlines() if os.path.exists(dlog) else []
    for l in lines:
        if l.startswith("parade beltdrag") or l.startswith("ui: belt sent with"):   # WAITING lines too: never read as a pass
            say("drag: " + l[:260])
    dbad = bad_lines(dlog)
    for l in dbad[:5]:
        say("drag bad line: " + l[:200])
    return 0 if any(re.match(r"parade beltdrag: \d+ checks, 0 failed", l) for l in lines) and not dbad else 1


def leak_check():
    """14 Nov evening: renderers and materials piled up over his day 5 (3417 renderers, 1094 Glow materials). Parade "leaks": the belt
    lab factory, then 3 minutes at 3x with the pointer over the buildings; the counts may not keep growing. A muted window behind the others."""
    llog = os.path.join(here, "Logs/mac-smoke-leaks.log")
    if os.path.exists(llog):
        os.remove(llog)
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    subprocess.run(["open", "-g", "-n", app, "--args", "-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                    "-ApplePersistenceIgnoreState", "YES", "-logFile", llog, "-map", "maps/test-belt-lab", "-parade", "leaks"])
    pid = game_pid()
    if pid is None:
        say("leaks: the game did not start")
        return 1
    end = time.time() + 480   # the belt lab factory (up to 4 min), then 3 minutes counted
    while time.time() < end and alive(pid):
        if front:
            now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                 capture_output=True, text=True).stdout.strip()
            if now == str(pid):
                subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("leaks: stopped after 480 s")
        return 1
    lines = open(llog, errors="replace").read().splitlines() if os.path.exists(llog) else []
    for l in lines:
        if l.startswith("parade leaks count") or "pile up" in l or re.match(r"parade leaks: \d+ checks", l):
            say("leaks: " + l[:260])
    lbad = bad_lines(llog)
    for l in lbad[:5]:
        say("leaks bad line: " + l[:200])
    return 0 if any(re.match(r"parade leaks: \d+ checks, 0 failed", l) for l in lines) and not lbad else 1


def replay_copy():
    """A copy of content/maps with a live/ folder beside it under Logs, so the replay stage changes its wave there, never in the repo."""
    root = os.path.abspath(os.path.join(here, ".."))
    copy = os.path.join(here, "Logs/smoke-data/replayloop-repo")
    if os.path.isdir(copy):
        shutil.rmtree(copy)
    os.makedirs(os.path.join(copy, "content/maps"))
    os.makedirs(os.path.join(copy, "live"))
    for f in glob.glob(os.path.join(root, "content/maps/*.json")):
        shutil.copy(f, os.path.join(copy, "content/maps"))
    return os.path.join(copy, "content/maps")


def replay_check():
    """16 Nov (design): Replay this night gates the stamp, since he uses it. Parade "replayloop" on the abbey from a copy of the repo's
    maps: night 1 to its dawn, its row changed, retry_night through live/command.json as the page sends it, then a second attempt with
    the new wave, its results row and the end of night panel. A muted window behind the others."""
    rlog = os.path.join(here, "Logs/mac-smoke-replay.log")
    if os.path.exists(rlog):
        os.remove(rlog)
    maps = replay_copy()
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    subprocess.run(["open", "-g", "-n", app, "--args", "-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                    "-ApplePersistenceIgnoreState", "YES", "-logFile", rlog, "-map", "maps/abbey", "-repomaps", maps, "-parade", "replayloop"])
    pid = game_pid()
    if pid is None:
        say("replay: the game did not start")
        return 1
    end = time.time() + 720
    while time.time() < end and alive(pid):
        if front:
            now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                 capture_output=True, text=True).stdout.strip()
            if now == str(pid):
                subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("replay: stopped after 720 s")
        return 1
    lines = open(rlog, errors="replace").read().splitlines() if os.path.exists(rlog) else []
    for l in lines:
        if l.startswith("parade replayloop") and (" FAIL " in l or "checks," in l) or l.startswith("live link: retry") or "night trials view" in l:
            say("replay: " + l[:300])
    rbad = bad_lines(rlog)
    for l in rbad[:5]:
        say("replay bad line: " + l[:200])
    return 0 if any(re.match(r"parade replayloop: \d+ checks, 0 failed", l) for l in lines) and not rbad else 1


def bar_check():
    """17 Nov (design, Yassine: "where are the other towers"): every level 1 building of content sits in a bar group other than Tools,
    and the bar's Towers and Refine groups open on the abbey. Parade "barshots", a muted window behind the others."""
    blog = os.path.join(here, "Logs/mac-smoke-bar.log")
    if os.path.exists(blog):
        os.remove(blog)
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    subprocess.run(["open", "-g", "-n", app, "--args", "-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540",
                    "-ApplePersistenceIgnoreState", "YES", "-logFile", blog, "-map", "maps/abbey", "-parade", "barshots"])
    pid = game_pid()
    if pid is None:
        say("bar: the game did not start")
        return 1
    end = time.time() + 300   # 17 Nov: the catapult, the volley and every enemy kind's death added
    while time.time() < end and alive(pid):
        if front:
            now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                 capture_output=True, text=True).stdout.strip()
            if now == str(pid):
                subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
        time.sleep(0.5)
    if alive(pid):
        os.kill(pid, signal.SIGKILL)
        say("bar: stopped after 300 s")
        return 1
    lines = open(blog, errors="replace").read().splitlines() if os.path.exists(blog) else []
    for l in lines:
        if l.startswith("parade barshots") and (" FAIL " in l or "checks," in l or "groups:" in l):
            say("bar: " + l[:300])
    bbad = bad_lines(blog)
    for l in bbad[:5]:
        say("bar bad line: " + l[:200])
    return 0 if any(re.match(r"parade barshots: \d+ checks, 0 failed", l) for l in lines) and not bbad else 1


PARADE_SECONDS = 20   # 15 Nov: 12 to 20, so the world brightness measure (8 s after start) lands inside it
PARALLEL = int(os.environ.get("PARALLEL", "1") or "1")


# ---------- PARALLEL=2 (14 Nov evening, Yassine: the window stages side by side; opt in, the one-at-a-time run stays the default) ----------
# The 6 Nov crash report showed one copy and the display off (a WindowServer watchdog), so two copies were never proven to be the cause.
# Precautions from shift-game-design: at most PARALLEL copies (2, then 3 after two clean runs); small windows, never full screen; each
# copy started 5 s after the previous; its own log file and its own data folder (-datadir: saves, replays, run logs); copies ended one at
# a time, a few seconds apart, never killed together; after the pool, any new WindowServer or panic report fails the smoke loudly. The
# measuring stage (perf) runs alone after the pool. The app keeps the screen awake itself (KeepAwake), no caffeinate beside it.
WINDOW = ["-mute", "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540", "-fps", "30", "-ApplePersistenceIgnoreState", "YES"]   # 18 Nov: capped at 30 fps (his Mac froze at 23:29)
HIDDEN = ["-batchmode", "-nographics", "-mute", "-ApplePersistenceIgnoreState", "YES"]


def scene_result(name):
    """A parade scene's verdict from its log: its summary line says N checks, 0 failed, and no bad line."""
    def read(lines):
        said = [l for l in lines if l.startswith(f"parade {name}") and (" FAIL " in l or "checks," in l or "WAITING" in l or " count at " in l)]
        ok = any(re.match(rf"parade {name}: \d+ checks, 0 failed", l) for l in lines)
        return ok, said
    return read


def done_line(prefix):
    def read(lines):
        said = [l for l in lines if l.startswith(prefix)]
        return any(l == prefix + " done, 0 failed" for l in lines), said
    return read


def enemy_parade(lines):
    pb = [l for l in lines if re.search(r"is not instanced|crowd bake:", l)]
    kinds = sum(1 for l in lines if l.startswith("parade ") and l.endswith(": ok"))
    tried = sum(1 for l in lines if l.startswith("parade "))
    return tried > 0 and not pb and kinds == tried, [f"{kinds} of {tried} enemy kinds stood up"] + pb[:3]


# name, the app's arguments, windowed, seconds allowed (the parade stage is stopped at its time, not judged by exit), reader
POOL = [
    ("parade", ["-switch", "map=maps/valley", "-switch", "reveal=1", "-switch", "parade=1", "-switch", "spawnat=-21_-34", "-switch", "camera=0_-30_45",
                "-switch", "unit=archer_1", "-switch", "unit=knight_1", "-switch", "unit=pyromancer_1"], True, PARADE_SECONDS, enemy_parade),
    ("save", ["-savecheck"], False, 120, done_line("savecheck:")),
    ("resume", ["-resumecheck"], False, 240, done_line("resumecheck:")),
    ("restart", ["-map", "maps/test-flat-arena", "-parade", "restart"], False, 90, scene_result("restart")),
    ("drag", ["-map", "maps/test-belt-lab", "-parade", "beltdrag"], True, 300, scene_result("beltdrag")),
    ("leaks", ["-map", "maps/test-belt-lab", "-parade", "leaks"], True, 480, scene_result("leaks")),
]


def crash_reports():
    found = set()
    for pattern in ("/Library/Logs/DiagnosticReports/.WindowServer-*.ips", "/Library/Logs/DiagnosticReports/WindowServer-*.ips",
                    "/Library/Logs/DiagnosticReports/panic-full-*", os.path.expanduser("~/Library/Logs/DiagnosticReports/Hollowtide-*.ips")):
        found.update(glob.glob(pattern))
    return found


def run_pool(stages, width):
    """The stages, at most width copies at once, started 5 s apart; each stopped at its time if still up; ended one at a time."""
    data = os.path.join(here, "Logs/smoke-data")
    front = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true'],
                           capture_output=True, text=True).stdout.strip()
    waiting, running, results = list(stages), [], {}
    last_start = 0.0
    while waiting or running:
        if waiting and len(running) < width and time.time() - last_start >= 5:
            name, extra, windowed, limit, reader = waiting.pop(0)
            slog = os.path.join(here, f"Logs/mac-smoke-{name}.log")
            if os.path.exists(slog):
                os.remove(slog)
            folder = os.path.join(data, name)
            os.makedirs(folder, exist_ok=True)
            proc = subprocess.Popen([binary] + (WINDOW if windowed else HIDDEN) + ["-logFile", slog, "-datadir", folder] + extra, start_new_session=True)
            running.append((name, proc, time.time() + limit, slog, reader, windowed))
            last_start = time.time()
            say(f"pool: {name} started (pid {proc.pid}, {len(running)} running)")
        # Whatever was in front gets the focus back from any copy.
        if front and any(r[5] for r in running):
            now = subprocess.run(["osascript", "-e", 'tell application "System Events" to get the unix id of first process whose frontmost is true'],
                                 capture_output=True, text=True).stdout.strip()
            if now in [str(r[1].pid) for r in running]:
                subprocess.run(["osascript", "-e", f'tell application id "{front}" to activate'], capture_output=True)
        for r in list(running):
            name, proc, until, slog, reader, windowed = r
            over = time.time() > until
            if proc.poll() is None and not over:
                continue
            if proc.poll() is None:
                # One at a time: asked to quit, given 5 s, only then killed; the next one waits for this one.
                proc.terminate()
                try:
                    proc.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    proc.kill()
                    proc.wait()
                time.sleep(2)
            running.remove(r)
            lines = open(slog, errors="replace").read().splitlines() if os.path.exists(slog) else []
            ok, said = reader(lines)
            sbad = [l for l in lines if is_bad(l)]
            stopped = over and name != "parade"
            results[name] = ok and not sbad and not stopped
            say(f"pool: {name} {'passed' if results[name] else 'FAILED'}{' (stopped at its time limit)' if stopped else ''}")
            for l in said[-12:]:
                say(f"  {name}: {l[:260]}")
            for l in sbad[:5]:
                say(f"  {name} bad line: {l[:200]}")
        time.sleep(0.5)
    return results


if quick:
    began = time.time()
    reports_before = crash_reports()
    say("quick: one window, maps/abbey, the quick scene")
    results = run_pool([("quick", ["-map", "maps/abbey", "-parade", "quick"], True, 90, scene_result("quick"))], 1)
    if crash_reports() - reports_before:
        say("FAILED LOUDLY: a new crash or WindowServer report appeared during the quick run")
        sys.exit(1)
    ok = all(results.values()) and len(results) > 0
    say(f"quick {'passed' if ok else 'FAILED'} in {time.time() - began:.0f} s")
    sys.exit(0 if ok else 1)
if PARALLEL >= 2:
    width = min(PARALLEL, 3)
    began = time.time()
    reports_before = crash_reports()
    say(f"pool of {width} copies side by side: {', '.join(s[0] for s in POOL)}")
    results = run_pool(POOL, width)
    new_reports = crash_reports() - reports_before
    if new_reports:
        say("FAILED LOUDLY: a new crash or WindowServer report appeared during the side by side run: " + ", ".join(sorted(new_reports)))
        sys.exit(1)
    say(f"pool done in {time.time() - began:.0f} s: " + ", ".join(f"{k} {'ok' if v else 'FAIL'}" for k, v in results.items()))
    # The measuring stage alone, nothing else running.
    perf_ok = perf_check() == 0
    perf_ok = replay_check() == 0 and perf_ok   # Replay this night gates the stamp (16 Nov)
    perf_ok = bar_check() == 0 and perf_ok   # every level 1 building outside Tools (17 Nov)
    say(f"whole smoke {time.time() - began:.0f} s after the boot run")
    if not all(results.values()) or not perf_ok:
        say("FAILED")
        sys.exit(1)
    say("passed")
    sys.exit(0)

if parade_seconds() != 0:
    say("FAILED")
    sys.exit(1)
if save_check() != 0:
    say("FAILED")
    sys.exit(1)
if resume_check() != 0:
    say("FAILED")
    sys.exit(1)
if perf_check() != 0:
    say("FAILED")
    sys.exit(1)
if restart_check() != 0:
    say("FAILED")
    sys.exit(1)
if drag_check() != 0:
    say("FAILED")
    sys.exit(1)
if leak_check() != 0:
    say("FAILED")
    sys.exit(1)
if replay_check() != 0:
    say("FAILED")
    sys.exit(1)
if bar_check() != 0:
    say("FAILED")
    sys.exit(1)
say("passed")
