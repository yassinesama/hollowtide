#!/usr/bin/env python3
"""Names the first tick, and the parts of the game, where two runs of one command record part (24 Nov, the web replay proof).

Reads two text outputs of the same record:
  the browser's console, saved by web_record_check.py --save (lines "tick N: hash H" and "tick N parts: <part> <hash> | ...", from
  the page's &tickhash=<from>-<to>, world's 58f952e9), and
  headless .NET's replay (tools/headless replay <log.txt> with REPLAY_EVERY=1 REPLAY_FROM=<from> REPLAY_PARTS=1: lines
  "tick N <hash> phase ..." each followed by "  parts <part>=<hash> ...").
Prints the first tick both have whose hash differs, the last tick that still agrees, and, at the nearest tick where both printed
their parts, which parts differ. The parts are the rules' own (World.HashPartNames, then the game's parts), so they name what to read.
Usage: tick_hash_compare.py <browser.txt> <headless.txt>
"""
import re
import sys

B_TICK = re.compile(r"\btick (\d+): hash ([0-9a-f]+)")
B_PARTS = re.compile(r"\btick (\d+) parts: (.*)")
H_TICK = re.compile(r"^tick (\d+) ([0-9a-f]{16}) phase")
H_PARTS = re.compile(r"^\s+parts (.*)")


def read_browser(path):
    hashes, parts = {}, {}
    for line in open(path, errors="replace"):
        m = B_TICK.search(line)
        if m:
            hashes[int(m.group(1))] = m.group(2)
        m = B_PARTS.search(line)
        if m:
            row = {}
            for chunk in m.group(2).split("|"):
                bits = chunk.strip().rsplit(" ", 1)
                if len(bits) == 2:
                    row[bits[0].strip()] = bits[1].strip()
            parts[int(m.group(1))] = row
    return hashes, parts


def read_headless(path):
    hashes, parts, last = {}, {}, None
    for line in open(path, errors="replace"):
        m = H_TICK.search(line)
        if m:
            last = int(m.group(1)); hashes[last] = m.group(2)
            continue
        m = H_PARTS.search(line)
        if m and last is not None:
            parts[last] = dict(p.split("=", 1) for p in m.group(1).split() if "=" in p)
    return hashes, parts


def short(h):
    return h[-8:].lower()   # the parts report keeps the low 32 bits of each part's hash


def main():
    bh, bp = read_browser(sys.argv[1])
    hh, hp = read_headless(sys.argv[2])
    both = sorted(set(bh) & set(hh))
    if not both:
        print(f"no tick in both: browser {len(bh)} ticks, headless {len(hh)} ticks"); return 2
    first = next((t for t in both if bh[t] != hh[t]), None)
    if first is None:
        print(f"the same game over {len(both)} shared ticks ({both[0]} to {both[-1]})"); return 0
    agree = [t for t in both if t < first]
    print(f"parts at tick {first}: browser {bh[first]}, headless {hh[first]}; last tick that agrees: {agree[-1] if agree else 'none'}")
    near = [t for t in sorted(set(bp) & set(hp)) if t >= first] or sorted(set(bp) & set(hp))
    if near:
        t = near[0]
        diff = [k for k in hp[t] if k in bp[t] and short(bp[t][k]) != short(hp[t][k])]
        print(f"parts compared at tick {t}: {', '.join(diff) if diff else 'none differ'}"
              + "".join(f"\n  {k}: browser {bp[t][k]}, headless {hp[t][k]}" for k in diff))
    else:
        print("no tick with parts from both: rerun the page with &tickhash=<first>-<first> to get the parts there")
    return 1


if __name__ == "__main__":
    sys.exit(main())
