#!/usr/bin/env python3
"""Put the current play buttons (player_js.py) into sound pages that are already built, without rebuilding them.

Usage: swap_player.py <page.html> [<page.html> ...]
Rebuilding a page needs its downloaded packs, which are not kept. This swaps only the player part of the
script, from "let audio = null" or "let speed = 1" up to the click wiring, and leaves the sounds and cards alone.
A footsteps page keeps its own step time.
"""
import re
import sys

from player_js import CHOICES_PRESS, CORE, FOOT_PRESS

STARTS = ("let audio = null", "let speed = 1, playing = []")
END = "document.querySelectorAll('button[data-do]')"


def swap(text):
    start = min(text.index(s) for s in STARTS if s in text)
    end = text.index(END, start)
    old = text[start:end]
    if "'now' ?" in old:
        step = re.search(r"'now' \? ([0-9.]+) :", old).group(1)
        press = FOOT_PRESS.replace("STEP", step)
    else:
        press = CHOICES_PRESS
    return text[:start] + CORE + press + text[end:]


def main():
    for path in sys.argv[1:]:
        text = open(path).read()
        new = swap(text)
        open(path, "w").write(new)
        print(f"{path}: player swapped, Web Audio left {new.count('AudioContext')}")


if __name__ == "__main__":
    main()
