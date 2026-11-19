"""19 Nov night (Yassine, after the ladder: "don't go for 100+ wood for other turrets. Still nerf the volley a little, make the
ballista shoot way less far but strong close. And the arrow tower from far ... have just an upgrade with planks"; then on the
volley: "smaller range, smaller hit box, but damage can still be good for crowd so leave it at 3 damage per arrow").
- Arrow tower, the marksman: 30 wood, the longest reach of the three towers (20 m; a bone archer shoots from 12.5 and the siege
  catapult keeps its 22 to outrange towers), one upgrade paid in planks (sim's "tiers"), no stone or iron reinforcing.
- Volley: 12 arrows at 3 damage on wood (7 on stone arrows, 9 on iron), range 11 m (was 14), zone 1.6 m (was 2.2), 80 wood and
  30 planks.
- Ballista: range 10 m, harder close (wood 90, stone 140, iron 165; was 70, 110, 130), 90 wood and 40 planks.
Run once after tower_prices.py and tower_roles.py: python3 -I content/tower_pass2.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "buildings.json")
s = open(p).read()


def one(a, b, n=1):
    global s
    assert s.count(a) == n, (a[:70], s.count(a))
    s = s.replace(a, b)


# arrow tower
one('"cost": {"wood": 30}, "stoneUpgradeCost": {"block": 50, "plank": 30}, "ironUpgradeCost": {"iron": 50, "block": 30}, ',
    '"cost": {"wood": 30}, "tiers": [{"name": "Braced", "price": {"plank": 20}, "rateScale": 1.4, "damageScale": 1.25, "hp": 250, '
    '"model": "arrow_tower_plank"}], ')
one('"hopperMax": 10, "range": 24, "minRange": 0, "hitsAir": true, "feedPriority": ["iron_arrow"',
    '"hopperMax": 10, "range": 20, "minRange": 0, "hitsAir": true, "feedPriority": ["iron_arrow"')
one('"counter": "Fast arrows for crowds, flyers and archers; iron arrows for armour."',
    '"counter": "The marksman: the longest reach, quick and precise; twice as hard on archers, exploders and flyers, weak on crowds."')
# volley
one('"cost": {"wood": 150, "plank": 90}', '"cost": {"wood": 80, "plank": 30}')
one('"hopperMax": 10, "range": 14, "minRange": 0, "hitsAir": false, "aim": "densest"',
    '"hopperMax": 10, "range": 11, "minRange": 0, "hitsAir": false, "aim": "densest"')
one('"splashRadius": 2.2, "shotsPerItem"', '"splashRadius": 1.6, "shotsPerItem"', 4)
one('"damageKind": "physical", "damage": 0.6, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": 3, "shotsPerSecond": 0.4')
one('"damageKind": "physical", "damage": 1.5, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": 7, "shotsPerSecond": 0.4', 2)
one('"damageKind": "pierce", "damage": 1.8, "shotsPerSecond": 0.4', '"damageKind": "pierce", "damage": 9, "shotsPerSecond": 0.4')
# ballista
one('"cost": {"wood": 160, "plank": 100}', '"cost": {"wood": 90, "plank": 40}')
one('"projectile": "bolt",     "damageKind": "physical", "damage": 70,', '"projectile": "bolt",     "damageKind": "physical", "damage": 90,')
one('"projectile": "stoneBolt", "damageKind": "physical", "damage": 110,', '"projectile": "stoneBolt", "damageKind": "physical", "damage": 140,', 2)
one('"damageKind": "pierce", "damage": 130, "shotsPerSecond": 0.333', '"damageKind": "pierce", "damage": 165, "shotsPerSecond": 0.333')
json.loads(s)
open(p, "w").write(s)
print("tower pass 2 written")
