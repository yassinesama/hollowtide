"""No new red (28 Nov, FTT-448, the lead: tests already red at the last commit must not block every commit until they are fixed,
but a commit that turns a green test red is refused). Each test area keeps the names of its tests that are red today in
docs/tools/architecture/known-red/<area>.txt, one per line. The list only shrinks: a fixed test leaves it, nothing joins it.

    python3 -I known_red.py check <results.trx> <known list file>   exit 0 when every failed test is on the list; else prints the new reds
    python3 -I known_red.py list <results.trx>                      every failed test, sorted (to write a list once, from a run on a commit)
"""
import sys
import xml.etree.ElementTree as ET


def failed(trx):
    """The names of the failed tests in a dotnet test results file (.trx)."""
    names = set()
    for el in ET.parse(trx).getroot().iter():
        if el.tag.endswith("UnitTestResult") and el.get("outcome") == "Failed":
            names.add(el.get("testName"))
    return sorted(names)


def known(path):
    try:
        return {l.strip() for l in open(path) if l.strip() and not l.startswith("#")}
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
