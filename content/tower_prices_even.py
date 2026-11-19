"""19 Nov night (Yassine, after the Range: "Now they can more or less cost the same because they have different use"; his pick,
option 1): the three towers at about 40 wood worth each, a plank counted as about 2 wood. Arrow tower 40 wood (wood only, from the
first second); volley and ballista 30 wood and 6 planks (the planks are their gate). Their numbers otherwise as he left them.
Run once: python3 -I content/tower_prices_even.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "buildings.json")
s = open(p).read()
for a, b in (('"cost": {"wood": 30}, "tiers"', '"cost": {"wood": 40}, "tiers"'),
             ('"cost": {"wood": 80, "plank": 30}', '"cost": {"wood": 30, "plank": 6}'),
             ('"cost": {"wood": 90, "plank": 40}', '"cost": {"wood": 30, "plank": 6}')):
    assert s.count(a) == 1, a
    s = s.replace(a, b)
b = json.loads(s)
assert b["arrow_tower"]["cost"] == {"wood": 40} and b["volley_tower"]["cost"] == b["ballista_mast"]["cost"] == {"wood": 30, "plank": 6}
open(p, "w").write(s)
print("arrow tower 40 wood; volley and ballista 30 wood + 6 planks")
