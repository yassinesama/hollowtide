"""No new red (28 Nov, FTT-448, the lead: tests already red at the last commit must not block every commit until they are fixed,
but a commit that turns a green test red is refused). Each test area keeps the names of its tests that are red today in
docs/tools/architecture/known-red/<area>.txt, one per line. The list only shrinks: a fixed test leaves it, nothing joins it.

    python3 -I known_red.py check <results.trx> <known list file>   exit 0 when every failed test is on the list; else prints the new reds
    python3 -I known_red.py list <results.trx>                      every failed test, sorted (to write a list once, from a run on a commit)
"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "tools", "test_times"))
import trx_run  # noqa: E402  the one reader of a results file (FTT-449)


def failed(trx):
    """The names of the failed tests in a dotnet test results file (.trx)."""
    return sorted({r["name"] for r in trx_run.results(trx)[1] if r["outcome"] == "Failed"})


def known(path):
    """The area's known red list through content_problems.known, the one reader of a known list; a missing list is empty here."""
    import content_problems
    try:
        return {l.strip() for l in content_problems.known(path)}
    except OSError:
        return set()


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "list":
        print("\n".join(failed(sys.argv[2])))
        return 0
    if len(sys.argv) >= 4 and sys.argv[1] == "check":
        red, ok = failed(sys.argv[2]), known(sys.argv[3])
        new = [n for n in red if n not in ok]
        if new:
            print(f"{len(new)} test(s) red that were green at the last commit:")
            print("\n".join("  " + n for n in new[:20]))
            return 1
        print(f"no new red ({len(red)} red, all on the known list)")
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())
