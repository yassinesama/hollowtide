#!/usr/bin/env python3
"""Pull the content JSON files a Mac build carries out of its resources.assets, so a player's log can be replayed on exactly what he played.

Usage: tools/extract-build-content.py <Hollowtide.app> <out-dir>

Unity stores each TextAsset as a 4-byte little-endian length followed by its text. The live content folder decides which files to look
for (every .json under content/, by its top-level keys); each is found by scanning for a length-prefixed JSON object whose first key
matches the live file's first key, and the longest valid match wins. Files not found are reported, not guessed.
"""
import json
import os
import struct
import sys


def candidates(blob):
    """Every length-prefixed JSON object in the blob: (offset, text)."""
    i = 0
    n = len(blob)
    while True:
        i = blob.find(b"{", i)
        if i < 0:
            return
        if i >= 4:
            (length,) = struct.unpack_from("<I", blob, i - 4)
            if 2 <= length <= n - i:
                text = blob[i:i + length]
                if text.rstrip().endswith(b"}"):
                    try:
                        yield i, json.loads(text.decode("utf-8"))
                    except (ValueError, UnicodeDecodeError):
                        pass
        i += 1


def main():
    app, out = sys.argv[1], sys.argv[2]
    data = os.path.join(app, "Contents", "Resources", "Data")
    live = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "content")
    wanted = {}
    for root, _, files in os.walk(live):
        for f in files:
            if f.endswith(".json"):
                p = os.path.join(root, f)
                try:
                    keys = list(json.load(open(p)).keys())
                except Exception:
                    continue
                wanted[os.path.relpath(p, live)] = set(keys)
    found = {}
    for name in ("resources.assets", "sharedassets0.assets"):
        path = os.path.join(data, name)
        if not os.path.exists(path):
            continue
        blob = open(path, "rb").read()
        for _, obj in candidates(blob):
            if not isinstance(obj, dict):
                continue
            keys = set(obj.keys())
            best, score = None, 0.0
            for rel, wk in wanted.items():
                s = len(keys & wk) / max(1, len(keys | wk))
                if s > score:
                    best, score = rel, s
            if best and score >= 0.8 and (best not in found or len(json.dumps(obj)) > len(json.dumps(found[best]))):
                found[best] = obj
    for rel, obj in found.items():
        p = os.path.join(out, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        json.dump(obj, open(p, "w"))
    print(f"{len(found)} of {len(wanted)} content files found in the build")
    for rel in sorted(set(wanted) - set(found)):
        print("  not found:", rel)


if __name__ == "__main__":
    main()
