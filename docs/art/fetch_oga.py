"""Download the files of OpenGameArt pages, only when the page says CC0.

Usage: python3 -I fetch_oga.py <out folder> <page url> [<page url> ...]

For each page: reads the HTML, finds the licence block, refuses the page unless the only licence is CC0,
then downloads every attached file (links under /sites/default/files/) into <out folder>/<page name>/
and writes SOURCE.txt there with the page link, the title, the author and the licence it saw.
Prints one line per page and per file.
"""

import os
import re
import sys
import urllib.request

UA = {"User-Agent": "Mozilla/5.0 (hollowtide asset fetch)"}


def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def main():
    out_root = sys.argv[1]
    for page in sys.argv[2:]:
        html = get(page).decode("utf-8", "replace")
        slug = page.rstrip("/").split("/")[-1]
        licences = set(re.findall(r'creativecommons\.org/(publicdomain/zero|licenses/[a-z\-]+)', html))
        lic_block = re.search(r'field-name-field-art-licenses.*?</div>\s*</div>\s*</div>', html, re.S)
        block = lic_block.group(0) if lic_block else ""
        names = set(re.findall(r'(CC0|CC-BY-SA|CC-BY|GPL|OGA-BY|LGPL)', block))
        if names != {"CC0"}:
            print(f"REFUSED {page}: licences on page {sorted(names) or sorted(licences)}")
            continue
        title = re.search(r"<title>(.*?)</title>", html, re.S)
        author = re.search(r'field-name-author-submitter.*?<a [^>]*>(.*?)</a>', html, re.S)
        keep = (".ogg", ".wav", ".mp3", ".flac", ".zip", ".glb", ".gltf", ".fbx", ".png")
        files = sorted(f for f in set(re.findall(r'href="(https://opengameart\.org/sites/default/files/[^"]+)"', html)) if f.lower().endswith(keep))
        out = os.path.join(out_root, slug)
        os.makedirs(out, exist_ok=True)
        for f in files:
            name = urllib.request.unquote(f.split("/")[-1]).replace(" ", "-")
            data = get(f)
            with open(os.path.join(out, name), "wb") as fh:
                fh.write(data)
            print(f"  got {name} ({len(data) // 1024} KB)")
        with open(os.path.join(out, "SOURCE.txt"), "w") as fh:
            fh.write(f"page: {page}\n")
            fh.write(f"title: {title.group(1).strip() if title else '?'}\n")
            fh.write(f"author: {author.group(1).strip() if author else '?'}\n")
            fh.write("licence: CC0 1.0 (read on the page when downloaded)\n")
        print(f"OK {page}: {len(files)} file(s) into {out}")


if __name__ == "__main__":
    main()
