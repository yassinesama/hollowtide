"""20 Nov, one upgrade ladder (target B3): every building row carries "tiers" only.

A row's stone and iron steps ("stoneUpgradeCost", "ironUpgradeCost", with "levelDamage", "levelRange", "levelRate" for what a tower
gains at each) become steps of its "tiers" list, after the steps it already has:
    {"name": "Stone", "material": "stone", "price": {...}, "damageScale": 1.25, "rangeScale": 1.1, "rateScale": 1.1}
    {"name": "Iron",  "material": "iron",  "price": {...}, "damageScale": 1.6,  "rangeScale": 1.2, "rateScale": 1.25}
The scales are the level arrays' own numbers (index 1 stone, 2 iron), written only where they are not 1. How much sturdier stone and
iron are (limits.json stoneHpScale, ironHpScale) and the fire level each needs (the hearthfire row) stay where they are: one number each
for the whole game. A row with level arrays and no stone step (the arrow tower) only loses the arrays: nothing could reach them.

The file keeps its hand layout: the old keys are cut out of the row's own text and the new list written in their place.
Run once: python3 -I content/one_ladder.py [path to buildings.json]. Running it again changes nothing.
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PATH = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "buildings.json")
OLD = ("stoneUpgradeCost", "ironUpgradeCost", "levelDamage", "levelRange", "levelRate")


def num(v):
    return json.dumps(int(v) if float(v) == int(v) else v)


def steps_of(row):
    """The stone and iron steps of a row, as tiers."""
    out = []
    for i, (key, name, material) in enumerate((("stoneUpgradeCost", "Stone", "stone"), ("ironUpgradeCost", "Iron", "iron")), start=1):
        if key not in row:
            continue
        step = {"name": name, "material": material, "price": row[key]}
        for arr, scale in (("levelDamage", "damageScale"), ("levelRange", "rangeScale"), ("levelRate", "rateScale")):
            a = row.get(arr)
            if a and i < len(a) and a[i] != 1:
                step[scale] = a[i]
        out.append(step)
    return out


def tier_text(step):
    parts = [f'"name": {json.dumps(step["name"])}', f'"material": {json.dumps(step["material"])}', '"price": ' + json.dumps(step["price"])]
    parts += [f'"{k}": {num(step[k])}' for k in ("damageScale", "rangeScale", "rateScale") if k in step]
    return "{" + ", ".join(parts) + "}"


def row_span(text, name):
    start = text.index(f'\n  "{name}": {{')
    i, depth, in_str = text.index("{", start), 0, False
    while True:
        c = text[i]
        if in_str:
            if c == "\\":
                i += 1
            elif c == '"':
                in_str = False
        elif c == '"':
            in_str = True
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return start, i + 1
        i += 1


text = open(PATH, encoding="utf-8").read()
rows = json.loads(text)
changed = []
for name, row in rows.items():
    if not isinstance(row, dict) or name.startswith("_") or name == "walls" or not any(k in row for k in OLD):
        continue
    steps = steps_of(row)
    a, b = row_span(text, name)
    body = text[a:b]
    marker = "\u0000TIERS\u0000"
    first = True
    for key in OLD:
        if key not in row:
            continue
        m = re.search(r'"' + key + r'": (\{[^{}]*\}|\[[^\[\]]*\]),?[ ]?', body)
        if not m:
            sys.exit(f"{name}: could not find {key} in its text")
        body = body[:m.start()] + (marker if first and steps else "") + body[m.end():]
        first = False
    if steps:
        new = ", ".join(tier_text(s) for s in steps)
        if "tiers" in row:
            sys.exit(f"{name}: has tiers and stone steps both; merge it by hand")
        body = body.replace(marker, f'"tiers": [{new}], ')
    body = re.sub(r",(\s*)\}$", r"\1}", body)                       # a row that ended on a cut key
    text = text[:a] + body + text[b:]
    changed.append((name, len(steps)))

after = json.loads(text)
for name, n in changed:
    old, new = rows[name], after[name]
    want = {k: v for k, v in old.items() if k not in OLD}
    if steps_of(old):
        want["tiers"] = old.get("tiers", []) + steps_of(old)
    if new != want:
        sys.exit(f"{name}: the rewritten row is not the old row with its steps moved")
for name in rows:
    if name not in dict(changed) and rows[name] != after[name]:
        sys.exit(f"{name}: changed and should not have")
if changed:
    open(PATH, "w", encoding="utf-8").write(text)
for name, n in changed:
    print(f"{name}: {n} step{'s' if n != 1 else ''} moved into tiers" if n else f"{name}: dead level arrays removed")
print(len(changed), "rows rewritten")
