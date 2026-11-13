#!/usr/bin/env python3
"""Does a .NET runtime switch make headless round like the app? For each switch: one game to tick 600 with the movers dump, diffed against
the app's dump line by line, then the same game played to its end, timed (the speed cost of the switch).

usage: fma_switch_test.py <headless dll> <content dir> <app movers dump> <work dir> [personality map seed]
"""
import os
import subprocess
import sys

SWITCHES = [
    ("none", {}),
    ("DOTNET_EnableArm64AdvSimd=0", {"DOTNET_EnableArm64AdvSimd": "0"}),
    ("DOTNET_EnableFMA=0", {"DOTNET_EnableFMA": "0"}),
    ("DOTNET_EnableHWIntrinsic=0", {"DOTNET_EnableHWIntrinsic": "0"}),
]


def run(dll, content, work, name, env, who, mapname, seed, upto):
    log = os.path.join(work, f"{name.replace('=', '_')}.log")
    for f in (log, log + ".movers.txt"):
        if os.path.exists(f):
            os.remove(f)
    args = ["/Users/yassineboujida/.dotnet/dotnet", dll, "tournament", "--content", content, "--family", "2", "--personalities", who,
            "--maps", mapname, "--seeds", str(seed), "--threads", "1", "--log-commands", log, "--out", "switch-" + name.replace("=", "_")]
    if upto:
        args += ["--nights", "1", "--movers-up-to", str(upto)]
    out = subprocess.run(args, capture_output=True, text=True, env={**os.environ, **env}).stdout
    import json
    import re
    written = re.search(r"written to (\S+)", out).group(1)
    game = json.loads(open(os.path.join(written, "games.jsonl")).readline())
    return log + ".movers.txt", game["ticks"], game["computer_seconds"]


def first_difference(a, b):
    with open(a) as fa, open(b) as fb:
        la, lb = fa.readlines(), fb.readlines()
    for i, (x, y) in enumerate(zip(la, lb)):
        if x != y:
            return i, x.strip(), y.strip(), len(la), len(lb)
    return None, None, None, len(la), len(lb)


def main():
    dll, content, app_dump, work = sys.argv[1:5]
    who, mapname, seed = (sys.argv[5], sys.argv[6], int(sys.argv[7])) if len(sys.argv) > 7 else ("yassine", "valley", 1)
    os.makedirs(work, exist_ok=True)
    for name, env in SWITCHES:
        dump, _, _ = run(dll, content, work, name, env, who, mapname, seed, 600)
        i, x, y, na, nb = first_difference(app_dump, dump)
        same = "every line matches the app" if i is None and na == nb else f"first difference at line {i}: app '{x}' headless '{y}'"
        _, ticks, seconds = run(dll, content, work, name, env, who, mapname, seed, 0)
        print(f"{name:32} ticks 1-600: {same}; full game {ticks} ticks in {seconds:.1f} s, {ticks / seconds:.0f} ticks a second", flush=True)


if __name__ == "__main__":
    main()
