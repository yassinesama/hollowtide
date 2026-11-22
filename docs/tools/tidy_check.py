#!/usr/bin/env python3
"""The tidy check (21 Nov, his rule in docs/DESIGN.md: "We should have kind of a tmp folder where you add always these kinds
of stuff there. And if one day we remove it, doesn't change a thing. + added to gitignore").

Throwaway output (test pictures, captures, logs, recordings, Blender backups, Python caches) goes under tmp/, which git
ignores. This lists every file git neither tracks nor ignores that looks like such output, and fails when there is one: the
tool that wrote it should write under tmp/ instead (or the file is worth keeping, and its owner commits it).
New source files (code, data, pages) are not counted: they are someone's live work, not output.

Usage: python3 -I docs/tools/tidy_check.py      (make tidy)
"""
import os
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
# What output looks like: pictures, films, sound takes, logs, tables of numbers, Blender's backup copies, Python caches.
OUTPUT = (".png", ".jpg", ".jpeg", ".gif", ".webp", ".webm", ".mp4", ".mov", ".wav", ".log", ".csv", ".blend1", ".pyc", ".trace")


def untracked():
    out = subprocess.run(["git", "-C", REPO, "ls-files", "--others", "--exclude-standard"], capture_output=True, text=True, check=True).stdout
    return [p for p in out.splitlines() if p]


def main():
    found = [p for p in untracked() if p.lower().endswith(OUTPUT) or "/__pycache__/" in p or "/obj/" in p]
    if not found:
        print("tidy: no throwaway output outside tmp/")
        return 0
    folders = {}
    for p in found:
        d = os.path.dirname(p)
        folders[d] = folders.get(d, 0) + 1
    print(f"tidy: {len(found)} throwaway files outside tmp/ (git neither tracks nor ignores them); the tool that wrote them should write under tmp/:")
    for d, n in sorted(folders.items(), key=lambda kv: -kv[1])[:30]:
        print(f"  {d or '.'}/  {n} files")
    return 1


if __name__ == "__main__":
    sys.exit(main())
