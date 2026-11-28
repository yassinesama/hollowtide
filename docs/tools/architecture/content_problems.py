"""The content check's known problems (28 Nov, FTT-448 follow up; the lead: content/check.py crashed for 15 h and nobody saw it).

content/check.py prints either "all content checks passed" or "<N> problem(s):" and then one problem per line, two spaces first.
The texts name maps, tiles and rows, never a measured number, so the same problem prints the same line on every run. The commit gate
runs check.py on the commit's content and compares its lines with docs/tools/architecture/known-red/content.txt (the problems at the
last commit): a problem already there passes, a new one refuses the commit and is named, a crash (neither verdict line) refuses too.

  python3 -I content_problems.py check <check.py output> <known list>   exit 0 when every problem is known, 1 otherwise
  python3 -I content_problems.py list <check.py output>                the problems, one per line (to fill the known list)
"""

import sys


def problems(text):
    """The problem lines of one check.py output: [] when it passed, None when it gave no verdict (a crash, a cut run)."""
    lines = text.splitlines()
    if any(line.startswith("all content checks passed") for line in lines):
        return []
    for i, line in enumerate(lines):
        if line.rstrip().endswith("problem(s):"):
            return [p[2:] for p in lines[i + 1:] if p.startswith("  ") and p.strip()]
    return None


def known(path):
    """The known list: one problem per line, lines starting with # are the header."""
    with open(path, encoding="utf-8") as f:
        return {line.rstrip("\n") for line in f if line.strip() and not line.startswith("#")}


def main(argv):
    if len(argv) < 3 or argv[1] not in ("check", "list"):
        print(__doc__)
        return 2
    with open(argv[2], encoding="utf-8", errors="replace") as f:
        text = f.read()
    found = problems(text)
    if found is None:
        print("FAIL content check gave no verdict (it crashed or was cut); its last lines:")
        for line in text.splitlines()[-6:]:
            print("  " + line)
        return 1
    if argv[1] == "list":
        for p in sorted(set(found)):
            print(p)
        return 0
    old = known(argv[3]) if len(argv) > 3 else set()
    new = sorted(set(found) - old)
    for p in new[:12]:
        print("FAIL new content problem: " + p)
    if len(new) > 12:
        print(f"FAIL and {len(new) - 12} more new content problems")
    print(f"content check: {len(found)} problems, {len(set(found)) - len(new)} known, {len(new)} new")
    return 1 if new else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
