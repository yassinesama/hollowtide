"""The share of the bot code's lines the bot tests run (FTT-441, 28 Nov). Reads a cobertura coverage file written by
`bash tools/headless/bots_coverage.sh` and prints, short, the area's share and the bot files the tests run least.

    [BOTS_COVER_FILES=a.cs,b.cs] python3 -I tools/headless/bots_coverage.py <coverage.cobertura.xml> [how many files, default 20]

The area is the bot code: sim/Game/Bot*.cs and tools/headless/*.cs, the bot tests themselves (BotTests*.cs) left out.
"""
import collections
import os
import sys
import xml.etree.ElementTree as ET


def in_area(path):
    p = "/" + path.replace("\\", "/").lstrip("/")   # coverlet writes paths from its source root, with no leading slash
    name = os.path.basename(p)
    if name.startswith("BotTests") or not name.endswith(".cs"):
        return False
    return ("/sim/Game/" in p and name.startswith("Bot")) or "/tools/headless/" in p


def per_file(xml_path):
    """{file: (lines run, lines in all)}; a line counts as run when any class of the file ran it."""
    hits = collections.defaultdict(dict)
    for cls in ET.parse(xml_path).getroot().iter("class"):
        f = cls.get("filename") or ""
        if not in_area(f):
            continue
        for line in cls.iter("line"):
            n = int(line.get("number"))
            hits[f][n] = max(hits[f].get(n, 0), int(line.get("hits")))
    return {f: (sum(1 for h in ls.values() if h > 0), len(ls)) for f, ls in hits.items()}


def main():
    if len(sys.argv) < 2 or not os.path.isfile(sys.argv[1]):
        print(__doc__)
        return 2
    top = int(sys.argv[2]) if len(sys.argv) > 2 else 20
    files = per_file(sys.argv[1])
    run = sum(a for a, _ in files.values())
    total = sum(b for _, b in files.values())
    print(f"bot code lines run by the bot tests: {100 * run / max(1, total):.1f}% ({run} of {total}, {len(files)} files)")
    for folder in ("sim/Game", "tools/headless"):
        a = sum(x for f, (x, _) in files.items() if "/" + folder + "/" in "/" + f.replace("\\", "/"))
        b = sum(y for f, (_, y) in files.items() if "/" + folder + "/" in "/" + f.replace("\\", "/"))
        print(f"  {folder}: {100 * a / max(1, b):.1f}% ({a} of {b})")
    worst = sorted(((b - a, a, b, f) for f, (a, b) in files.items() if b >= 40), reverse=True)[:top]
    print(f"the {len(worst)} bot files with the most lines never run:")
    for missed, a, b, f in worst:
        print(f"  {100 * a / b:3.0f}%  {missed:5} never run  {os.path.basename(f)}")
    # BOTS_COVER_FILES="PlanBot.Aim.cs,PlanBot.Gates.cs": those files' own lines, whatever their size.
    for name in filter(None, os.environ.get("BOTS_COVER_FILES", "").split(",")):
        for f, (a, b) in files.items():
            if os.path.basename(f) == name:
                print(f"  {name}: {100 * a / max(1, b):.1f}% ({a} of {b} lines run)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
