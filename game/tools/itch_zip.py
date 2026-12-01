#!/usr/bin/env python3
"""The itch.io zip of the web build (make itch-zip), 1 Dec.

Cloudflare refuses a file over 25 MiB, so web_deploy.py puts the game's data file up in parts (<name>.0, .1, ...) and a small
script in the page (JOIN_PARTS) joins them while the game loads. itch.io has no such limit, and there his first load failed with
"Cannot read properties of undefined (reading 'subarray')" in Unity's loader (a part not there in time on itch's cold servers); the
second load worked. So the itch copy carries each file whole and no joining script: Unity's loader fetches one plain file.

Then the files go up UNPACKED (feed-the-towers-itch found the cause, 1 Dec): itch serves .unityweb with no Content-Encoding and
does not support Brotli packed files, so Unity's loader unpacked 66 MB of Brotli in the browser, slowly, and that is where the
subarray error came from. Unpacked (brotli -d, same names) the loader takes the bytes as they are: a cold first load showed the menu
with no error. The page's "x / N MB" loading line then says the unpacked size.

Steps, each said: copy unity/build/web to a temporary folder, join every Build/<file>.<n> back into Build/<file>, unpack every
Build/*.unityweb, drop the joining script from index.html and set its download size, leave out _headers (Cloudflare's only) and
hidden files, zip.
Usage: python3 -I game/tools/itch_zip.py <web folder> <zip path>"""
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile


def say(line):
    print("itch zip: " + line, flush=True)


def main():
    web, out = sys.argv[1], sys.argv[2]
    work = tempfile.mkdtemp(prefix="itch-zip-")
    copy = os.path.join(work, "web")
    shutil.copytree(web, copy, ignore=shutil.ignore_patterns("_headers", ".*"))
    build = os.path.join(copy, "Build")
    parts = {}
    for name in os.listdir(build):
        m = re.match(r"(.+)\.(\d+)$", name)
        if m:
            parts.setdefault(m.group(1), []).append(int(m.group(2)))
    for whole, nums in parts.items():
        nums.sort()
        if nums != list(range(len(nums))):
            raise SystemExit(f"itch zip: {whole} has parts {nums}, not 0 to {len(nums) - 1}")
        with open(os.path.join(build, whole), "wb") as f:
            for n in nums:
                p = os.path.join(build, f"{whole}.{n}")
                with open(p, "rb") as part:
                    f.write(part.read())
                os.remove(p)
        say(f"{whole}: {len(nums)} parts joined, {os.path.getsize(os.path.join(build, whole)) // (1024 * 1024)} MB")
    for name in sorted(os.listdir(build)):
        if name.endswith(".unityweb"):
            f = os.path.join(build, name)
            subprocess.run(["brotli", "-d", "-f", "-o", f + ".raw", f], check=True)
            os.replace(f + ".raw", f)
            say(f"{name} unpacked: {os.path.getsize(f) // (1024 * 1024)} MB")
    total_mb = round(sum(os.path.getsize(os.path.join(build, f)) for f in os.listdir(build)) / (1024 * 1024), 1)
    page_path = os.path.join(copy, "index.html")
    page = open(page_path, encoding="utf-8").read()
    join = re.compile(r"<script>\s*\(function \(\) \{\s*const parts = .*?</script>\s*", re.S)
    page, n = join.subn("", page, count=1)
    if parts and n != 1:
        raise SystemExit("itch zip: the joining script was not found in index.html; web_deploy.py's JOIN_PARTS changed")
    page, n_mb = re.subn(r"const totalMb = [\d.]+", f"const totalMb = {total_mb}", page, count=1)
    say(f"loading line set to {total_mb} MB" if n_mb else "no loading size line in index.html")
    open(page_path, "w", encoding="utf-8").write(page)
    say("joining script removed from index.html" if n else "no joining script in index.html")
    if os.path.exists(out):
        os.remove(out)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    count = 0
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for root, _dirs, files in os.walk(copy):
            for f in files:
                full = os.path.join(root, f)
                z.write(full, os.path.relpath(full, copy))
                count += 1
    shutil.rmtree(work)
    say(f"{count} files, {os.path.getsize(out) // (1024 * 1024)} MB: {out}")


if __name__ == "__main__":
    main()
