"""19 Nov night, his calls from the Range ("make the volley hurt like they did before and the ballista a little more damage so it one
shoots the runner"; "put the volley hit box size back to 2.2 as well"). Volley arrows back to 6 / 14 / 18 (bundles 14) and its zone
back to 2.2 m, its reach left at 11. Ballista: one bolt kills a runner at full life (60) on every ammo: its bonus against crowds
(vs swarm) 0.3 to 0.7, so wood 90 x 0.7 = 63 and stone 140 x 0.7 = 98; the iron bolt's own table 0.3 to 0.6, so 165 x 0.6 = 99 (check.py: iron at least as hard as stone).
Run once: python3 -I content/tower_tune_range1.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "buildings.json")
s = open(p).read()


def one(a, b, n=1):
    global s
    assert s.count(a) == n, (a[:70], s.count(a))
    s = s.replace(a, b)


one('"damageKind": "physical", "damage": 3, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": 6, "shotsPerSecond": 0.4')
one('"damageKind": "physical", "damage": 7, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": 14, "shotsPerSecond": 0.4', 2)
one('"damageKind": "pierce", "damage": 9, "shotsPerSecond": 0.4', '"damageKind": "pierce", "damage": 18, "shotsPerSecond": 0.4')
one('"splashRadius": 1.6, "shotsPerItem"', '"splashRadius": 2.2, "shotsPerItem"', 4)
one('"kind": "tower", "vs": {"swarm": 0.3, "sapper": 0.3, "archer": 0.3, "flyer": 1.5, "armoured": 2,',
    '"kind": "tower", "vs": {"swarm": 0.7, "sapper": 0.3, "archer": 0.3, "flyer": 1.5, "armoured": 2,')
one('"projectile": "ironBolt", "vs": {"swarm": 0.3, "sapper": 0.3,', '"projectile": "ironBolt", "vs": {"swarm": 0.6, "sapper": 0.3,')
json.loads(s)
open(p, "w").write(s)
print("volley 6/14/18 and 2.2 m; ballista one-shots a runner")
