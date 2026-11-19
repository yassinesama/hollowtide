"""19 Nov night (his calls; sim f4d9123a, rules 90): a catapult rock cracks a shield dome for 3 s, lightning ignores domes, the shield
giant is shielded by its own dome, ballistas go for dome holders first. Sets the catapult feeds' "cracksDome", the giant's
"domeCrackSeconds" 3, the lightning tower's "piercesDome", the card lines, and drops the ram's leftover "shieldBurns" (its shield
is gone). Run once: python3 -I content/dome_rules.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))


def row_span(s, key):
    start = s.index(f'\n  "{key}": {{') + 1
    end = s.index("\n  },", start)
    return start, end


def edit_row(name, key, pairs):
    p = os.path.join(HERE, name)
    s = open(p).read()
    a, b = row_span(s, key)
    row = s[a:b]
    for old, new in pairs:
        assert row.count(old) == 1, (key, old[:60], row.count(old))
        row = row.replace(old, new)
    s = s[:a] + row + s[b:]
    json.loads(s)
    open(p + ".tmp", "w").write(s)
    os.replace(p + ".tmp", p)


# the catapult: every feed cracks a dome; its card says so
p = os.path.join(HERE, "buildings.json")
s = open(p).read()
a, b = row_span(s, "catapult")
row = re.sub(r'("feeds": \{.*?)(\n    \})', lambda m: re.sub(r'("shotsPerSecond": [0-9.]+)', r'\1, "cracksDome": true', m.group(1)) + m.group(2),
             s[a:b], flags=re.S)
s = s[:a] + row + s[b:]
json.loads(s)
open(p, "w").write(s)
edit_row("buildings.json", "catapult", [('"passives": [{"icon": "Enemies/bat", "line": "Cannot hit flyers"}]',
                                          '"passives": [{"icon": "Enemies/bat", "line": "Cannot hit flyers"}, {"icon": "Enemies/shield_husk", "line": "Its rock cracks a dome for 3 s"}]')])
edit_row("buildings.json", "tesla_tower", [('"passives": [{"icon": "Enemies/bat", "line": "Hits flyers"}]',
                                             '"passives": [{"icon": "Enemies/bat", "line": "Hits flyers"}, {"icon": "Enemies/shield_husk", "line": "Lightning ignores shield domes"}]'),
                                            ('"hitsAir": true', '"hitsAir": true, "piercesDome": true')])
edit_row("buildings.json", "ballista_mast", [('{"icon": "Enemies/shield_husk", "line": "Pierces shield domes"}',
                                               '{"icon": "Enemies/shield_husk", "line": "Pierces shield domes; goes for shield giants first"}')])
edit_row("enemies.json", "shield_husk", [
    ('"special": "Its dome keeps tower shots off up to 10 monsters inside; only ballista bolts go through, so kill it first.',
     '"special": "Its dome keeps tower shots off up to 10 monsters inside, and off the giant itself: only the ballista and lightning hurt it, or a catapult rock cracks it open for 3 s.'),
    ('"targets": "hearthfire"', '"targets": "hearthfire", "domeCrackSeconds": 3')])
edit_row("enemies.json", "ram_carrier", [('"targets": "hearthfire",\n    "shieldBurns": true', '"targets": "hearthfire"')])
print("dome rules written")
