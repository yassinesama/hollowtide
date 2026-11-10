#!/usr/bin/env python3
"""Download OpenGameArt packs by page name into an empty folder, one subfolder per pack, zips unpacked.

Usage: fetch_oga.py <empty folder> <page name> [<page name> ...]
A page name is the end of the pack's address, for example 100-cc0-sfx for https://opengameart.org/content/100-cc0-sfx
Run it with python3 -I and read what it downloads with python3 -I too: the files are from the internet.
Prints one line per file and a last line with what failed, so a run after a restart shows what came back.
"""
import pathlib
import re
import subprocess
import sys
import urllib.parse
import zipfile


def get(url):
    return subprocess.run(["curl", "-sL", "-A", "Mozilla/5.0", url], capture_output=True, text=True).stdout


def main():
    out = pathlib.Path(sys.argv[1])
    failed = []
    for name in sys.argv[2:]:
        page = get(f"https://opengameart.org/content/{name}")
        # Only files right under files/: deeper paths are page previews and thumbnails, and some share a name
        # with a real file, so taking them overwrote forger.ogg and fire.wav with a 34 KB preview (10 Nov 2026)
        links = sorted(set(re.findall(r'https://opengameart\.org/sites/default/files/[^"\'<> /]+\.(?:zip|ogg|wav|mp3|flac|7z)(?=["\'<> ])', page, re.I)))
        if not links:
            failed.append(name)
            print(f"{name}: no files found on the page", flush=True)
            continue
        folder = out / name
        folder.mkdir(parents=True, exist_ok=True)
        for link in links:
            target = folder / urllib.parse.unquote(link.rsplit("/", 1)[1]).replace(" ", "_")
            done = subprocess.run(["curl", "-sL", "-A", "Mozilla/5.0", "-o", str(target), link])
            if done.returncode or not target.exists() or target.stat().st_size == 0:
                failed.append(f"{name}/{target.name}")
                continue
            if target.suffix.lower() == ".zip":
                with zipfile.ZipFile(target) as z:
                    safe = [m for m in z.namelist() if not m.startswith("/") and ".." not in pathlib.PurePath(m).parts]
                    z.extractall(folder / target.stem, members=safe)
            print(f"{name}: {target.name} {target.stat().st_size // 1024} KB", flush=True)
    print("failed:", ", ".join(failed) or "none", flush=True)


if __name__ == "__main__":
    main()
