"""19 Nov evening (Yassine: "an arrow tower is rather cheap, should be like 30 wood"; "the volley should be expensive. Wood + plank?";
"the arrow towers are quite useless ... shoot faster and a little stronger"; "make the volley zone slightly less"; the bone dragon
"2 to 3 times smaller", it "didn't do anything"). One pass on the towers' ladder and the dragon:
- arrow tower 30 wood (was 60): faster (1.5 shots a second, was 1), a little stronger (wood 5, stone arrows 18, iron 22; was 4, 16,
  20) and hungrier (1 item = 3 arrows, bundles 10; was 6 and 20), so many cheap towers each need feeding;
- volley tower: 12 arrows a volley as before, each far softer (VOLLEY below), its hit zone 2.2 m (was 2.5), priced in wood and
  planks (so it needs a sawmill first) at about 8 arrow towers, from the measured ratio (content/abbey_ladder.py play, STYLE_DAMAGE);
- ballista mast 160 wood and 100 planks (was 90 wood), the dearest;
- bone dragon size 1.5 (was 4: sim measured it standing stuck by a tower), breath every 6 s (was 12), night 4 at 0.6 of its life
  (was 0.25) so it lives about a minute and burns a stretch of wood.
Repair and rebuild prices follow from the price (sim). Run once: python3 -I content/tower_prices.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))


VOLLEY = {"VOLLEY_WOOD": "0.6", "VOLLEY_STONE": "1.5", "VOLLEY_IRON": "1.8"}   # damage a volley arrow does (was 6, 14, 18)


def edit(name, pairs):
    p = os.path.join(HERE, name)
    s = open(p).read()
    for a, b, n in pairs:
        for k, v in VOLLEY.items():
            b = b.replace(k, v)
        assert s.count(a) == n, (name, a[:70], s.count(a))
        s = s.replace(a, b)
    json.loads(s)
    open(p, "w").write(s)


ARROW_WHAT_OLD = '"what": "Eats wood, 1 = 6 arrows. Stone arrows hit 4 times as hard, 1 = 6. Arrow bundles, 1 = 20. Iron arrows, 1 = 6, hit hardest, husks most."'
ARROW_WHAT_NEW = '"what": "Cheap and quick, and hungry: eats wood, 1 = 3 arrows. Stone arrows hit harder, 1 = 3. Arrow bundles, 1 = 10. Iron arrows, 1 = 3, hit hardest, husks most."'
edit("buildings.json", [
    (ARROW_WHAT_OLD, ARROW_WHAT_NEW, 1),
    ('"cost": {"wood": 60}, "stoneUpgradeCost": {"block": 50, "plank": 30}', '"cost": {"wood": 30}, "stoneUpgradeCost": {"block": 50, "plank": 30}', 1),
    ('"wood":       {"projectile": "arrow",     "damageKind": "physical", "damage": 4,  "shotsPerSecond": 1.0, "effect": null, "shotsPerItem": 6, "storeMax": 100}',
     '"wood":       {"projectile": "arrow",     "damageKind": "physical", "damage": 5,  "shotsPerSecond": 1.5, "effect": null, "shotsPerItem": 3, "storeMax": 100}', 1),
    ('"stone_arrow": {"projectile": "stoneArrow", "damageKind": "physical", "damage": 16, "shotsPerSecond": 1.0, "effect": null, "shotsPerItem": 6, "storeMax": 100}',
     '"stone_arrow": {"projectile": "stoneArrow", "damageKind": "physical", "damage": 18, "shotsPerSecond": 1.5, "effect": null, "shotsPerItem": 3, "storeMax": 100}', 1),
    ('"arrow_bundle": {"projectile": "stoneArrow", "damageKind": "physical", "damage": 16, "shotsPerSecond": 1.0, "effect": null, "shotsPerItem": 20, "storeMax": 100}',
     '"arrow_bundle": {"projectile": "stoneArrow", "damageKind": "physical", "damage": 18, "shotsPerSecond": 1.5, "effect": null, "shotsPerItem": 10, "storeMax": 100}', 1),
    ('"damageKind": "pierce", "damage": 20, "shotsPerSecond": 1.0, "effect": "pierce", "shotsPerItem": 6',
     '"damageKind": "pierce", "damage": 22, "shotsPerSecond": 1.5, "effect": "pierce", "shotsPerItem": 3', 1),
    ('"cost": {"wood": 90}, "stoneUpgradeCost": {"block": 80, "plank": 50}', '"cost": {"wood": 160, "plank": 100}, "stoneUpgradeCost": {"block": 80, "plank": 50}', 1),
    ('"cost": {"wood": 90}, "stoneUpgradeCost": {"block": 60, "plank": 40}', '"cost": {"wood": 150, "plank": 90}, "stoneUpgradeCost": {"block": 60, "plank": 40}', 1),
    ('"splashRadius": 2.5, "shotsPerItem"', '"splashRadius": 2.2, "shotsPerItem"', 4),
    # the volley keeps its 12 arrows (the look) but each hits far softer (Yassine: "make each arrow deal way less ... it is
    # absurdly strong"), measured until one volley is worth about 10 arrow towers on crowds
    ('"damageKind": "physical", "damage": 6, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": VOLLEY_WOOD, "shotsPerSecond": 0.4', 1),
    ('"damageKind": "physical", "damage": 14, "shotsPerSecond": 0.4', '"damageKind": "physical", "damage": VOLLEY_STONE, "shotsPerSecond": 0.4', 2),
    ('"damageKind": "pierce", "damage": 18, "shotsPerSecond": 0.4', '"damageKind": "pierce", "damage": VOLLEY_IRON, "shotsPerSecond": 0.4', 1),
])
edit("enemies.json", [
    ('"boss": true, "hp": 4800, "speed": 3, "size": 4, "range": 0.75', '"boss": true, "hp": 4800, "speed": 3, "size": 1.5, "range": 0.75', 1),
    ('"targets": "hearthfire", "breathEverySeconds": 12,', '"targets": "hearthfire", "breathEverySeconds": 6,', 1),
])
p = os.path.join(HERE, "maps", "abbey-waves-design.json")
d = json.load(open(p))
for w in d["waves"]:
    if w["night"] == 4:
        for rows in [w.get("rift_a", []), w.get("rift_b", [])] + ([w["fire"]] if isinstance(w.get("fire"), list) else []):
            for r in rows:
                if isinstance(r, dict) and r.get("enemy") == "bone_dragon":
                    assert r.get("hpScale") == 0.25, r
                    r["hpScale"] = 0.6
open(p, "w").write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
# the Tutorial: the volley and the ballista now want planks; the wood chapter's pile never drops below what one of them costs
p = os.path.join(HERE, "tutorial.json")
t = json.load(open(p))
for g in t["games"]:
    if g["id"] == "guided-wood":
        g["pileFloor"] = dict(g.get("pileFloor", {}), wood=160, plank=100)
        g["startPile"] = dict(g["startPile"], wood=g["startPile"].get("wood", 0) + 60, plank=g["startPile"].get("plank", 0) + 200)
    if g["id"] == "guided-stone":
        g["startPile"] = dict(g["startPile"], wood=g["startPile"].get("wood", 0) + 60, plank=g["startPile"].get("plank", 0) + 110)
open(p, "w").write(json.dumps(t, indent=2, ensure_ascii=False) + "\n")
print("towers, dragon and the wood chapter's pile written")
