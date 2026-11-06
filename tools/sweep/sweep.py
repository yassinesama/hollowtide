#!/usr/bin/env python3
"""Sweep a map's waves with nobody at the controls: fire health at each dawn, for a grid of scenarios, batch sizes and gaps.

Usage: python3 -I -B tools/sweep/sweep.py [--scenarios hold,belt] [--sizes 10] [--gaps 20] [--batches 2,3,4,5,6,7] [--seeds 1,2,3] [--caps 4,0] [--spacings 1,1.5] [--build-from REPO]

A cap is maxAttackersPerEdge on every wall kind, 0 means no cap. A spacing is the sim's CrowdSpacingScale.

Content is copied to a temporary folder, the map's own hold plus what each scenario adds to its prebuilt block, so the
repo is never touched. --build-from builds against another checkout, for when the working tree does not compile.
"""
import argparse
import csv
import json
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DOTNET = os.environ.get("DOTNET", "/Users/yassineboujida/.dotnet/dotnet")
LOG = os.path.expanduser("~/Library/Logs/hollowtide-sweep.log")  # not a temporary folder: those are wiped by a restart
MAP = "mountain-hold"
FORK_A, FORK_B = [1.5, -6.5], [4.5, -6.5]  # on the base's supply line, one row behind the towers
THIRD, FOURTH = [4.5, -4.5], [0.5, -4.5]
CAMP_OUT = [[8.5, -7.5], [7.5, -7.5], [7.5, -6.5]]  # the camp gives west, the grove leaves this way out


def base_belts(third=False):
    """What the player lays first: camp to a fork, the fork to both towers. With a third tower, one more fork on the way."""
    to_a = [FORK_A, [-2.5, -6.5], [-2.5, -4.5]]
    if third:
        return [CAMP_OUT + [FORK_B], [FORK_B, THIRD], [FORK_B, FORK_A], [FORK_A, [1.5, -4.5]], to_a], [FORK_B, FORK_A]
    return [CAMP_OUT + [FORK_A], [FORK_A, [1.5, -4.5]], to_a], [FORK_A]


def tower(pos):
    return {"kind": "arrow_tower", "pos": pos, "rotation": 0}


def plan(hold, name):
    """The map's own hold plus what a player added. A name with Mend means broken edges are rebuilt each dawn."""
    pre = json.loads(json.dumps(hold))
    if name == "hold":
        return pre
    belts, forks = base_belts(third=name.startswith(("t3", "t4")))
    pre["belts"] += belts
    pre["splitters"] += [{"pos": f, "rotation": 0} for f in forks]
    if name.startswith(("t3", "t4")):
        pre["buildings"].append(tower(THIRD))
    if name.startswith("t4"):
        pre["buildings"].append(tower(FOURTH))
        fork = [-0.5, -6.5]
        pre["belts"].remove([FORK_A, [-2.5, -6.5], [-2.5, -4.5]])
        pre["belts"] += [[FORK_A, fork], [fork, [-0.5, -5.5], [0.5, -5.5], FOURTH], [fork, [-2.5, -6.5], [-2.5, -4.5]]]
        pre["splitters"].append({"pos": fork, "rotation": 0})
    return pre


def night_row(night, token, size, gap):
    """A night is batches, or batches x size, or batches x size x gap: 4, 4x20 or 4x20x15. What it leaves out comes from --sizes and --gaps."""
    parts = [int(x) for x in token.split("x")]
    batches, size, gap = (parts + [size, gap][len(parts) - 1:])[:3]
    return {"night": night, "perRift": [{"enemy": "runner", "count": size * batches, "groups": batches, "secondsApart": gap}]}


def numbers(text):
    return [int(x) for x in text.split(",")]


