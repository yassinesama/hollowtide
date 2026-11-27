"""List the CC0 models Poly Pizza finds for some words, to pick from before fetching them with fetch_polypizza.py.

Usage: python3 -I search_polypizza.py <words> [--max N]

Reads the search page, then each model's page, and prints one line per CC0 model: id, title, author. Models under any other
licence are left out (the game takes CC0 only).
"""

import re
import sys
import urllib.parse
import urllib.request

UA = {"User-Agent": "Mozilla/5.0 (hollowtide asset search)"}


def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read().decode("utf-8", "replace")


def field(html, name):
    m = re.search(r'"' + name + r'":"([^"]*)"', html)
    return m.group(1) if m else "?"


def main():
    args = sys.argv[1:]
    most = 16
    if "--max" in args:
        i = args.index("--max")
        most = int(args[i + 1])
        args = args[:i] + args[i + 2:]
    words = " ".join(args)
    html = get("https://poly.pizza/search/" + urllib.parse.quote(words))
    ids = list(dict.fromkeys(re.findall(r"/m/([A-Za-z0-9]{10})", html)))[:most]
    for mid in ids:
        try:
            page = get(f"https://poly.pizza/m/{mid}")
        except OSError:
            continue           # a link on the search page that has no model page
        if field(page, "Licence") != "CC0 1.0":
            continue
        print(mid, "|", field(page, "Title"), "|", field(page, "Username"))


if __name__ == "__main__":
    main()
