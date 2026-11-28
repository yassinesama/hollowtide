"""FTT-449: the recorder. Every test runner calls it once at its end (from its make target, never from a test).

  record.py dir                                 a fresh folder for one run's results file (tmp/test-history/runs/...)
  record.py trx <folder or file> --family <f>   records every results file there, keeps the newest as
                                                tmp/test-history/last/<make target>.trx, removes the run folder
  record.py bots <log> --family <f>             records the bot tests' ok and FAIL lines
  record.py sweep [--quiet]                     records what the runs outside make left behind: the proof scenes' logs
                                                (unity/Logs/parade), the commit gate's test logs (tmp/*-test-stamps), and any
                                                results file under tmp/ or sim-tests/TestResults. The first fill is one sweep;
                                                make test-history sweeps before it answers. A log already read adds nothing.

Never fails the run it records: a reading error prints one line and exits 0.
"""
import glob
import os
import re
import shutil
import sys
from datetime import datetime

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import readers  # noqa: E402
import store  # noqa: E402

RUNS = os.path.join(store.ROOT, "tmp", "test-history", "runs")
LAST = os.environ.get("TEST_HISTORY_LAST", os.path.join(store.ROOT, "tmp", "test-history", "last"))   # the newest results file of each family (make test-times reads it)
PARADE = os.path.join(store.ROOT, "unity", "Logs", "parade")
GATE = {"bots": ("commit gate: bot tests", readers.bots), "ui": ("commit gate: screen tests", readers.console),
        "sim": ("commit gate: rules tests", readers.console)}


def say(text, quiet=False):
    if not quiet:
        print(f"test history: {text}")


def add(db, family, source, read, path, context=None):
    start, seconds, rows = read(path)
    if start is None:
        return 0, 0
    ctx = context or {"commit_id": store.commit_at(start), "dirty": "", "who": ""}
    if not store.add_run(db, family, source, start, seconds, ctx, rows):
        return 0, 0
    return len(rows), sum(1 for r in rows if not r[1])


def new_dir():
    d = os.path.join(RUNS, datetime.now().strftime("%Y%m%d-%H%M%S") + f"-{os.getpid()}")
    os.makedirs(d, exist_ok=True)
    print(d)


def record_trx(target, family):
    files = [target] if target.endswith(".trx") else glob.glob(os.path.join(target, "**", "*.trx"), recursive=True)
    db, ctx, n, bad = store.connect(), store.now_context(), 0, 0
    before = store.count(db)
    for f in files:
        a, b = add(db, family, "trx " + f + f" {os.stat(f).st_mtime:.0f}", readers.trx, f, ctx)
        n, bad = n + a, bad + b
    if not files:
        say(f"no results file in {target} (the run stopped before its tests?)")
    else:
        say(f"{n} results of {family} added ({bad} failed), {before} before, {store.count(db)} now; {ctx['commit_id']}"
            f" {ctx['dirty']}, {ctx['who']}")
    if files:
        keep_last(max(files, key=os.path.getmtime), family)
    if os.path.isdir(target) and os.path.abspath(target).startswith(RUNS):
        shutil.rmtree(target, ignore_errors=True)


def last_name(family):
    """tmp/test-history/last/<the make target>.trx ("rules tests (make sim-test)" gives sim-test.trx)."""
    m = re.search(r"make ([\w-]+)", family)
    return os.path.join(LAST, (m.group(1) if m else re.sub(r"[^a-z0-9]+", "-", family.lower()).strip("-")) + ".trx")


def keep_last(path, family):
    os.makedirs(LAST, exist_ok=True)
    shutil.copyfile(path, last_name(family))


def record_bots(path, family):
    db, ctx = store.connect(), store.now_context()
    before = store.count(db)
    n, bad = add(db, family, f"bots {path} {datetime.now().isoformat()}", readers.bots, path, ctx)
    say(f"{n} results of {family} added ({bad} failed), {before} before, {store.count(db)} now; {ctx['commit_id']}"
        f" {ctx['dirty']}, {ctx['who']}")


def sweep(quiet=False):
    db = store.connect()
    before, done = store.count(db), {}

    def take(family, read, path, who):
        src = f"log {path} {os.stat(path).st_mtime:.0f}"
        start, _, _ = read(path)
        if start is None:
            return
        a, _ = add(db, family, src, read, path, {"commit_id": store.commit_at(start), "dirty": "", "who": who})
        done[family] = done.get(family, 0) + a

    for path in sorted(glob.glob(os.path.join(PARADE, "*.log"))):
        take("proof scene", readers.parade, path, "proof scene run")
    for area, (family, read) in GATE.items():
        for path in sorted(glob.glob(os.path.join(store.ROOT, "tmp", f"{area}-test-stamps", "*.log"))):
            take(family, read, path, "commit gate")
    trx = glob.glob(os.path.join(store.ROOT, "tmp", "**", "*.trx"), recursive=True) + \
        glob.glob(os.path.join(store.ROOT, "sim-tests", "TestResults", "**", "*.trx"), recursive=True)
    for path in sorted(p for p in trx if not os.path.abspath(p).startswith((RUNS, LAST))):
        take("rules tests, a results file found", readers.trx, path, "")
    if done:
        say(", ".join(f"{n} {f}" for f, n in done.items()) + f" read from logs; {before} before, {store.count(db)} now", quiet)
    return done


def main(argv):
    family = argv[argv.index("--family") + 1] if "--family" in argv else "tests"
    try:
        if argv[:1] == ["dir"]:
            new_dir()
        elif argv[:1] == ["trx"]:
            record_trx(argv[1], family)
        elif argv[:1] == ["bots"]:
            record_bots(argv[1], family)
        elif argv[:1] == ["sweep"]:
            sweep("--quiet" in argv)
        else:
            print(__doc__)
    except Exception as e:  # the recorder never fails the run it records
        say(f"not recorded ({type(e).__name__}: {e})")


if __name__ == "__main__":
    main(sys.argv[1:])
