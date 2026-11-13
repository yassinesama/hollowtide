#!/usr/bin/env python3
"""Lists float arithmetic not yet rounded through F32, method by method: the candidates for the next Mono drift (13 Nov, the F32 loop).

usage: f32_candidates.py [method name ...]     (default: the enemy and unit steps and their helpers)
A heuristic, not a parser: in each named method of sim/Core and sim/Game, every code line with a multiply, add, subtract or divide between
position, speed or distance words, and no F32 on it. Integer arithmetic on cells and counts is left out by its words (Grid, cell, Width,
count, index). Prints file:line, the method, and the line.
"""
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "sim")
DEFAULT = ["MoveEnemy", "StepEnemies", "StepUnits", "StepOrdered", "UnitDirection", "Spacing", "StepSpacing", "SpreadOut", "StepUnstick",
           "WatchStall", "FaceEnemy", "AimAndMove", "StepHero", "HeroStep", "Steer", "FlowStep", "NextCell", "ChaseStep", "StepProjectiles",
           "Separate", "Push", "Leap", "StepLeap"]
FLOATY = re.compile(r"\b(x|y|dx|dy|nx|ny|px|py|dist|d|d2|len|speed|dt|step|pos|dir|to|from|at|radius|Radius|reach|range|scale|Scale|k\.Speed|ox|oy|vx|vy|t)\b")
OP = re.compile(r"[\w\)\]]\s*[\*/+\-]\s*[\w(]")
INTY = re.compile(r"\b(Grid\.Width|Width|cell|Cell|index|count|Count|High|slot|IdOf|\+\+|--)\b")


def methods(text):
    """Yields (name, start line, body lines) for each method-like block: a header line ending in ')' then '{' at the same indent."""
    lines = text.split("\n")
    i = 0
    while i < len(lines):
        m = re.match(r"^(\s+)(?:[\w<>\[\],. ]+?\s)?(\w+)\s*\([^;]*\)\s*(?:where [^{]*)?$", lines[i])
        if m and i + 1 < len(lines) and lines[i + 1].strip() == "{":
            indent, name = m.group(1), m.group(2)
            j = i + 2
            while j < len(lines) and not (lines[j].startswith(indent + "}") and len(lines[j]) - len(lines[j].lstrip()) == len(indent)):
                j += 1
            yield name, i + 1, lines[i:j + 1]
            i = j
        i += 1


def main():
    wanted = set(sys.argv[1:] or DEFAULT)
    found = 0
    for folder in ("Core", "Game"):
        for f in sorted(os.listdir(os.path.join(ROOT, folder))):
            if not f.endswith(".cs") or f == "F32.cs":
                continue
            path = os.path.join(ROOT, folder, f)
            text = open(path).read()
            for name, start, body in methods(text):
                if name not in wanted:
                    continue
                for k, line in enumerate(body):
                    code = line.split("//")[0]
                    if "F32." in code or not OP.search(code) or not FLOATY.search(code) or INTY.search(code):
                        continue
                    print(f"sim/{folder}/{f}:{start + k}  {name}  {code.strip()[:150]}")
                    found += 1
    print(f"{found} candidate lines")


if __name__ == "__main__":
    main()
