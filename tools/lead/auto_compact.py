#!/usr/bin/env python3
"""Compact idle worker sessions that grew big, when the board says it is safe.

His ask, 27 Nov: "verify and compact if necessary, have an automatic way of checking: after a build shipped,
at a certain size, or after some time". The lead runs this on its heartbeat and right after a swap.

A session is compacted only when all hold: its name starts with one of PREFIXES (never a generic name, see the
compact name trap), `tokens` shows it idle and at or above MIN_K thousand tokens, and `board archive-context`
says safe (no card held, every landed card has its lesson). Prints one line per session it looked at.
Usage: auto_compact.py [--min-k 300] [--dry]
"""
import re
import subprocess
import sys

PREFIXES = ("feed-the-towers-", "shift-", "board-builder")
SKIP = ("feed-the-towers-lead",)
# His order 27 Nov: "compact cores whenever you can": the rules workers are compacted from a lower size.
LOW = {"feed-the-towers-core": 100, "feed-the-towers-core2": 100}


def run(cmd):
    return subprocess.run(cmd, capture_output=True, text=True)


def sessions():
    out = re.sub(r"\x1b\[[0-9;]*m", "", run(["tokens"]).stdout)
    for line in out.splitlines():
        m = re.match(r"^(\S+)\s+(\d+)k\s+[\d.]+%\s+(\w+)", line)
        if m:
            yield m.group(1), int(m.group(2)), m.group(3)


def main():
    min_k = 300
    dry = "--dry" in sys.argv
    if "--min-k" in sys.argv:
        min_k = int(sys.argv[sys.argv.index("--min-k") + 1])
    for name, k, status in sessions():
        if not name.startswith(PREFIXES) or name in SKIP or k < LOW.get(name, min_k):
            continue
        if status != "idle":
            print(f"{name} {k}k {status}: left, not idle")
            continue
        safe = run(["board", "archive-context", name])
        if safe.returncode != 0:
            print(f"{name} {k}k: left, {safe.stdout.strip() or safe.stderr.strip()}")
            continue
        if dry:
            print(f"{name} {k}k: would compact")
            continue
        r = run(["python3", "/Users/yassineboujida/.claude/scripts/compact_sessions.py", "--force", name])
        print(f"{name} {k}k: {r.stdout.strip() or r.stderr.strip()}")


if __name__ == "__main__":
    main()
