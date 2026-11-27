#!/usr/bin/env python3
"""Split Parade.cs, the proof scenes' file, into partial files (27 Nov, FTT-392, shift-audit).

Parade.cs was the file most workers queued for (90 commits in four days, 12,790 lines): every new proof scene added its table
line, its scene function and often a helper to the same file. This tool moves each scene function, with the helpers that only
that scene uses, into its own partial file Parade.<Name>.cs beside it (as Parade.Fishing.cs already is). Parade.cs keeps the
scene table and every helper more than one scene uses. Nothing else changes: the same methods, the same text, only the file.

    python3 -I unity/tools/parade_split.py --report        what would move, nothing written
    python3 -I unity/tools/parade_split.py --write [N]     move the N largest scenes (all when N is left out)

A member is found by its indentation (8 spaces inside the class) and its braces; comments, strings and character literals
are skipped when the braces are counted. A helper moves with a scene only when no other member of the class names it.
"""
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GAME = os.path.join(ROOT, "unity", "Assets", "Hollowtide", "World", "Game")
PARADE = os.path.join(GAME, "Parade.cs")
HEAD = re.compile(r"^        (?:\[[^\]]*\]\s*)*(?:(?:public|private|internal|protected|static|readonly|const|override|async|unsafe|new|sealed|partial)\s+)*"
                  r"[A-Za-z_][A-Za-z0-9_<>,\[\]\.\? ()]*?\s+([A-Za-z_][A-Za-z0-9_]*)\s*(?:<[^>]*>)?\s*\(")
SCENE = re.compile(r'"([a-z0-9*-]+)" => ([A-Z][A-Za-z0-9_]*)\(')


def strip_code(line, state):
    """The line with comments, strings and char literals blanked; state carries an open /* comment across lines."""
    out, i, n = [], 0, len(line)
    while i < n:
        if state["block"]:
            end = line.find("*/", i)
            if end < 0:
                return "".join(out)
            state["block"] = False
            i = end + 2
            continue
        c = line[i]
        if line.startswith("//", i):
            break
        if line.startswith("/*", i):
            state["block"] = True
            i += 2
            continue
        if c == '"' or (c == "@" and i + 1 < n and line[i + 1] == '"') or (c == "$" and i + 1 < n and line[i + 1] == '"'):
            verbatim = c == "@"
            i += 2 if c in "@$" else 1
            while i < n:
                if line[i] == "\\" and not verbatim:
                    i += 2
                    continue
                if line[i] == '"':
                    i += 1
                    break
                i += 1
            out.append('""')
            continue
        if c == "'":
            j = line.find("'", i + 2 if i + 1 < n and line[i + 1] == "\\" else i + 1)
            i = (j + 1) if j > 0 else n
            out.append("' '")
            continue
        out.append(c)
        i += 1
    return "".join(out)


def members(lines):
    """[(name, first line index, last line index)] of the class's methods, the comment lines above each included."""
    found, i, state = [], 0, {"block": False}
    while i < len(lines):
        m = HEAD.match(lines[i])
        if not m or lines[i].rstrip().endswith(";"):
            strip_code(lines[i], state)
            i += 1
            continue
        start = i
        while start > 0 and lines[start - 1].strip().startswith(("//", "[")):
            start -= 1
        depth, j, opened = 0, i, False
        while j < len(lines):
            code = strip_code(lines[j], state)
            depth += code.count("{") - code.count("}")
            opened = opened or "{" in code or "=>" in code
            if opened and depth == 0 and (code.rstrip().endswith("}") or code.rstrip().endswith(";")):
                break
            j += 1
        found.append((m.group(1), start, j))
        i = j + 1
    return found


def plan(text):
    lines = text.split("\n")
    table = dict((fn, name) for name, fn in SCENE.findall(text))
    mems = members(lines)
    bodies = {name: "\n".join(lines[a:b + 1]) for name, a, b in mems}
    word = {name: re.compile(r"\b" + re.escape(name) + r"\b") for name, _, _ in mems}
    moves = []
    for name, a, b in mems:
        if name not in table:
            continue
        mine = [name]
        for other, oa, ob in mems:
            if other == name or other in table or not word[other].search(bodies[name]):
                continue
            users = [u for u in bodies if u != other and word[other].search(bodies[u])]
            if users == [name] and not word[other].search("\n".join(lines[:mems[0][1]])):
                mine.append(other)
        moves.append((table[name], name, mine, sum(b2 - a2 + 1 for n2, a2, b2 in mems if n2 in mine)))
    return lines, mems, sorted(moves, key=lambda m: -m[3])


def file_name(fn):
    base = re.sub(r"Scene$", "", fn)
    return os.path.join(GAME, f"Parade.{base}.cs")


def main():
    text = open(PARADE).read()
    lines, mems, moves = plan(text)
    if "--report" in sys.argv:
        total = sum(m[3] for m in moves)
        print(f"Parade.cs: {len(lines)} lines, {len(mems)} methods, {len(moves)} scene functions found, {total} lines would move")
        for scene, fn, mine, n in moves[:25]:
            taken = "exists, skipped" if os.path.exists(file_name(fn)) else ""
            print(f"  {n:5} lines  {scene:16} {fn} (+{len(mine) - 1} helpers) {taken}")
        return
    if "--write" not in sys.argv:
        print(__doc__)
        return
    k = sys.argv.index("--write")
    limit = int(sys.argv[k + 1]) if len(sys.argv) > k + 1 and sys.argv[k + 1].isdigit() else len(moves)
    spans = {name: (a, b) for name, a, b in mems}
    drop, written = set(), []
    for scene, fn, mine, n in moves[:limit]:
        path = file_name(fn)
        if os.path.exists(path):
            continue
        body = []
        for name in mine:
            a, b = spans[name]
            body.append("\n".join(lines[a:b + 1]))
            drop.update(range(a, b + 1))
        usings = "".join(l + "\n" for l in lines if l.startswith("using "))   # exactly Parade.cs's own, so no name means something new
        header = (usings + "\nnamespace Hollowtide.World\n{\n"
                  f"    // The \"{scene}\" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).\n"
                  "    public sealed partial class Parade\n    {\n")
        open(path, "w").write(header + "\n\n".join(body) + "\n    }\n}\n")
        written.append(os.path.relpath(path, ROOT))
    kept = [l for i, l in enumerate(lines) if i not in drop]
    out = re.sub(r"\n{3,}", "\n\n", "\n".join(kept))
    open(PARADE, "w").write(out)
    print(f"moved {len(written)} scenes; Parade.cs now {len(out.splitlines())} lines")
    for w in written:
        print("  " + w)


if __name__ == "__main__":
    main()
