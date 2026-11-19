"""Sets aside the test methods that FAILED in a test run (a .trx results file), after the data they read was retired.

    python3 -I docs/tools/architecture/retire_tests.py <group> <results.trx> [--dry]

For every failed test it finds the method in sim-tests/**/<Class>.cs, cuts it out with its attributes and the comment
above it, and appends the cut text to retired/<group>/removed-tests/<Class>.txt (text, so nothing compiles it).
A test class left with no test keeps compiling; an empty file is reported so it can be retired too.
Only use it right after retiring data: a failure for any other reason is a bug to fix, not a test to remove.
"""
import collections
import os
import re
import sys
import xml.etree.ElementTree as ET

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
TESTS = os.path.join(ROOT, "sim-tests")


def failed(trx):
    ns = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
    names = set()
    for r in ET.parse(trx).getroot().iterfind(".//t:UnitTestResult", ns):
        if r.get("outcome") == "Failed":
            full = r.get("testName").split("(")[0]
            cls, method = full.rsplit(".", 1)
            names.add((cls.rsplit(".", 1)[-1], method))
    return names


def find_file(cls):
    for d, _, fs in os.walk(TESTS):
        if "/bin" in d or "/obj" in d:
            continue
        for f in fs:
            if f.endswith(".cs") and re.search(r"\bclass\s+" + re.escape(cls) + r"\b", open(os.path.join(d, f), errors="ignore").read()):
                return os.path.join(d, f)
    return None


def cut(text, method):
    """(text without the method, the cut part) or (text, None)."""
    m = re.search(r"^[ \t]*public\s+(?:async\s+)?[\w<>\[\], .]+\s+" + re.escape(method) + r"\s*\(", text, re.M)
    if not m:
        return text, None
    lines = text[:m.start()].split("\n")
    # Walk back over the attributes and the comment that belong to the method.
    i = len(lines) - 1          # lines[-1] is "" (the text before the method's own line start)
    j = i - 1
    while j >= 0 and (lines[j].strip().startswith(("[", "//")) or (lines[j].strip() and lines[j].strip()[0] in "(\"" ) or lines[j].strip().endswith(",")):
        j -= 1
    start = len("\n".join(lines[:j + 1])) + (1 if j >= 0 else 0)
    # Forward to the end of the body: an expression body ends at ';', a block at its matching brace.
    k = text.index("(", m.start())
    depth, pos, in_str, in_chr, in_line, in_block = 0, k, False, False, False, False
    end = None
    seen_brace = False
    while pos < len(text):
        c, nxt = text[pos], text[pos + 1] if pos + 1 < len(text) else ""
        if in_line:
            if c == "\n":
                in_line = False
        elif in_block:
            if c == "*" and nxt == "/":
                in_block = False
                pos += 1
        elif in_str:
            if c == "\\":
                pos += 1
            elif c == '"':
                in_str = False
        elif in_chr:
            if c == "\\":
                pos += 1
            elif c == "'":
                in_chr = False
        elif c == "/" and nxt == "/":
            in_line = True
        elif c == "/" and nxt == "*":
            in_block = True
        elif c == '"':
            in_str = True
        elif c == "'":
            in_chr = True
        elif c in "({[":
            depth += 1
            seen_brace = seen_brace or c == "{"
        elif c in ")}]":
            depth -= 1
            if depth == 0 and c == "}" and seen_brace:
                end = pos + 1
                break
        elif c == ";" and depth == 0 and not seen_brace:
            end = pos + 1
            break
        pos += 1
    if end is None:
        return text, None
    while end < len(text) and text[end] in " \t":
        end += 1
    if end < len(text) and text[end] == "\n":
        end += 1
    part = text[start:end]
    rest = text[:start] + text[end:]
    rest = re.sub(r"\n[ \t]*\n[ \t]*\n", "\n\n", rest)
    return rest, part


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    group, trx, dry = sys.argv[1], sys.argv[2], "--dry" in sys.argv
    by_class = collections.defaultdict(set)
    for cls, method in failed(trx):
        by_class[cls].add(method)
    out_dir = os.path.join(ROOT, "retired", group, "removed-tests")
    done, missed, empty = 0, [], []
    for cls in sorted(by_class):
        path = find_file(cls)
        if not path:
            missed += [f"{cls}.{m} (class not found)" for m in by_class[cls]]
            continue
        text = open(path).read()
        parts = []
        for method in sorted(by_class[cls]):
            text, part = cut(text, method)
            if part is None:
                missed.append(f"{cls}.{method}")
            else:
                parts.append(part)
                done += 1
        if not re.search(r"\[(Fact|Theory)", text):
            empty.append(os.path.relpath(path, ROOT))
        if parts and not dry:
            os.makedirs(out_dir, exist_ok=True)
            with open(os.path.join(out_dir, cls + ".txt"), "a") as o:
                o.write(f"// cut from {os.path.relpath(path, ROOT)}\n" + "\n".join(parts) + "\n")
            open(path, "w").write(text)
    print(f"{done} test methods set aside in retired/{group}/removed-tests ({'dry run' if dry else 'written'}); not found: {len(missed)}")
    for m in missed[:10]:
        print("  not found: " + m)
    for e in empty:
        print("  no test left in: " + e)
    return 0


if __name__ == "__main__":
    sys.exit(main())
