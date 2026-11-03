#!/usr/bin/env python3
"""Install only the web export templates for one Godot version, without downloading the whole
1.2 GB template pack. The pack is a zip file and GitHub allows partial downloads, so this reads
the zip's table of contents from the end of the file and then fetches just the web entries.

Usage: fetch_web_templates.py 4.6.3
Puts the files in ~/Library/Application Support/Godot/export_templates/<version>.stable/
"""
import io
import sys
import time
import urllib.request
import zipfile
from pathlib import Path

WANTED = ("web_nothreads_release.zip", "web_nothreads_debug.zip", "web_release.zip", "web_debug.zip", "version.txt")


def log(msg: str) -> None:
    print(time.strftime("%H:%M:%S"), msg, flush=True)


class RemoteFile(io.RawIOBase):
    """A read-only, seekable file whose bytes are fetched over HTTP on demand."""

    def __init__(self, url: str):
        self.url = url
        self.pos = 0
        req = urllib.request.Request(url, method="HEAD", headers={"User-Agent": "godot-template-fetch"})
        with urllib.request.urlopen(req) as r:
            self.size = int(r.headers["Content-Length"])
            self.url = r.url

    def seekable(self) -> bool:
        return True

    def readable(self) -> bool:
        return True

    def seek(self, offset: int, whence: int = 0) -> int:
        if whence == 0:
            self.pos = offset
        elif whence == 1:
            self.pos += offset
        else:
            self.pos = self.size + offset
        return self.pos

    def tell(self) -> int:
        return self.pos

    def read(self, n: int = -1) -> bytes:
        if n < 0:
            n = self.size - self.pos
        if n == 0 or self.pos >= self.size:
            return b""
        end = min(self.pos + n, self.size) - 1
        req = urllib.request.Request(self.url, headers={"Range": f"bytes={self.pos}-{end}", "User-Agent": "godot-template-fetch"})
        with urllib.request.urlopen(req) as r:
            data = r.read()
        self.pos += len(data)
        return data

    def readinto(self, buf) -> int:
        data = self.read(len(buf))
        buf[: len(data)] = data
        return len(data)


def main() -> None:
    version = sys.argv[1] if len(sys.argv) > 1 else "4.6.3"
    url = f"https://github.com/godotengine/godot/releases/download/{version}-stable/Godot_v{version}-stable_export_templates.tpz"
    out = Path.home() / "Library/Application Support/Godot/export_templates" / f"{version}.stable"
    out.mkdir(parents=True, exist_ok=True)
    log(f"opening the template pack for Godot {version}")
    remote = RemoteFile(url)
    log(f"pack is {remote.size // 1_000_000} MB, reading its table of contents")
    buffered = io.BufferedReader(remote, buffer_size=4 * 1024 * 1024)
    with zipfile.ZipFile(buffered) as z:
        for info in z.infolist():
            name = info.filename.split("/")[-1]
            if name not in WANTED:
                continue
            start = time.time()
            log(f"fetching {name} ({info.file_size // 1_000_000} MB)")
            (out / name).write_bytes(z.read(info))
            log(f"{name} saved in {time.time() - start:.0f}s")
    log(f"done, web templates are in {out}")


if __name__ == "__main__":
    main()
