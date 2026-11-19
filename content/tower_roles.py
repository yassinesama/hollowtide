"""19 Nov evening (Yassine: "Marksman, and we could nerf the ballista to still impale but low distance. And the marksman is less
damage but from afar (for flyers and others)"). The three towers by reach and job:
- arrow tower, the marksman: the longest reach (24 m; a bone archer shoots from 12.5, a catapult from 22), weak on crowds and
  armour, twice as hard on archers, exploders and flyers;
- volley tower: middle reach (14 m), the crowd tower;
- ballista mast: short reach (10 m, was 20), still pierces domes and impales flyers, strong on armour, giants, domes.
Exploders get their own class, "sapper", so towers can favour them; every vs table that names swarm names sapper alike (the volley
stays the crowd tower against them). Run once: python3 -I content/tower_roles.py"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))


def sub(name, pattern, repl, n):
    p = os.path.join(HERE, name)
    s = open(p).read()
    s2, k = re.subn(pattern, repl, s)
    assert k == n, (name, pattern, k)
    json.loads(s2)
    open(p, "w").write(s2)


# sapper beside every swarm in the vs tables (buildings and units), the same value
for name in ("buildings.json", "units.json"):
    p = os.path.join(HERE, name)
    s = open(p).read()
    s = re.sub(r'"swarm": ([0-9.]+)', r'"swarm": \1, "sapper": \1', s)
    json.loads(s)
    open(p, "w").write(s)
sub("enemies.json", r'("class": )"swarm"(, "colour": "#[0-9a-f]+", "specialName": "[^"]*Blast)', r'\1"sapper"\2', 1)
# the marksman's table and reach
sub("buildings.json", r'"kind": "tower", "vs": \{"swarm": 1.5, "sapper": 1.5, "flyer": 1.5, "archer": 1.5, "armoured": 0.25, "shielded": 0.25\}',
    '"kind": "tower", "vs": {"swarm": 0.75, "sapper": 2, "flyer": 2, "archer": 2, "armoured": 0.25, "shielded": 0.25}', 1)
sub("buildings.json", r'"projectile": "ironArrow", "vs": \{"swarm": 1.5, "sapper": 1.5, "flyer": 1.5, "archer": 1.5, "armoured": 1.5, "shielded": 0.5\}',
    '"projectile": "ironArrow", "vs": {"swarm": 1, "sapper": 2, "flyer": 2, "archer": 2, "armoured": 1.5, "shielded": 0.5}', 1)
sub("buildings.json", r'"hopperMax": 10, "range": 18, "minRange": 0, "hitsAir": true, "feedPriority": \["iron_arrow", "arrow_bundle", "stone_arrow", "arrow", "wood"\]',
    '"hopperMax": 10, "range": 24, "minRange": 0, "hitsAir": true, "feedPriority": ["iron_arrow", "arrow_bundle", "stone_arrow", "arrow", "wood"]', 1)
sub("buildings.json", r'"hopperMax": 10, "range": 20, "minRange": 0, "hitsAir": true, "hitsGround": true, "piercesDome": true',
    '"hopperMax": 10, "range": 10, "minRange": 0, "hitsAir": true, "hitsGround": true, "piercesDome": true', 1)
print("tower roles written")
