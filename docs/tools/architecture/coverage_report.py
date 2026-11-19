"""Reads a coverage file (cobertura XML, written by `dotnet test --collect "XPlat Code Coverage"`) and prints, short, which
rules files the tests run least. A file is only safe to refactor when its lines are run by a test that would notice a change.

    python3 -I docs/tools/architecture/coverage_report.py <folder or coverage.cobertura.xml> [how many files, default 15]

One line per file: share of its lines run, lines never run, path. Files under 40 lines are left out.
"""
import collections
import os
import sys
import xml.etree.ElementTree as ET


def newest(path):
    if os.path.isfile(path):
        return path
    best, when = None, 0
    for d, _, fs in os.walk(path):
        for f in fs:
            p = os.path.join(d, f)
            if f == "coverage.cobertura.xml" and os.path.getmtime(p) > when:
                best, when = p, os.path.getmtime(p)
    return best


def per_file(xml_path):
    """{file: (lines run, lines in all)}; a line counts as run when any class in the file ran it."""
    hits = collections.defaultdict(dict)
    for cls in ET.parse(xml_path).getroot().iter("class"):
        f = cls.get("filename")
        for line in cls.iter("line"):
            n = int(line.get("number"))
            hits[f][n] = max(hits[f].get(n, 0), int(line.get("hits")))
    return {f: (sum(1 for h in ls.values() if h > 0), len(ls)) for f, ls in hits.items()}


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    xml_path = newest(sys.argv[1])
    if not xml_path:
        print("no coverage.cobertura.xml under", sys.argv[1])
        return 2
    top = int(sys.argv[2]) if len(sys.argv) > 2 else 15
    files = per_file(xml_path)
    run = sum(a for a, _ in files.values())
    total = sum(b for _, b in files.values())
    print(f"rules lines run by the tests: {100 * run / max(1, total):.1f}% ({run} of {total}, {len(files)} files)")
    by_folder = collections.defaultdict(lambda: [0, 0])
    for f, (a, b) in files.items():
        key = "/".join(f.replace("\\", "/").split("/")[-2:-1]) or "."
        by_folder[key][0] += a
        by_folder[key][1] += b
    print("by folder: " + ", ".join(f"{k} {100 * a / max(1, b):.0f}%" for k, (a, b) in sorted(by_folder.items())))
    worst = sorted(((b - a, a, b, f) for f, (a, b) in files.items() if b >= 40), reverse=True)[:top]
    print(f"the {len(worst)} files with the most lines never run:")
    for missed, a, b, f in worst:
        print(f"  {100 * a / b:3.0f}%  {missed:5} never run  {f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
