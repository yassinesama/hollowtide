#!/usr/bin/env python3
"""Fetch music library pages and print the lines that matter: licence words, instrument words, download links.

Usage: page_terms.py <url> [<url> ...]
Pages are read as data only. Nothing is downloaded or run.
"""
import html
import re
import subprocess
import sys

LICENCE = re.compile(r"(cc0|cc[- ]by[^ ]*|creative commons|public domain|attribution|royalty|licen[cs]e|commercial)", re.I)
SOUND = re.compile(r"(flute|ocarina|recorder|whistle|harp|chime|celesta|music box|lute|zelda|overworld|melod)", re.I)
TOP = 8


def lines_with(words, plain):
    seen = []
    for part in re.split(r"(?<=[.!?])\s+", plain):
        if words.search(part) and part[:200] not in seen:
            seen.append(part[:200])
    return seen[:TOP]


for url in sys.argv[1:]:
    made = subprocess.run(["curl", "-sL", "--max-time", "25", "-A", "Mozilla/5.0", url], capture_output=True, text=True, errors="replace")
    text = made.stdout
    body = re.sub(r"<(script|style)\b.*?</\1>", " ", text, flags=re.S | re.I)
    plain = html.unescape(re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", body)))
    print("==", url, len(text), "bytes")
    for line in lines_with(LICENCE, plain):
        print("   licence:", line)
    for line in lines_with(SOUND, plain):
        print("   sound:", line)
