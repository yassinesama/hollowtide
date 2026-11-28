"""FTT-433: how long runs waited for the build lock, from any saved output of unity/tools/with-lock.sh.

with-lock.sh prints "HH:MM:SS build lock: waiting, held by <owner>" when a run first has to wait (then every 30 s), and
"HH:MM:SS build lock: taken ..." when it gets in. One wait is from its first waiting line to the taken line. The lines carry
no date, so a file counts when it was last written inside the days asked for.
"""
import os
import re
import stat
from collections import defaultdict

from shared import family

LINE = re.compile(r"(\d\d:\d\d:\d\d) build lock: (waiting, held by (.*)|taken)")
OWNER = re.compile(r"^\S+ \d+ \d\d:\d\d:\d\d (.*)")   # "<user> <process> <time> <command>"
BIGGEST = 20 * 1024 * 1024


def files(roots, start, end):
    """Every file under the roots last written between start and end, small enough to be a saved output."""
    for root in roots:
        if not os.path.isdir(root):
            continue
        for folder, _, names in os.walk(root):
            for name in names:
                path = os.path.join(folder, name)
                try:
                    st = os.stat(path)
                except OSError:
                    continue
                if stat.S_ISREG(st.st_mode) and st.st_size <= BIGGEST and start.timestamp() <= st.st_mtime <= end.timestamp():
                    yield path


def holder(text):
    """The family of the run that held the lock; 'unknown' when its owner file was already gone."""
    m = OWNER.match(text or "")
    return family(m.group(1)) if m else "unknown (the owner file was gone)"


def waits_in(path):
    out, first, who = [], None, None
    with open(path, errors="ignore") as f:
        for line in f:
            if "build lock:" not in line:
                continue
            m = LINE.match(line)
            if not m:
                continue
            h, mi, s = map(int, m.group(1).split(":"))
            t = h * 3600 + mi * 60 + s
            if m.group(3) is not None:
                if first is None:
                    first, who = t, m.group(3)
            elif first is not None:
                out.append(((t - first) % 86400, holder(who)))
                first = None
    return out


def read(roots, start, end):
    """Wait seconds by the family that held the lock, over the files written in the window."""
    by, seen = defaultdict(list), 0
    for path in files(roots, start, end):
        found = waits_in(path)
        seen += bool(found)
        for seconds, who in found:
            by[who].append(seconds)
    return by, seen
