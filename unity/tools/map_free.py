#!/usr/bin/env python3
"""Print a map's shape, or draw a square of it to find free ground for a look check.
Usage: map_free.py <map json>            prints the top level keys and what each holds
       map_free.py <map json> <x> <y> <half>  draws every listed position around world point (x, y): # is taken, . is free, one mark per tile. Map files are in tiles, a tile is 2 world units. Lake and mountain outlines mark their corners only."""
import json
import sys


def positions(node):
    if isinstance(node, dict):
        if isinstance(node.get("x"), (int, float)) and isinstance(node.get("y"), (int, float)):
            yield node["x"], node["y"]
        if isinstance(node.get("pos"), list) and len(node["pos"]) == 2:
            yield node["pos"][0], node["pos"][1]
        for value in node.values():
            yield from positions(value)
    elif isinstance(node, list):
        if len(node) == 2 and all(isinstance(v, (int, float)) for v in node):
            yield node[0], node[1]
        else:
            for value in node:
                yield from positions(value)


def main():
    data = json.load(open(sys.argv[1]))
    if len(sys.argv) < 5:
        for key, value in data.items():
            size = len(value) if isinstance(value, (list, dict)) else value
            sample = value[0] if isinstance(value, list) and value else ""
            print(key, size, str(sample)[:100])
        return
    cx, cy, half = float(sys.argv[2]), float(sys.argv[3]), int(sys.argv[4])
    taken = {(int(x // 1), int(y // 1)) for x, y in positions(data)}
    top, left = int(cy // 2) + half, int(cx // 2) - half
    for row in range(top, top - 2 * half - 1, -1):
        cells = "".join("#" if (col, row) in taken else "." for col in range(left, left + 2 * half + 1))
        print(f"{row * 2 + 1:5d} {cells}")
    print(f"first column is x = {left * 2 + 1}")


main()
