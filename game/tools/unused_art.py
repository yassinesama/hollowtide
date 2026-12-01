#!/usr/bin/env python3
"""Which art in the web build nothing asks for (1 Dec, his ask: "verify with a script ... that are used or not ... so we can reduce
the size").

Every model and picture in Art/Feel and Art/Models, and every sound in Art/Audio, goes into the game through the art table
(World/Editor/MainScene.cs FillArtTable), used or not; so does every file under a Resources folder. The game asks for them by name,
often a name it puts together (a kind plus "_stone"), so no Unity tool can tell what is used. This script reads the last web build's
list of shipped files with their sizes (unity/Logs/build-main-web.log) and looks for each file's name in the code, the look table and
the content: a name found nowhere, even without its tier or level ending, is a candidate. A candidate is a lead to check by eye, not a
proof.

  python3 -I game/tools/unused_art.py            candidates, biggest first, and the total they cost
  python3 -I game/tools/unused_art.py --all      also the used files, biggest first, with the word that found them
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(REPO, "unity", "Assets")
LOG = os.path.join(REPO, "unity", "Logs", "build-main-web.log")
ENDINGS = re.compile(r"(_(stone|plank|iron|wood|\d+|lvl\d+|level\d+|texture|tex|a|b|c|left|right))+$")
TEXT = (".cs", ".json", ".shader", ".uss", ".uxml", ".jslib", ".py")


def say(line):
    print("unused art: " + line, flush=True)


def shipped():
    """(size in bytes, asset path) for every file in the last web build, from its build report."""
    rows, on = [], False
    for line in open(LOG, errors="replace"):
        if "Used Assets and files from the Resources folder" in line:
            on = True
            continue
        if not on:
            continue
        m = re.match(r"\s*([\d.]+) (kb|mb)\s+[\d.]+%\s+(.+)$", line.rstrip())
        if not m:
            break
        size = float(m.group(1)) * (1024 if m.group(2) == "kb" else 1024 * 1024)
        rows.append((int(size), m.group(3)))
    return rows


def corpus():
    """All the words of the code, the look table and the content, ArtTable.asset left out (it lists every file)."""
    words = set()
    for top in (ASSETS, os.path.join(REPO, "content")):
        for root, dirs, files in os.walk(top):
            dirs[:] = [d for d in dirs if d not in ("retired", "Library", "fixtures")]
            for f in files:
                if not f.endswith(TEXT) or f == "ArtTable.asset":
                    continue
                try:
                    text = open(os.path.join(root, f), errors="replace").read()
                except OSError:
                    continue
                words.update(re.findall(r"[A-Za-z0-9_\-]+", text))
                words.update(w.lower() for w in re.findall(r"[A-Za-z0-9_\-]+", text))
    return words


def found(name, words):
    if name in words or name.lower() in words:
        return name
    base = name
    while True:
        short = ENDINGS.sub("", base, count=1) if ENDINGS.search(base) else base
        if short == base:
            break
        base = short
        if base in words or base.lower() in words:
            return base
    return None


def main():
    show_all = "--all" in sys.argv
    words = corpus()
    used, unused = [], []
    for size, path in shipped():
        if not path.startswith("Assets/"):
            continue
        name = os.path.splitext(os.path.basename(path))[0]
        hit = found(name, words) or found(os.path.basename(path), words)
        (used if hit else unused).append((size, path, hit))
    for size, path, _ in sorted(unused, reverse=True):
        say(f"{size / 1048576:6.2f} MB  {path}")
    say(f"{len(unused)} files nothing names, {sum(s for s, _, _ in unused) / 1048576:.1f} MB before compression")
    if show_all:
        for size, path, hit in sorted(used, reverse=True):
            say(f"used {size / 1048576:6.2f} MB  {path}  ({hit})")


if __name__ == "__main__":
    main()