def write_maps(out, a, cap):
    """The content copy, plus one map per cell of the grid, named sweep-t2-s10-g20."""
    source = os.path.join(REPO, "content")
    shutil.copytree(source, out, ignore=shutil.ignore_patterns("__pycache__"))
    with open(os.path.join(out, "buildings.json")) as f:
        buildings = json.load(f)
    for wall in buildings["walls"].values():
        wall["maxAttackersPerEdge"] = cap
    with open(os.path.join(out, "buildings.json"), "w") as f:
        json.dump(buildings, f)
    with open(os.path.join(source, "maps", MAP + ".json")) as f:
        base = json.load(f)
    for name in a.scenarios.split(","):
        for size in numbers(a.sizes):
            for gap in numbers(a.gaps):
                m = json.loads(json.dumps(base))
                m["prebuilt"] = plan(base["prebuilt"], name)
                rows = [night_row(i + 1, token, size, gap) for i, token in enumerate(a.batches.split(","))]
                m["waves"] = {**base["waves"], "nights": rows}
                with open(os.path.join(out, "maps", f"sweep-{name}-s{size:02d}-g{gap:02d}.json"), "w") as f:
                    json.dump(m, f)


def say(line, log):
    """One line on screen and on disk at once. The log is forced to disk line by line, so a machine crash leaves a trace."""
    print(line, flush=True)
    log.write(line + "\n")
    log.flush()
    os.fsync(log.fileno())


def run(project, content, seed, spacing, log):
    """One seed's games, each game reported the moment it ends. A game that started and never reported is the one a crash hit."""
    env = {**os.environ, "SEED": str(seed), "SPACING": spacing}
    p = subprocess.Popen([DOTNET, "run", "--no-build", "-c", "Release", "--project", project, "--", content], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=env)
    nights, fed, name = {}, [], None

    def finish():
        if name:
            say(f"seed {seed} {name[6:]}  " + " ".join(f"{n}:{nights[n]}" for n in sorted(nights)) + f"  fed at each dusk {' '.join(fed)}", log)

    for row in csv.reader(p.stdout):
        if row and row[0] == "start":
            finish()
            name, nights, fed = row[1], {}, []
            say(f"seed {seed} {name[6:]}  started", log)
        elif row and row[0].startswith("sweep-"):
            fed.append(row[7])
            nights[int(row[1])] = "L" if row[8] == "Lost" else f"{row[2]}/{len(row[10].split()) - 1}"
        elif row and row[0] != "map":
            say("  " + ",".join(row), log)
    finish()
    if p.wait() != 0:
        sys.exit(f"the sweep program stopped with code {p.returncode}")


def main():
    p = argparse.ArgumentParser(description="Sweep Mountain hold's waves, headless.")
    p.add_argument("--scenarios", default="hold,belt,beltMend,t3Mend,t4Mend", help="hold is the map untouched, belt adds the camp's belt, t3 and t4 add towers, Mend rebuilds at dawn")
    p.add_argument("--sizes", default="10")
    p.add_argument("--gaps", default="20")
    p.add_argument("--batches", default="2,3,4,5,6,7", help="each night: batches, or batches x size x gap, such as 2,3,4x20x15")
    p.add_argument("--seeds", default="1,2,3")
    p.add_argument("--caps", default="4", help="attackers an edge, 0 for no cap")
    p.add_argument("--spacings", default="1", help="crowd spacing scales")
    p.add_argument("--write-only", help="write the sweep's content to this folder and stop, to load it with check-maps")
    p.add_argument("--log", default=LOG, help="every line is also kept here, forced to disk")
    p.add_argument("--build-from", default=REPO, help="the checkout whose sim is built")
    a = p.parse_args()
    project = os.path.join(a.build_from, "tools", "sweep", "Sweep.csproj")
    if a.write_only:
        write_maps(a.write_only, a, numbers(a.caps)[0])
        return
    subprocess.run([DOTNET, "build", "-c", "Release", "--nologo", "-v", "q", project], check=True, capture_output=True)  # once, so no game pays for a build
    with open(a.log, "a") as log:
        say(f"map {MAP}, each night is fire health at dawn out of 500 / edges broken that night, L is the night it was lost", log)
        for cap in numbers(a.caps):
            for spacing in a.spacings.split(","):
                say(f"cap {cap or 'none'}, spacing {spacing}", log)
                with tempfile.TemporaryDirectory() as tmp:
                    content = os.path.join(tmp, "content")
                    write_maps(content, a, cap)
                    for seed in numbers(a.seeds):
                        run(project, content, seed, spacing, log)


if __name__ == "__main__":
    main()
