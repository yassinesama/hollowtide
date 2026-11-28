"""The proof scenes list themselves (FTT-461, 28 Nov): python3 -I unity/tools/parade_registry.py <command>

A proof scene is registered by ONE line in its own file, unity/Assets/Hollowtide/World/Game/Parade.<Name>.cs, inside the class:

    internal static readonly bool Scene_beltlab = Scene("beltlab", "maps/abbey", "proof", "-", "400", p => p.BeltLabScene());  // why

The five words after the name are the scene's row that parade.sh used to hold by hand:
    map      the map it plays ("maps/test-flat-arena" is what a scene with no special need uses; a trailing * takes what the name's * matched)
    window   -      no window and no graphics, unless the scene takes pictures (then the proof window)
             small  a 960 x 540 window, no frame cap; proof  the standard proof window; video  1280 x 720 at 60 frames
    front    front: when Unity takes the front, the app that was in front gets it back; - otherwise
    limit    seconds before the run is stopped ("-" is the default, 90)
A scene that needs more than a row (extra launch words, a copy of some folder made first) puts that in unity/tools/parade-scenes/<scene>.sh,
which parade.sh reads when it exists. Nothing per scene is left in Parade.cs or parade.sh.

Commands (parade.sh calls the first two):
    table          one line per registered scene: name map window front limit
    function <s>   the C# function the scene runs (what takes_pictures.py and the "parade limit" comment reading start from)
    check          every registration well formed, no scene twice, no function registered twice; exit 1 with the problems
"""
import fnmatch
import glob
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GAME = os.path.join(ROOT, "unity", "Assets", "Hollowtide", "World", "Game")
WINDOWS = {"-", "small", "proof", "video"}
REG = re.compile(r'Scene\("([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", p => p\.(\w+)\(')


def registrations():
    out = []
    for path in sorted(glob.glob(os.path.join(GAME, "Parade*.cs"))):
        for n, line in enumerate(open(path, encoding="utf-8").read().split("\n"), 1):
            if line.lstrip().startswith("internal static readonly bool Scene_"):
                m = REG.search(line)
                out.append((os.path.relpath(path, ROOT), n, m.groups() if m else None, line))
    return out


def check():
    problems, seen, fns = [], {}, {}
    for path, n, g, line in registrations():
        where = f"{path}:{n}"
        if g is None:
            problems.append(f"{where}: not a registration line (see the top of unity/tools/parade_registry.py): {line.strip()[:90]}")
            continue
        name, _, window, front, limit, fn = g
        if window not in WINDOWS:
            problems.append(f"{where}: window {window} is not one of {sorted(WINDOWS)}")
        if front not in ("-", "front"):
            problems.append(f"{where}: front must be - or front, not {front}")
        if limit != "-" and not limit.isdigit():
            problems.append(f"{where}: limit must be - or a number of seconds, not {limit}")
        if name in seen:
            problems.append(f"{where}: scene {name} is also at {seen[name]}")
        seen.setdefault(name, where)
        if not name.replace("-", "").replace("*", "").isalnum():
            problems.append(f"{where}: odd scene name {name}")
        fns.setdefault(fn, []).append(name)
    return problems


def main(argv):
    cmd = argv[1] if len(argv) > 1 else "check"
    if cmd == "table":
        for path, n, g, line in registrations():
            if g:
                print(g[0], g[1], g[2], g[3], g[4])
        return 0
    if cmd == "function":
        rows = [g for path, n, g, line in registrations() if g]
        for g in rows + []:
            if g[0] == argv[2]:
                print(g[5])
                return 0
        for g in rows:   # a pattern name ("edges-*") takes every scene it matches
            if "*" in g[0] and fnmatch.fnmatchcase(argv[2], g[0]):
                print(g[5])
                return 0
        return 1
    if cmd == "check":
        problems = check()
        for p in problems:
            print(p)
        print(f"parade registry: {len(registrations())} scenes, {len(problems)} problems")
        return 1 if problems else 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv))
