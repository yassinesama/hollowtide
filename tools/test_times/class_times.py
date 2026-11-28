"""FTT-434: the class times the longest first orderer reads (sim-tests/LongestFirst.cs).

One line per test class, "seconds TAB class name" (no namespace), longest first: the seconds of its tests added up, since a class's
tests run one after another on one core. Written from a whole rules run's results file by make test-times TRX=<file> CLASS_TIMES=1.
"""
from collections import defaultdict

from trx_run import results

TARGET = "sim-tests/fixtures/class-times.txt"


def write(trx, into):
    """Writes the list; returns how many classes it holds."""
    by = defaultdict(float)
    for r in results(trx)[1]:
        if r["seconds"] is not None:
            by[r["cls"]] += r["seconds"]
    rows = sorted(by.items(), key=lambda x: (-x[1], x[0]))
    with open(into, "w") as f:
        f.write("".join(f"{s:.1f}\t{c}\n" for c, s in rows))
    return len(rows)
