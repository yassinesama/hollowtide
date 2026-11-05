#!/usr/bin/env python3
"""Lists belt and fork commands in the run logs that landed off a tile centre (centres sit on odd numbers).

Usage: python3 -I game/tools/off_tile.py [how many of the latest run logs, default 5]
"""
import json
import sys
from pathlib import Path

RUNS = Path.home() / "Library/Logs/hollowtide/runs"


def off(v):
    return abs(v % 2 - 1) > 0.01


def points(cmd, args):
    if cmd == "PlaceBelt":
        return args.get("Points", [])
    if cmd in ("PlaceBeltPiece", "PlaceSplitter"):
        return [args.get("Pos", {})]
    return []


def main():
    count = int(sys.argv[1]) if len(sys.argv) > 1 else 5
    logs = sorted((p for p in RUNS.glob("*.jsonl") if p.stat().st_size > 200), key=lambda p: p.stat().st_mtime)[-count:]
    for log in logs:
        seen = bad = 0
        for line in log.read_text().splitlines()[1:]:
            row = json.loads(line)
            pts = points(row.get("cmd"), row.get("args", {}))
            if not pts:
                continue
            seen += 1
            if any(off(p.get("x", 1)) or off(p.get("y", 1)) for p in pts):
                bad += 1
                print(f"  tick {row['tick']} {row['cmd']} {json.dumps(row['args'])[:160]}")
        print(f"{log.name}: {seen} belt and fork commands, {bad} off a tile centre")


if __name__ == "__main__":
    main()
