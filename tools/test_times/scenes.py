"""FTT-433: how long each proof scene took the last time it ran, from unity/Logs/parade/<scene>.log.

From the time stamp on the log's first line (the app's start) to the file's last write, so the app start is included.
"""
import os
import re
from datetime import datetime

FIRST = re.compile(r"(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)")


def read(folder, start, end):
    """(seconds, scene) of every scene whose last run started in the window, longest first."""
    out = []
    if not os.path.isdir(folder):
        return out
    for name in os.listdir(folder):
        if not name.endswith(".log"):
            continue
        path = os.path.join(folder, name)
        with open(path, errors="ignore") as f:
            m = FIRST.match(f.readline())
        if not m:
            continue
        began = datetime.strptime(m.group(1), "%Y-%m-%d %H:%M:%S")
        if start <= began <= end:
            out.append((os.stat(path).st_mtime - began.timestamp(), name[:-4]))
    return sorted(out, reverse=True)
