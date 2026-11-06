#!/usr/bin/env python3
"""Sweep a map's waves with nobody at the controls: fire health at each dawn, for a grid of towers, batch sizes and gaps.

Usage: python3 -I -B tools/sweep/sweep.py [--towers 1,2,3] [--sizes 10] [--gaps 20] [--batches 2,3,4,5,6,7] [--seeds 1,2,3] [--caps 4,0] [--spacings 1,1.5] [--build-from REPO]

A cap is maxAttackersPerEdge on every wall kind, 0 means no cap. A spacing is the sim's CrowdSpacingScale.

Content is copied to a temporary folder, with towers, camps and a wooden wall laid on as the map's prebuilt block, so
the repo is never touched. --build-from builds against another checkout, for when the working tree does not compile.
"""
import argparse
import csv
import io
import json
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DOTNET = os.environ.get("DOTNET", "/Users/yassineboujida/.dotnet/dotnet")
MAP = "mountain-hold"
W_CAMP, E_CAMP = [-9.5, -13.5], [10.5, -13.5]  # the middle tree of the two groves south of the neck
A, B, C = [-4.5, -7.5], [4.5, -7.5], [0.5, -7.5]  # the towers, one row behind the wall
FORK = [-6.5, -7.5]


def prebuilt(towers):
    """Mountain hold's base: each tower fed by a camp, the third by a fork, a wooden wall across the neck. A camp gives
    from its south side, so rotation 180 sends the wood north."""
    b = [{"kind": "lumber_camp", "pos": W_CAMP, "rotation": 180}, {"kind": "arrow_tower", "pos": A, "rotation": 0}]
    forks = []
    belts = [[W_CAMP, [-9.5, -12.5], [-8.5, -12.5], [-8.5, -7.5], A]]
    if towers >= 2:
        b += [{"kind": "lumber_camp", "pos": E_CAMP, "rotation": 180}, {"kind": "arrow_tower", "pos": B, "rotation": 0}]
        belts.append([E_CAMP, [10.5, -12.5], [9.5, -12.5], [9.5, -7.5], B])
    if towers >= 3:
        b.append({"kind": "arrow_tower", "pos": C, "rotation": 0})
        forks.append({"pos": FORK, "rotation": 0})
        belts[0] = [W_CAMP, [-9.5, -12.5], [-8.5, -12.5], [-8.5, -7.5], FORK]
        belts += [[FORK, A], [FORK, [-6.5, -8.5], [0.5, -8.5], C]]
    return {"buildings": b, "splitters": forks, "belts": belts, "walls": [{"from": [-12, -6], "to": [12, -6], "kind": "palisade"}]}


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
    for towers in numbers(a.towers):
        for size in numbers(a.sizes):
            for gap in numbers(a.gaps):
                m = json.loads(json.dumps(base))
                m["prebuilt"] = prebuilt(towers)
                rows = [{"night": i + 1, "perRift": [{"enemy": "runner", "count": size * k, "groups": k, "secondsApart": gap}]} for i, k in enumerate(numbers(a.batches))]
                m["waves"] = {"nights": rows}
                with open(os.path.join(out, "maps", f"sweep-t{towers}-s{size:02d}-g{gap:02d}.json"), "w") as f:
                    json.dump(m, f)


def run(project, content, seed, spacing):
    env = {**os.environ, "SEED": str(seed), "SPACING": spacing}
    r = subprocess.run([DOTNET, "run", "-c", "Release", "--project", project, "--", content], capture_output=True, text=True, env=env)
    if r.returncode != 0:
        sys.exit(r.stdout[-2000:] + r.stderr[-2000:])
    return r.stdout


def main():
    p = argparse.ArgumentParser(description="Sweep Mountain hold's waves, headless.")
    p.add_argument("--towers", default="1,2,3")
    p.add_argument("--sizes", default="10")
    p.add_argument("--gaps", default="20")
    p.add_argument("--batches", default="2,3,4,5,6,7", help="batches on each night")
    p.add_argument("--seeds", default="1,2,3")
    p.add_argument("--caps", default="4", help="attackers an edge, 0 for no cap")
    p.add_argument("--spacings", default="1", help="crowd spacing scales")
    p.add_argument("--build-from", default=REPO, help="the checkout whose sim is built")
    a = p.parse_args()
    project = os.path.join(a.build_from, "tools", "sweep", "Sweep.csproj")
    print(f"map {MAP}, each night is fire health at dawn out of 500 / edges broken that night, L is the night it was lost")
    for cap in numbers(a.caps):
        for spacing in a.spacings.split(","):
            print(f"cap {cap or 'none'}, spacing {spacing}")
            with tempfile.TemporaryDirectory() as tmp:
                content = os.path.join(tmp, "content")
                write_maps(content, a, cap)
                for seed in numbers(a.seeds):
                    runs = {}
                    for row in csv.reader(io.StringIO(run(project, content, seed, spacing))):
                        if row and row[0].startswith("sweep-"):
                            broken = len(row[10].split()) - 1
                            runs.setdefault(row[0], {})[int(row[1])] = "L" if row[8] == "Lost" else f"{row[2]}/{broken}"
                        elif row and row[0] != "map":
                            print("  " + ",".join(row))
                    for name, nights in runs.items():
                        print(f"seed {seed} {name[6:]}  " + " ".join(f"{n}:{nights[n]}" for n in sorted(nights)))


if __name__ == "__main__":
    main()
