"""Small files by design (27 Nov, FTT-415, shift-audit; the max sizes and exceptions he agreed on card FTT-416).

Sessions wait when two of them need the same file; small files with one topic each end most of that
(docs/design/file-split-scheme.md). Three counts in the health check (target_suite.py), each with a ceiling that only goes down:

  B18a  hand written files over their max. A NEW file over its max raises it and is refused at once.
  B18b  how far the files over their max go past it (lines for code, KB for tables). A file that is over today is held at its
        size: it may shrink, never grow. Until the jam is sent growing one only warns (WARN_UNTIL), so no urgent fix is refused.
  B18c  lines of the exception list (big-files.json) with no reason or no day he agreed.

An exception is a line in ONE list, docs/tools/architecture/big-files.json, never a raised max. To add to a file near its max,
first move a topic out of it (a partial file, one section per file). Tests: big_files_test.py (make big-files-test).
"""
import fnmatch
import json
import os
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
EXCEPTIONS = os.path.join(HERE, "big-files.json")
WARN_UNTIL = "2026-12-02"   # B18b warns before this day and refuses from it (FTT-416: "until the jam is sent on 1 Dec")
MARKER = ".health-tree"     # left by health.head_copy in its copy: the repo and the tree (a commit, or what is staged) it holds

# The max of each kind (FTT-416): (kind, lines or None, KB or None). Either limit passed is over.
CODE, TESTS, PYTHON, TABLE = ("code", 500, 40), ("tests", 500, 50), ("Python", 600, None), ("table", None, 40)
LOOKS = "unity/Assets/Hollowtide/World/Resources/World/Looks.json"


def kind_of(path):
    """The max a file is held to, or None when no max applies (pictures, models, maps, anything not hand written code or table)."""
    name = os.path.basename(path)
    if path.endswith(".cs"):
        return TESTS if path.startswith("sim-tests/") or "Tests" in name else CODE
    if path.endswith(".py"):
        return PYTHON
    if path == LOOKS or (path.startswith("content/") and path.count("/") == 1 and path.endswith(".json")):
        return TABLE
    return None


def exceptions(path=EXCEPTIONS):
    return json.load(open(path)).get("exceptions", []) if os.path.exists(path) else []


def excepted(path, lines):
    return any(fnmatch.fnmatch(path, e.get("path", "")) for e in lines)


def over(path, n_lines, n_bytes):
    """How far a file passes its max: lines over for code and tools, KB over (rounded up) for tables; 0 when under it.
    A code file over only by its KB counts 1, so it is still seen."""
    kind = kind_of(path)
    if not kind:
        return 0
    _, max_lines, max_kb = kind
    by_lines = max(0, n_lines - max_lines) if max_lines else 0
    by_kb = max(0, -(-(n_bytes - max_kb * 1000) // 1000)) if max_kb else 0
    if max_lines:
        return by_lines or (1 if by_kb else 0)
    return by_kb


def measure(files, lines):
    """files: [(path, lines, bytes)]; lines: the exception list. (files over, how far over in all, examples)."""
    found = sorted(((over(p, n, b), p, n, b) for p, n, b in files if not excepted(p, lines)), reverse=True)
    found = [f for f in found if f[0] > 0]
    unit = lambda p: "KB" if kind_of(p) is TABLE else "lines"
    examples = [f"{p}: {n} lines, {round(b / 1000)} KB, {o} {unit(p)} over its max" for o, p, n, b in found]
    return len(found), sum(f[0] for f in found), examples


def bad_lines(lines):
    """Exception lines with no reason or no day he agreed (refused), as examples."""
    return [f"{e.get('path', '(no path)')}: " + ("no reason" if not e.get("reason") else "no day agreed")
            for e in lines if not e.get("path") or not e.get("reason") or not e.get("agreed")]


def tracked(root):
    """[(path, lines, bytes)] of the files the size rule looks at. In a copy made by the health check (a marker names its repo and
    tree), read from git, so every folder counts even where the copy holds only some; else the files git tracks in this checkout."""
    marker = os.path.join(root, MARKER)
    if os.path.exists(marker):
        repo, tree = open(marker).read().split("\n")[:2]
        return from_git(repo, tree)
    ls = subprocess.run(["git", "-C", root, "ls-files", "-z"], capture_output=True)
    paths = [p for p in ls.stdout.decode(errors="ignore").split("\0") if p] if ls.returncode == 0 else walk(root)
    out = []
    for p in paths:
        full = os.path.join(root, p)
        if kind_of(p) and os.path.isfile(full):
            data = open(full, "rb").read()
            out.append((p, data.count(b"\n"), len(data)))
    return out


def walk(root):
    return [os.path.relpath(os.path.join(d, f), root) for d, _, fs in os.walk(root) for f in fs if "/.git" not in d]


def from_git(repo, tree):
    ls = subprocess.run(["git", "-C", repo, "ls-tree", "-r", "-l", "-z", tree], capture_output=True, check=True)
    blobs = []
    for entry in ls.stdout.decode(errors="ignore").split("\0"):
        if not entry:
            continue
        meta, path = entry.split("\t", 1)
        mode, typ, sha, size = meta.split()
        if typ == "blob" and kind_of(path):
            blobs.append((path, sha, int(size)))
    cat = subprocess.run(["git", "-C", repo, "cat-file", "--batch"], input="".join(s + "\n" for _, s, _ in blobs).encode(),
                         capture_output=True, check=True).stdout
    out, at = [], 0
    for path, sha, size in blobs:
        head_end = cat.index(b"\n", at)
        body = cat[head_end + 1: head_end + 1 + size]
        at = head_end + 1 + size + 1
        out.append((path, body.count(b"\n"), size))
    return out
