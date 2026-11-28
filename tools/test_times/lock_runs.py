"""FTT-433: what the build lock ran, from the machine recorder logs (~/Library/Logs/hollowtide/machine/<date>.log).

unity/tools/machine-recorder.sh writes "recorder started for: <command>" when a run takes the lock, "recorder stopped" when
it ends, and one "step:" line every 5 s while it runs. Starts and stops carry no run number, so a run's own length is exact
only when it ran alone (nothing else started before it stopped): the medians are taken from those runs. The time the lock
was held at all is exact (a count of open runs). The files are read as one stream in date order, so a run over midnight
keeps its start.
"""
import os
import re
from collections import defaultdict
from datetime import datetime

from shared import clock, family

LINE = re.compile(r"(\d\d:\d\d:\d\d) (recorder started for: (.*)|recorder stopped|step: ([^|]*))")


def events(folder):
    """Every start, stop and step of the recorder logs in the folder, oldest first."""
    out = []
    for name in sorted(os.listdir(folder)):
        m = re.fullmatch(r"(\d{4}-\d\d-\d\d)\.log", name)
        if not m:
            continue
        day = datetime.strptime(m.group(1), "%Y-%m-%d")
        with open(os.path.join(folder, name), errors="ignore") as f:
            for line in f:
                hit = LINE.match(line.rstrip("\n"))
                if not hit:
                    continue
                t = clock(day, hit.group(1))
                if hit.group(3) is not None:
                    out.append((t, "start", hit.group(3).strip()))
                elif hit.group(2) == "recorder stopped":
                    out.append((t, "stop", None))
                else:
                    out.append((t, "step", hit.group(4).strip()))
    return out


class Runs:
    """The runs of one window: count per family, exact lengths of the runs alone, the time held, what the steps saw."""

    def __init__(self):
        self.count = defaultdict(int)
        self.alone = defaultdict(list)
        self.held = 0.0
        self.steps = defaultdict(int)
        self.scenes = defaultdict(int)


def read(folder, start, end):
    runs = Runs()
    depth, since, first_cmd, first_t, alone = 0, None, None, None, False
    for t, kind, what in events(folder):
        inside = start <= t <= end
        if kind == "start":
            if inside:
                runs.count[family(what)] += 1
            if depth == 0:
                since, first_cmd, first_t, alone = t, what, t, True
            else:
                alone = False
            depth += 1
        elif kind == "stop":
            if depth == 0:
                continue
            depth -= 1
            if depth == 0:
                runs.held += max(0.0, (min(t, end) - max(since, start)).total_seconds())
                if alone and start <= first_t <= end:
                    runs.alone[family(first_cmd)].append((t - first_t).total_seconds())
        elif depth > 0 and inside:
            seen(runs, what)
    return runs


def seen(runs, step):
    """One 5 s sample: the step itself (scenes named as one 'scene'), and each scene it names."""
    runs.steps[re.sub(r"scene [a-z0-9 ]+", "scene", step)] += 5
    for group in re.findall(r"scene ([a-z0-9 ]+)", step):
        for name in group.split():
            if name not in ("build", "smoke", "shader", "step"):
                runs.scenes[name] += 5
