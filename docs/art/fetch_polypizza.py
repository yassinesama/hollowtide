"""Download models from Poly Pizza, only when the page says CC0.

Usage: python3 -I fetch_polypizza.py <out folder> <model id> [<model id> ...]

A model id is the part after /m/ in a Poly Pizza link (https://poly.pizza/m/AQ8zbFoDln).
For each id: reads the page, refuses it unless its licence is "CC0 1.0", downloads the .glb as
<out folder>/<title>_<id>.glb and appends one line to <out folder>/SOURCES.txt (title, author, page, licence).
Quaternius models are mirrored here as single files, which helps when his Google Drive refuses
scripted downloads ("too many users have downloaded this file recently").
"""

import json
import os
import re
import sys
import urllib.request

UA = {"User-Agent": "Mozilla/5.0 (hollowtide asset fetch)"}


def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def field(html, name):
    m = re.search(r'"' + name + r'":"([^"]*)"', html)
    return m.group(1) if m else "?"


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for mid in sys.argv[2:]:
        page = f"https://poly.pizza/m/{mid}"
        html = get(page).decode("utf-8", "replace")
        licence = field(html, "Licence")
        glb = re.search(r"https://static\.poly\.pizza/[0-9a-f-]+\.glb", html)
        if licence != "CC0 1.0" or not glb:
            print(f"REFUSED {page}: licence {licence}, file {'found' if glb else 'missing'}")
            continue
        title = field(html, "Title")
        author = re.search(r'"Creator":\{[^}]*"Username":"([^"]*)"', html)
        author = author.group(1) if author else "?"
        name = re.sub(r"[^A-Za-z0-9]+", "-", title).strip("-") + f"_{mid}.glb"
        data = get(glb.group(0))
        with open(os.path.join(out, name), "wb") as f:
            f.write(data)
        with open(os.path.join(out, "SOURCES.txt"), "a") as f:
            f.write(json.dumps({"file": name, "title": title, "author": author, "page": page, "licence": licence}) + "\n")
        print(f"OK {name} by {author} ({len(data) // 1024} KB)")


if __name__ == "__main__":
    main()
