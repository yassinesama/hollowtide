"""One test starter (28 Nov, FTT-425, his rule: do not repeat yourself; shift-audit's yes the same day).

Every rules test takes its game settings from sim-tests/TestGame.cs and writes only what differs. Before this, 255 test files built
their own SimOptions and 201 typed the fog line, so a setting every test needs had to be typed in every one of them.

  B19  files that set a shared game setting themselves: IgnoreFog or DebugRevealAll anywhere under sim-tests and tools/headless,
       or a SimOptions built by hand (new SimOptions) under sim-tests. The starter itself is left out. Comment lines do not count.

tools/headless builds its own SimOptions on purpose (the bot tools set real tool options), so only the fog words count there.
"""
import os
import re

STARTER = "sim-tests/TestGame.cs"
SHARED = re.compile(r"\b(?:IgnoreFog|DebugRevealAll)\b")
BY_HAND = re.compile(r"\bnew\s+SimOptions\b")
SKIP = ("/bin/", "/obj/", "/.build/")


def files(root, rel):
    for d, _, fs in os.walk(os.path.join(root, rel)):
        if any(s in d + "/" for s in SKIP):
            continue
        for f in sorted(fs):
            if f.endswith(".cs"):
                yield os.path.join(d, f)


def count(root):
    """(files outside the starter that set a shared setting, one "path:line" per file)."""
    found = []
    for rel, words in (("sim-tests", (SHARED, BY_HAND)), ("tools/headless", (SHARED,))):
        for p in files(root, rel):
            name = os.path.relpath(p, root)
            if name == STARTER:
                continue
            for n, line in enumerate(open(p, errors="ignore"), 1):
                s = line.strip()
                if s and not s.startswith("//") and any(w.search(line) for w in words):
                    found.append(f"{name}:{n}")
                    break
    return len(found), found
