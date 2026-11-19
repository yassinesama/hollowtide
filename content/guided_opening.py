"""19 Nov midday (Yassine's opening for a new player, docs/DESIGN.md; design): guided-wood becomes 4 lumber camps, 1 sawmill,
a wait until the pile pays for two towers, a wall and gate on the right, then a volley tower and a ballista that reach the
monsters' road (sim's towerCovers), each fed wood right after it stands (towerHolding), and only then the first night. The
arrow tower steps go: the volley and the ballista are the two towers he needs. Each placing step shows a ground arrow at a
named place (ui's arrowToPlace), the tower steps light the road the tower reaches (ui's coverRoad).
Bench tuned 19 Nov (ui's newcomer, 9 of 9): start pile 455 wood so the wait lasts 10 to 40 s; the ballista spot north of the
volley, by the wood. guided-stone gets 650 wood (its ballista feed was 5 short on the costliest path).
Run once on content/tutorial.json: python3 -I content/guided_opening.py; it refuses to run twice."""
import copy
import json
import os
import sys

p = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "tutorial.json")
d = json.load(open(p))
g = [g for g in d["games"] if g["id"] == "guided-wood"][0]
old = {s["id"]: s for s in g["steps"]}
if "save" in old:
    sys.exit("guided-wood already has the opening")
base_allow = ["bar:lumber_camp", "place:lumber_camp", "belt", "bar:belt_junction", "place:belt_junction", "bar:sawmill", "place:sawmill"]
wall_allow = base_allow + ["bar:palisade", "wall:palisade", "select:palisade", "card:makegate"]
tower_allow = wall_allow + ["bar:volley_tower", "place:volley_tower", "bar:ballista_mast", "place:ballista_mast"]

g["startPile"]["wood"] = 455
g["places"].update({
    "camp1": {"pos": [5, 11]}, "camp2": {"pos": [-5, 11]}, "camp3": {"pos": [1, -13]}, "camp4": {"pos": [7, 15]},
    "sawmillSpot": {"pos": [3, 6]}, "volleySpot": {"pos": [12, 3]}, "ballistaSpot": {"pos": [12, 7]},
})
[s for s in d["games"] if s["id"] == "guided-stone"][0]["startPile"]["wood"] = 650


def step(sid, icon, text, pas, mission, helper, allow, then=None):
    return {"id": sid, "icon": icon, "text": text, "pass": pas, "then": then or {"do": "next"}, "mission": mission, "helper": helper, "allow": allow}


def camp_step(n, sid, text, place):
    return step(sid, "Buildings/lumber_camp", text, {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": n}, "Four lumber camps",
                {"kind": "arrowToPlace", "place": place, "text": "Pick the lumber camp, then the spot the arrow shows."}, base_allow)


night = copy.deepcopy(old["volley"]["then"])
night["text"] = "Night! Runners come from the right. The wall holds them, your two towers shoot."
steps = [
    dict(old["camp"], helper={"kind": "arrowToPlace", "place": "camp1", "text": "Click Gather, then the lumber camp, then the spot the arrow shows."}, mission="Four lumber camps"),
    old["belt"], old["readCamp"],
    camp_step(2, "camp2", "One camp is slow: build a second one and join its belt to the first with a junction.", "camp2"),
    camp_step(3, "camp3", "A third camp, by the trees south of the fire. Join its belt in too.", "camp3"),
    camp_step(4, "camp4", "A fourth camp: four keep the wood coming for your towers.", "camp4"),
    dict(old["sawmill"], helper={"kind": "arrowToPlace", "place": "sawmillSpot", "text": "Pick the sawmill, then the spot the arrow shows, by your wood belt."}),
    old["planks"], old["plankFire"], old["wall"], old["gate"],
    step("save", "Items/wood", "Let the camps work: wait until you have enough wood for two towers.", {"trigger": "pileReached", "items": {"wood": 200}},
         "Two towers", {"kind": "arrowToBuilding", "building": "lumber_camp", "text": "Your camps fill the pile by themselves."}, wall_allow),
    step("volley", "Buildings/volley_tower", "Tonight: runners. Build a volley tower that reaches the monsters' road: it rains arrows on crowds.",
         {"trigger": "towerCovers", "kind": "volley_tower", "count": 1}, "Two towers",
         {"kind": "coverRoad", "place": "volleySpot", "text": "Pick the volley tower: green on the ground is the road it reaches."}, tower_allow),
    step("feedVolley", "Items/wood", "Towers shoot only what you feed them: belt wood to the volley tower.",
         {"trigger": "towerHolding", "kind": "volley_tower", "item": "wood", "count": 1}, "Feed both towers",
         {"kind": "greenRoad", "text": "A junction on the wood belt splits it in two."}, tower_allow),
    step("ballista", "Buildings/ballista_mast", "Now a ballista, reaching the road too: it shoots the bats, and big monsters.",
         {"trigger": "towerCovers", "kind": "ballista_mast", "count": 1}, "Two towers",
         {"kind": "coverRoad", "place": "ballistaSpot", "text": "Pick the ballista: green on the ground is the road it reaches."}, tower_allow),
    step("feedBallista", "Items/wood", "Now belt wood to the ballista too.", {"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 1},
         "Feed both towers", {"kind": "greenRoad", "text": "Another junction, then draw to the ballista."}, tower_allow, then=night),
    dict(old["hold"], text="Hold until dawn: the towers shoot by themselves, the hero can help.", allow=tower_allow),
    old["repair"], old["dawn1"],
]
g["steps"] = steps
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print([s["id"] for s in steps])
