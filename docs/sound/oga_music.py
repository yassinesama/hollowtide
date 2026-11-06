#!/usr/bin/env python3
"""Search OpenGameArt for music we may use: CC0, CC-BY 3.0 or CC-BY 4.0 only.

Usage: oga_music.py <how many pages per word> <word> [<word> ...]
Prints one block per track page, each page once. WATCH means the page text names a real game or says cover or remix:
read that page before offering the track, a cover is not free to use whatever licence its page shows.
"""
import html
import re
import subprocess
import sys
import urllib.parse

ALLOWED = (4, 2, 17981)     # CC0, CC-BY 3.0, CC-BY 4.0
MUSIC = 12
WATCH = re.compile(r"zelda|nintendo|hyrule|link to the past|ocarina of time|majora|cover|remix|fan ?game|inspired by|sample[sd]? from", re.I)


def get(url):
    return subprocess.run(["curl", "-sL", "-A", "Mozilla/5.0", url], capture_output=True, text=True).stdout


def links(word):
    pairs = [("keys", word), ("field_art_type_tid[]", MUSIC), ("sort_by", "count"), ("sort_order", "DESC"), ("items_per_page", 48)]
    pairs += [("field_art_licenses_tid[]", n) for n in ALLOWED]
    page = get("https://opengameart.org/art-search-advanced?" + urllib.parse.urlencode(pairs))
    found = []
    for link in re.findall(r'href="(/content/[^"]+)"', page):
        if link not in found and link != "/content/faq" and "art-challenge" not in link:
            found.append(link)
    return found


def show(link):
    text = get("https://opengameart.org" + link)
    author = re.search(r"Author:&nbsp;.*?<a[^>]*>([^<]+)", text, re.S)
    block = re.search(r"License\(s\):(.*?)Collections|License\(s\):(.*?)Favorites", text, re.S)
    licences = sorted(set(re.findall(r"CC0|CC-BY-SA \d\.\d|CC-BY \d\.\d|OGA-BY \d\.\d|GPL \d\.\d|LGPL \d\.\d", block.group(0)))) if block else []
    files = sorted(set(re.findall(r'https://opengameart\.org/sites/default/files/[^"\']+\.(?:zip|7z|rar|ogg|wav|flac|mp3)', text)))
    body = re.search(r'field-name-body.*?<p>(.*?)</div>', text, re.S)
    words = html.unescape(re.sub(r"<[^>]+>", " ", body.group(1))) if body else ""
    words = " ".join(words.split())
    watch = sorted(set(m.group(0).lower() for m in WATCH.finditer(words + " " + link)))
    print(f"{html.unescape(link[9:])} | {author.group(1) if author else '?'} | {' '.join(licences)}{' | WATCH ' + ', '.join(watch) if watch else ''}", flush=True)
    print(f"   {words[:220]}", flush=True)
    for f in [f for f in files if "/audio_preview/" not in f][:3]:
        print(f"   {f}", flush=True)


def main():
    limit = int(sys.argv[1])
    seen = set()
    for word in sys.argv[2:]:
        print(f"== {word}", flush=True)
        for link in links(word)[:limit]:
            if link not in seen:
                seen.add(link)
                show(link)


if __name__ == "__main__":
    main()
