"""19 Nov night (Yassine: "with 0 planks we can't make anything but belt + sawmill and lumberjack and arrow turret. The rest will be
greyed because no planks yet"; design: the Tutorial starts with no planks and meets the greyed buttons lighting up). The wood
chapter (tutorial.json guided-wood) starts with no planks and keeps no plank floor; after the planks reach the fire, a step waits
until the sawmill has made enough for the gate, the volley and the ballista. Run once: python3 -I content/tutorial_planks.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
WAIT = 3   # 20 Nov (his words): "it should only have 3 planks passing, cause the rest will follow" (was 80, then 20)
p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
g = [g for g in d["games"] if g["id"] == "guided-wood"][0]
g["startPile"].pop("plank", None)
g.get("pileFloor", {}).pop("plank", None)
ids = [s["id"] for s in g["steps"]]
if "planksWait" not in ids:
    at = ids.index("plankFire") + 1
    allow = g["steps"][at - 1]["allow"]
    g["steps"].insert(at, {
        "id": "planksWait", "icon": "Items/plank",
        "text": "Gates and big towers need {plank}: greyed buttons light up once you have them. Let the sawmill work.",
        "pass": {"trigger": "pileReached", "items": {"plank": WAIT}}, "then": {"do": "next"}, "mission": "Make planks",
        "helper": {"kind": "arrowToBuilding", "building": "sawmill", "text": "The sawmill turns {wood} into {plank} by itself."},
        "allow": allow})
[s for s in g["steps"] if s["id"] == "planksWait"][0]["pass"]["items"]["plank"] = WAIT
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print("guided-wood: no planks at the start, a planks step after plankFire")
