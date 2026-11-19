"""19 Nov night (design, his no backward compat: the fire and ice elementals are out of the waves, so they leave content entirely).
Removes fire_elemental and ice_elemental from enemies.json, cast.json, advice.json, waves.json, the equilibrium map's endless mix,
check.py's counter matrix and the old page scripts' lists. sounds.json (shift-sound) and ui's test scenes are their owners' to drop.
Run once: python3 -I content/drop_elementals.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
GONE = ("fire_elemental", "ice_elemental")


def rewrite(name, fn):
    p = os.path.join(HERE, name)
    s = open(p).read()
    s2 = fn(s)
    if name.endswith(".json"):
        json.loads(s2)
    if s2 != s:
        open(p, "w").write(s2)
        print(f"{name}: done")


def drop_top_rows(s):
    """A top level row of a one-row-per-key file: from its key line to the line before the next key."""
    lines = s.split("\n")
    out, skip = [], False
    for ln in lines:
        m = re.match(r'^  "(\w+)":', ln)
        if m:
            skip = m.group(1) in GONE
        if not skip:
            out.append(ln)
    s = "\n".join(out)
    return re.sub(r",(\s*\n\})\s*$", r"\1\n", s)   # no trailing comma before the closing brace


rewrite("enemies.json", drop_top_rows)
rewrite("cast.json", lambda s: re.sub(r'\n\s*"(fire|ice)_elemental": \{\},?', "", s))
rewrite("advice.json", lambda s: re.sub(r'\n\s*\{"id": "first_(fire|ice)_elemental"[^\n]*', "", s))
rewrite("waves.json", lambda s: re.sub(r', \{"enemy": "(fire|ice)_elemental", "count": \d+\}', "", s))
rewrite(os.path.join("maps", "equilibrium.json"), lambda s: re.sub(r', "(fire|ice)_elemental": [0-9.]+', "", s))
rewrite("check.py", lambda s: re.sub(r'    # 17 Nov: the frost and fire towers[^\n]*\n    "fire_elemental": \{\n        "dies": \[\],\n        "shrugs": \[\],\n    \},\n', "", s))
rewrite("check.py", lambda s: re.sub(r'    "ice_elemental": \{\n        "dies": \[\],\n        "shrugs": \[\],\n    \},\n', "", s))
rewrite("balance_page.py", lambda s: s.replace('"fire_elemental", "ice_elemental", ', ""))
rewrite("wave_search.py", lambda s: re.sub(r'\n    "fire elementals in a crowd": [^\n]*', "", s))
for n in ("enemies.json", "cast.json", "advice.json", "waves.json", "check.py"):
    left = [g for g in GONE if g in open(os.path.join(HERE, n)).read()]
    if left:
        print(f"{n}: still names {left}")
