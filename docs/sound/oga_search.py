#!/usr/bin/env python3
"""Search OpenGameArt for free sound effects and print title, licence, author and download links.

Usage: oga_search.py "<words>" [how many pages to open, default 10]
Licence ids: CC0 only, so nothing found here needs a credit, though each page is still printed to check.
"""
import html
import re
import subprocess
import sys
import urllib.parse


def get(url):
    return subprocess.run(["curl", "-sL", "-A", "Mozilla/5.0", url], capture_output=True, text=True).stdout


def main():
    words = sys.argv[1]
    limit = int(sys.argv[2]) if len(sys.argv) > 2 else 10
    query = urllib.parse.urlencode({"keys": words, "field_art_type_tid[]": 13, "field_art_licenses_tid[]": 4, "sort_by": "count", "sort_order": "DESC"})
    page = get(f"https://opengameart.org/art-search-advanced?{query}")
    links = []
    for link in re.findall(r'href="(/content/[^"]+)"', page):
        if link not in links and link not in ("/content/faq",):
            links.append(link)
    for link in links[:limit]:
        text = get("https://opengameart.org" + link)
        author = re.search(r"Author:&nbsp;.*?<a[^>]*>([^<]+)", text, re.S)
        block = re.search(r"License\(s\):(.*?)Collections|License\(s\):(.*?)Favorites", text, re.S)
        licences = sorted(set(re.findall(r"CC0|CC-BY-SA \d\.\d|CC-BY \d\.\d|OGA-BY \d\.\d|GPL \d\.\d|LGPL \d\.\d", block.group(0)))) if block else []
        files = sorted(set(re.findall(r'https://opengameart\.org/sites/default/files/[^"\']+\.(?:zip|7z|rar|ogg|wav|flac|mp3)', text)))
        files = [f for f in files if "/audio_preview/" not in f and "/styles/" not in f]
        print(f"{html.unescape(link[9:])} | {author.group(1) if author else '?'} | {' '.join(licences)}")
        for f in files[:6]:
            print(f"   {f}")


if __name__ == "__main__":
    main()
