"""The barracks balance table (27 Nov, card FTT-333, for the proof of FTT-308): his priced bases on the abbey, a night each, with and without
the barracks, and with no tower at all. Plays each case through `make style-night` (which holds the build lock) with the STYLE_BARRACKS options
(tools/headless/StyleBase.cs), reads its "result:" and "balance:" lines and prints one table row per case.

Usage: python3 -I content/barracks_balance.py [--nights 2,5,8] [--cases 1,2] [--out <markdown file>]
Cases per night: towers alone (STYLE_BARRACKS=0), towers and barracks with the pond's 40 fish a minute, the same with 10 (one fishing machine),
and barracks alone (no tower, 40 fish). The wave of a night is the abbey's own row for it, played on a copy of the abbey that opens at night."""
import json
import os
import re
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
CASES = [("towers alone", {"STYLE_BARRACKS": "0"}),
         ("towers + barracks, 40 fish a min", {"STYLE_BARRACKS": "max", "STYLE_FISH": "40"}),
         ("towers + barracks, 10 fish a min", {"STYLE_BARRACKS": "max", "STYLE_FISH": "10"}),
         ("barracks alone (no tower), 40 fish", {"STYLE_BARRACKS": "max", "STYLE_FISH": "40", "STYLE_NO_TOWERS": "1"})]


def main():
    args = sys.argv[1:]
    nights = [int(n) for n in (args[args.index("--nights") + 1] if "--nights" in args else "2,5,8").split(",")]
    out_path = args[args.index("--out") + 1] if "--out" in args else None
    pick = [int(i) for i in args[args.index("--cases") + 1].split(",")] if "--cases" in args else list(range(len(CASES)))   # indexes into CASES, e.g. --cases 1 for towers + barracks with 40 fish
    work = os.path.join(ROOT, "tmp", "barracks-balance")
    os.makedirs(work, exist_ok=True)
    abbey = json.load(open(os.path.join(HERE, "maps", "abbey.json")))
    abbey.pop("opening", None)
    abbey["opensAtNight"] = True   # the style tool counts nights from a game that opens at night (abbey_ladder.py, measured 19 Nov)
    map_file = os.path.join(work, "abbey-night.json")
    json.dump(abbey, open(map_file, "w"))
    rows = {w["night"]: w for w in abbey["waves"]["nights"]}
    lines = ["| night | case | result | soldiers' life taken | towers' | hero's | soldiers' share | fire at the end | soldiers alive |", "|---|---|---|---|---|---|---|---|---|"]
    for n in nights:
        night = dict(rows[n])
        night.pop("day", None)
        wave = os.path.join(work, f"night{n}.json")
        json.dump(night, open(wave, "w"))
        layout = os.path.join(HERE, "his-bases-priced", f"n{n}.json")
        for label, extra in [CASES[i] for i in pick]:
            while subprocess.run(["bash", os.path.join(ROOT, "tools", "quiet.sh")], capture_output=True).returncode != 0:   # make style-night refuses beside another heavy run (a build, his game): wait for it
                time.sleep(30)
            env = dict(os.environ, **extra)
            run = subprocess.run(["make", "-C", ROOT, "style-night", f"LAYOUT={layout}", f"WAVE={wave}", f"MAPFILE={map_file}"], capture_output=True, text=True, env=env)
            text = run.stdout + run.stderr
            res = re.search(r"^result: (.*?);", text, re.M)
            bal = re.search(r"^balance: life taken off by soldiers (\d+), towers (\d+), hero (\d+)(?:; soldiers' share (\d+)% of those three)?; fire (\d+) of (\d+) at the end; soldiers alive in \d+ barracks: (.*)$", text, re.M)
            if not (res and bal):
                lines.append(f"| {n} | {label} | NO RESULT: {text.strip()[-200:]} |||||||")
            else:
                lines.append(f"| {n} | {label} | {res.group(1)} | {bal.group(1)} | {bal.group(2)} | {bal.group(3)} | {bal.group(4) or '-'}% | {bal.group(5)} of {bal.group(6)} | {bal.group(7)} |")
            print(lines[-1], flush=True)
    table = "\n".join(lines) + "\n"
    if out_path:
        open(out_path, "w").write(table)
        print("wrote " + out_path)


if __name__ == "__main__":
    main()
