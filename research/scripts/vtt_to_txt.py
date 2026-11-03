#!/usr/bin/env python3
"""Flatten YouTube auto-sub VTT files into readable text with a timestamp every ~30 seconds.

Usage: vtt_to_txt.py <in_dir> <out_dir>
For every <name>.en.vtt in in_dir writes <name>.txt in out_dir.
Auto subs repeat each line twice (rolling captions); duplicates are removed.
"""
import re
import sys
from pathlib import Path

TS = re.compile(r"^(\d\d):(\d\d):(\d\d)\.\d+ --> ")
TAG = re.compile(r"<[^>]+>")


def flatten(path: Path) -> str:
    out, last, cur_ts, next_mark = [], "", 0, 0
    for raw in path.read_text(encoding="utf-8", errors="replace").splitlines():
        m = TS.match(raw)
        if m:
            cur_ts = int(m[1]) * 3600 + int(m[2]) * 60 + int(m[3])
            continue
        if not raw.strip() or raw.startswith(("WEBVTT", "Kind:", "Language:")):
            continue
        line = TAG.sub("", raw).replace("&nbsp;", " ").strip()
        if not line or line == last:
            continue
        last = line
        if cur_ts >= next_mark:
            out.append(f"\n[{cur_ts // 60:02d}:{cur_ts % 60:02d}] ")
            next_mark = cur_ts + 30
        out.append(line + " ")
    return "".join(out).strip() + "\n"


def main() -> None:
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    for vtt in sorted(src.glob("*.vtt")):
        txt = dst / (vtt.name.replace(".en-orig.vtt", "").replace(".en.vtt", "") + ".txt")
        txt.write_text(flatten(vtt), encoding="utf-8")
        print(f"{txt.name}: {len(txt.read_text().split())} words")


if __name__ == "__main__":
    main()
