"""FTT-433: one rules test run, from its results file (dotnet test --logger trx).

xUnit runs the classes side by side, one class per core, a class's tests one after another. The trx writes the moment a
result is reported as both its start and its end, so a test starts at its end minus its duration. From that: the run's
length (the file's own start and finish), the work (all durations added), the tail (the seconds with fewer than 6 tests at once,
the cores left idle at the end) and the longest tests. Replaces the old tools/test-times.py.
"""
import re
import xml.etree.ElementTree as ET
from collections import defaultdict
from datetime import datetime

NS = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
FEW = 6     # fewer tests than this at once counts as the tail
CORES = 12  # this Mac: 6 fast cores and 6 slower ones


def seconds(text):
    h, m, s = text.split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def stamp(text):
    return datetime.fromisoformat(re.sub(r"(\.\d{6})\d*", r"\1", text)).timestamp()


def results(path):
    """The one reader of a results file (FTT-449 shares it): (times, rows). times holds the run's start and finish (epoch
    seconds); each row is a dict: cls, name, outcome (Passed, Failed, NotExecuted), seconds and end (None when not run),
    failure (the first line of the error message, or "")."""
    root = ET.parse(path).getroot()
    cls = {d.get("id"): d.find(NS + "TestMethod").get("className").split(".")[-1] for d in root.iter(NS + "UnitTest")}
    rows = []
    for r in root.iter(NS + "UnitTestResult"):
        msg = r.find(f"{NS}Output/{NS}ErrorInfo/{NS}Message")
        text = (msg.text or "").strip() if msg is not None else ""
        rows.append({"cls": cls.get(r.get("testId"), "?"), "name": r.get("testName"), "outcome": r.get("outcome") or "?",
                     "seconds": seconds(r.get("duration")) if r.get("duration") else None,
                     "end": stamp(r.get("endTime")) if r.get("endTime") else None,
                     "failure": text.splitlines()[0][:300] if text else ""})
    times = root.find(NS + "Times")
    return {"start": stamp(times.get("start")), "finish": stamp(times.get("finish"))}, rows


class Run:
    def __init__(self, path):
        times, rows = results(path)
        self.tests = [(r["seconds"], r["cls"], r["name"], r["end"] - r["seconds"], r["end"])   # (seconds, class, name, start, end)
                      for r in rows if r["seconds"] is not None and r["end"] is not None]
        self.t0 = min(t[3] for t in self.tests)
        self.length = times["finish"] - times["start"]
        self.work = sum(t[0] for t in self.tests)
        self.at_once = self._at_once()

    def _at_once(self):
        """Seconds spent with N tests running at once."""
        ev = sorted([(t[3], 1) for t in self.tests] + [(t[4], -1) for t in self.tests])
        busy, n, last = defaultdict(float), 0, None
        for t, d in ev:
            if last is not None:
                busy[n] += t - last
            n += d
            last = t
        return busy

    def tail(self):
        return sum(s for n, s in self.at_once.items() if 0 < n < FEW)

    def tail_start(self):
        """The first moment after which fewer than FEW tests run for good."""
        ev = sorted([(t[3], 1) for t in self.tests] + [(t[4], -1) for t in self.tests])
        n, start = 0, None
        for t, d in ev:
            n += d
            if n < FEW and start is None:
                start = t
            elif n >= FEW:
                start = None
        return (start or self.t0) - self.t0

    def classes(self):
        by = defaultdict(float)
        for t in self.tests:
            by[t[1]] += t[0]
        return sorted(by.items(), key=lambda x: -x[1])


def show(path, top, out):
    run = Run(path)
    out(f"Rules run {path}")
    out(f"  {len(run.tests)} tests, test run {run.length:.0f} s (the results file's start to finish)")
    out(f"  work {run.work:.0f} s added up, {run.work / CORES:.0f} s if spread over {CORES} cores")
    out(f"  tail {run.tail():.0f} s with fewer than {FEW} tests at once, from {run.tail_start():.0f} s to the end;"
        f" {run.at_once.get(1, 0):.0f} s with only one")
    heavy = [t for t in run.tests if t[0] > 10]
    out(f"  {len(heavy)} tests over 10 s, {sum(t[0] for t in heavy):.0f} s of the work")
    out(f"  longest {top} tests (seconds, start to end from the first test's start):")
    for d, c, n, s, e in sorted(run.tests, reverse=True)[:top]:
        out(f"    {d:6.1f}  {s - run.t0:5.0f} to {e - run.t0:5.0f}  {c}: {n.split(c + '.', 1)[-1][:90]}")
    out("  classes by time:")
    for c, d in run.classes()[:10]:
        out(f"    {d:6.1f}  {c}")
