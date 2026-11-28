"""FTT-449: make test-history, the questions asked of tmp/test-history.sqlite, answered in plain words.

  make test-history                                   what is recorded, and the tests that failed in the last 7 days
  make test-history ARGS='--failed [--since D] [--until D]'     every failure in the window: when, test, commit, who, first line
  make test-history ARGS='--never-failed --since D'   tests that passed and never failed since D, the costliest first
  make test-history ARGS='--test <part of a name>'    one test's own history

D is a day (2026-11-20) or a day and time (2026-11-28T14:00). It sweeps the proof scene and commit gate logs first, so
those runs are in too (--no-sweep skips it). TOP=<n> (or --top n) shows more lines.
"""
import os
import sys
from datetime import datetime, timedelta

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import record  # noqa: E402
import store  # noqa: E402


def short(test):
    """Hollowtide.Sim.Tests.Game.SaveTests.Some_test -> SaveTests.Some_test; bot and scene names stay as they are."""
    if " " in test.split("(")[0]:
        return test
    parts = test.split("(")[0].split(".")
    return ".".join(parts[-2:]) + ("(" + test.split("(", 1)[1] if "(" in test else "")


def opt(argv, name, default=None):
    return argv[argv.index(name) + 1] if name in argv and argv.index(name) + 1 < len(argv) else default


def day(text):
    return datetime.fromisoformat(text.replace(" ", "T")).isoformat(timespec="seconds")


def mins(seconds):
    return f"{seconds:.0f} s" if seconds < 120 else f"{seconds / 60:.1f} min"


def failed(db, since, until, top):
    rows = db.execute("SELECT r.at, r.test, r.family, u.commit_id, u.dirty, u.who, r.failure FROM results r JOIN runs u ON u.id = r.run"
                      " WHERE r.passed = 0 AND r.at >= ? AND r.at < ? ORDER BY r.at DESC", (since, until)).fetchall()
    tests = {r[1] for r in rows}
    print(f"Failed from {since[:16].replace('T', ' ')} to {'now' if until == '9999' else until[:16].replace('T', ' ')}: {len(rows)} failures of {len(tests)} tests.")
    for at, test, fam, commit, dirty, who, why in rows[:top]:
        tree = f"{commit or '?'}{' + changes' if dirty == 'dirty' else ''}"
        print(f"  {at[5:16].replace('T', ' ')}  {short(test)}  [{fam}]  on {tree}, run by {who or 'unknown'}")
        if why:
            print(f"      {why[:160]}")
    if len(rows) > top:
        print(f"  ... {len(rows) - top} more (--top {len(rows)})")


def never_failed(db, since, top):
    rows = db.execute("SELECT test, min(family), count(*), sum(coalesce(seconds, 0)), count(seconds) FROM results WHERE at >= ?"
                      " GROUP BY test HAVING sum(1 - passed) = 0 ORDER BY sum(coalesce(seconds, 0)) DESC, count(*) DESC",
                      (since,)).fetchall()
    total = sum(r[3] for r in rows)
    print(f"Never failed since {since[:16]}: {len(rows)} tests, together {mins(total)} of test time.")
    print("  seconds   runs  test  [family]  (no time: the runner does not time each test)")
    for test, fam, runs, secs, timed in rows[:top]:
        print(f"  {f'{secs:7.1f}' if timed else '      -'}  {runs:>5}  {short(test)}  [{fam}]")
    if len(rows) > top:
        print(f"  ... {len(rows) - top} more (--top {len(rows)})")


def one(db, part, top):
    rows = db.execute("SELECT r.at, r.test, r.passed, r.seconds, u.commit_id, u.dirty, u.who, r.failure FROM results r JOIN runs u"
                      " ON u.id = r.run WHERE r.test LIKE ? ORDER BY r.at DESC", (f"%{part}%",)).fetchall()
    tests = sorted({r[1] for r in rows})
    if not rows:
        print(f"No test with '{part}' in its name is recorded.")
        return
    bad = sum(1 for r in rows if not r[2])
    print(f"'{part}': {len(tests)} tests, {len(rows)} results, {bad} failed.")
    if len(tests) > 1:
        for t in tests[:10]:
            print(f"  {short(t)}")
    for at, test, ok, secs, commit, dirty, who, why in rows[:top]:
        s = f"{secs:.1f} s" if secs is not None else ""
        tree = f"{commit or '?'}{' + changes' if dirty == 'dirty' else ''}"
        print(f"  {at[5:16].replace('T', ' ')}  {'pass' if ok else 'FAIL'}  {s:>8}  {short(test) if len(tests) > 1 else ''} on {tree}, {who or 'unknown'}")
        if not ok and why:
            print(f"      {why[:160]}")


def overview(db, top):
    first = db.execute("SELECT min(at) FROM runs").fetchone()[0] or "nothing yet"
    print(f"Test history (tmp/test-history.sqlite): {store.count(db)} results since {first[:16]}.")
    for fam, runs, n, bad in db.execute("SELECT u.family, count(DISTINCT u.id), count(r.run), sum(1 - r.passed) FROM runs u"
                                        " LEFT JOIN results r ON r.run = u.id GROUP BY u.family ORDER BY 3 DESC"):
        print(f"  {fam}: {runs} runs, {n} results, {bad or 0} failed")
    week = (datetime.now() - timedelta(days=7)).isoformat(timespec="seconds")
    failed(db, week, "9999", top)


def main(argv):
    top = int(opt(argv, "--top", os.environ.get("TOP") or 40))
    if "--no-sweep" not in argv:
        record.sweep(quiet=True)
    db = store.connect()
    since = day(opt(argv, "--since")) if opt(argv, "--since") else None
    if "--failed" in argv:
        failed(db, since or (datetime.now() - timedelta(days=7)).isoformat(timespec="seconds"),
               day(opt(argv, "--until")) if opt(argv, "--until") else "9999", top)
    elif "--never-failed" in argv:
        never_failed(db, since or "0000", top)
    elif "--test" in argv:
        one(db, opt(argv, "--test"), top)
    else:
        overview(db, top)


if __name__ == "__main__":
    main(sys.argv[1:])
