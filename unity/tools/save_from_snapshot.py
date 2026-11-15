#!/usr/bin/env python3
"""A save slot copy made from a run's snapshot, so a check can resume any game where a snapshot was kept (15 Nov: the group panel shake
was seen in a game whose slot was already gone).

A run keeps <run>.jsonl (its header and every command) and <run>.<tick>.state (the sim's bytes at that tick). The slot pair the game
reads is save-2.txt ("#map <stamp> night <n>", the header, the commands up to that tick, an end line {"tick": <tick>}) and
save-2.txt.state (seed, command count, tick, byte count, the bytes). The map stamp is left as "snapshot": the game then treats it as a
save of another version, kept and resumed by its state only, exactly as Continue would.

Usage: python3 -I unity/tools/save_from_snapshot.py <run>.<tick>.state <out folder> [night]
Writes <out folder>/save-2.txt and save-2.txt.state; never touches the game's own save folder.
"""
import json
import os
import struct
import sys


def main(state_path, out_dir, night=1):
    base, tick_part = state_path[:-len(".state")].rsplit(".", 1)
    tick = int(tick_part)
    run_log = base + ".jsonl"
    with open(run_log) as f:
        lines = [l.rstrip("\n") for l in f if l.strip()]
    header = json.loads(lines[0])
    commands = [l for l in lines[1:] if json.loads(l).get("cmd") is not None and json.loads(l).get("tick", 0) <= tick]
    os.makedirs(out_dir, exist_ok=True)
    text = f"#map snapshot night {night}\n" + "\n".join([lines[0]] + commands + [json.dumps({"tick": tick})]) + "\n"
    with open(os.path.join(out_dir, "save-2.txt"), "w") as f:
        f.write(text)
    with open(state_path, "rb") as f:
        data = f.read()
    with open(os.path.join(out_dir, "save-2.txt.state"), "wb") as f:
        f.write(struct.pack("<Qiii", int(header["seed"]), len(commands), tick, len(data)))
        f.write(data)
    print(f"save from snapshot: {run_log} at tick {tick}, seed {header['seed']}, {len(commands)} commands, {len(data) // 1024} KB state, in {out_dir}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 1)
