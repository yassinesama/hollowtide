#!/usr/bin/env python3
"""Plays the app's recorded bot games again headless and compares them, game by game.

usage: engine_proof.py <app games json> <headless dll> <content dir> <work dir>
The app's file (world's replays-all.json) lists each game: personality, map, seed, nights, end tick, end hash, its command log and its state hash
every 600 ticks. Each game is played by the headless build with the same options (tournament --family 2, one game, --hash-every 600,
--log-commands), then: the night and end tick on each engine, the first 600-tick hash that differs, and the first command that differs.
"""
import json
import os
import re
import subprocess
import sys


def first_command_difference(app_log, headless_log):
    """The tick of the first command line that differs (floats compared to 4 decimals, since the two runtimes print them differently)."""
    def norm(line):
        return re.sub(r"-?\d+\.\d+", lambda m: f"{float(m.group(0)):.4f}", line.strip())
    with open(app_log) as a, open(headless_log) as b:
        la, lb = a.readlines()[1:], b.readlines()[1:]          # the first line is each one's header
    for x, y in zip(la, lb):
        if norm(x) != norm(y):
            return json.loads(x).get("tick", -1)
    return -1 if len(la) == len(lb) else min(len(la), len(lb))


def main():
    app_file, dll, content, work = sys.argv[1:5]
    os.makedirs(work, exist_ok=True)
    app = json.load(open(app_file))
    rows = []
    for g in app["games"]:
        if g.get("sim") is None:
            continue
        who, mapname, seed = g["personality"], os.path.basename(g["map"]), g["seed"]
        log = os.path.join(work, f"{who}-{mapname}-{seed}.log")
        out = subprocess.run(["/Users/yassineboujida/.dotnet/dotnet", dll, "tournament", "--content", content, "--family", "2",
                              "--personalities", who, "--maps", mapname, "--seeds", str(seed), "--threads", "1",
                              "--hash-every", "600", "--log-commands", log, "--out", f"proof-{who}-{mapname}-{seed}"],
                             capture_output=True, text=True)
        hashes = dict(re.findall(r"^hash tick (\d+) ([0-9a-f]{16})$", out.stdout, re.M))
        written = re.search(r"written to (\S+)", out.stdout).group(1)
        game = json.loads(open(os.path.join(written, "games.jsonl")).readline())
        first_hash = -1
        for tick in sorted(g["hash_every_600"], key=int):
            if hashes.get(tick) != g["hash_every_600"][tick]:
                first_hash = int(tick)
                break
        first_cmd = first_command_difference(g["log"], log) if os.path.exists(g["log"]) else -2
        rows.append((g["id"], g["nights"], g["end_tick"], game["last_night"], game["ticks"], first_hash, first_cmd))
        print(f"{g['id']:24} app night {g['nights']} tick {g['end_tick']:6} | headless night {game['last_night']} tick {game['ticks']:6} | "
              f"first hash difference at {first_hash} | first command difference at {first_cmd}", flush=True)
    same = sum(1 for r in rows if r[1] == r[3])
    exact = sum(1 for r in rows if r[5] == -1 and r[2] == r[4])
    print(f"{len(rows)} games: {same} end on the same night, {exact} identical to the end (every 600-tick hash and the end tick)")


if __name__ == "__main__":
    main()
