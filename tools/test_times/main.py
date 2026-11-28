#!/usr/bin/env python3
"""FTT-433: make test-times, the one ruler for every test speed step (docs/design/test-speed.md).

Reads only logs we already keep, takes no lock, runs nothing:
  the machine recorder logs (~/Library/Logs/hollowtide/machine): every run in the build lock, by family
  the saved outputs of with-lock.sh (tmp/ and the sessions' scratch folders): the waits for the lock
  unity/Logs/parade: each proof scene's last run
  one rules test run's results file (--trx, else the newest make sim-test run's): its length, its tail, its longest tests

Usage: main.py [--from 2026-11-27T15:51] [--to 2026-11-28T12:27] [--trx file.trx [--class-times]] [--top 10] [--wait-days 7]
The window is the last 24 hours when --from is not given.
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import argparse  # noqa: E402
from datetime import datetime, timedelta  # noqa: E402

import class_times  # noqa: E402
import lock_runs  # noqa: E402
import lock_waits  # noqa: E402
import scenes  # noqa: E402
import trx_run  # noqa: E402
from shared import hours, median, when  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MACHINE = os.path.expanduser("~/Library/Logs/hollowtide/machine")
LAST = os.path.join(REPO, "tmp", "test-history", "last", "sim-test.trx")
SCRATCH = f"/private/tmp/claude-{os.getuid()}/" + REPO.replace("/", "-")


def families(runs, out):
    out(f"Lock held {runs.held:.0f} s = {hours(runs.held)}")
    out("Family | runs in the window | one run, median of the runs alone (n, max) | time in the window | share of the lock")
    rows = []
    for name, n in runs.count.items():
        alone = runs.alone.get(name, [])
        med = median(alone)
        rows.append((n * med, name, n, med, len(alone), max(alone, default=0)))
    for total, name, n, med, k, top in sorted(rows, reverse=True):
        share = f"{100 * total / runs.held:.0f}%" if runs.held else "-"
        one = f"{med:.0f} s ({k}, max {top:.0f} s)" if k else "no run alone"
        spent = hours(total) if k else "-"
        out(f"  {name} | {n} | {one} | {spent} | {share if k else '-'}")


def steps(runs, out):
    out("What the 5 s samples saw while the lock was held (seconds):")
    for k, v in sorted(runs.steps.items(), key=lambda x: -x[1])[:8]:
        out(f"  {v:6d}  {k}")
    if runs.scenes:
        out("  scenes: " + ", ".join(f"{k} {v} s" for k, v in sorted(runs.scenes.items(), key=lambda x: -x[1])[:10]))


def waits(by, files, days, out):
    every = [s for v in by.values() for s in v]
    out(f"Waits for the lock in the saved outputs of the last {days} days ({files} files): {len(every)} waits,"
        f" {sum(every):.0f} s = {hours(sum(every))}, median {median(every):.0f} s")
    for who, v in sorted(by.items(), key=lambda x: -sum(x[1])):
        out(f"  behind {who}: {len(v)} waits, {hours(sum(v))}, median {median(v):.0f} s, longest {max(v):.0f} s")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--from", dest="start")
    ap.add_argument("--to", dest="end")
    ap.add_argument("--trx")
    ap.add_argument("--top", type=int, default=10)
    ap.add_argument("--wait-days", type=int, default=7)
    ap.add_argument("--class-times", action="store_true", help="also write the class times of --trx for the longest first orderer")
    a = ap.parse_args(argv)
    if not a.trx and os.path.exists(LAST):
        a.trx = LAST                                                                          # the newest make sim-test run (FTT-449 keeps it)
    end = when(a.end) if a.end else datetime.now()
    start = when(a.start) if a.start else end - timedelta(hours=24)
    out = print

    out(f"Window {start:%d %b %H:%M} to {end:%d %b %H:%M} ({(end - start).total_seconds() / 3600:.1f} h)")
    out("")
    runs = lock_runs.read(MACHINE, start, end)
    families(runs, out)
    out("")
    steps(runs, out)
    out("")
    shots = scenes.read(os.path.join(REPO, "unity/Logs/parade"), start, end)
    out(f"Proof scenes whose last run was in the window ({len(shots)}), seconds from the app's start to the log's last write:")
    out("  " + ", ".join(f"{name} {s:.0f}" for s, name in shots[:15]))
    out("")
    by, files = lock_waits.read([os.path.join(REPO, "tmp"), SCRATCH], end - timedelta(days=a.wait_days), end)
    waits(by, files, a.wait_days, out)
    if a.trx and a.class_times:
        out("")
        out(f"Wrote {class_times.write(a.trx, os.path.join(REPO, class_times.TARGET))} class times to {class_times.TARGET}")
    if a.trx:
        out("")
        trx_run.show(a.trx, a.top, out)


if __name__ == "__main__":
    main()
