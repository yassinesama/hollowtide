"""19 Nov afternoon (Yassine, playing the abbey: "go one by one, don't tell it to do everything at once"; "there is the timer of the day,
don't have that for the very first one"; "the night shouldn't start until they have things in place"). The plain abbey's first day as
one step at a time, written as the game "first_day" of tutorial.json, which the abbey names as its "opening" (sim 2eda74b2): it runs on the real abbey with its real waves (the day's
runners keep coming one by one), day 1 holds with no clock until the last step passes, then runs its length to dusk and night 1.
Nothing is locked (no "allow"): the steps only guide. Steps speak of "the camp and the tower that are there", so his own start set
(made from his save) fits them. {id} in a line is an item or building drawn as its icon (ui).
A camp step's "spots" asks the sim for up to 3 gold camp places by trees no camp takes; the volley and ballista spots are on the new west raised ground, over the south road.
Run again after an edit: it replaces the game of that id."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = {
    "id": "first_day", "name": "The first day", "map": "abbey",
    "places": {
        "core": {"pos": [0, 2]},
        "volleySpot": {"pos": [-5, -18]}, "ballistaSpot": {"pos": [-5, -22]},
    },
    "steps": [
        {"id": "fuel", "icon": "Items/wood", "text": "The {arrow_tower} needs {wood} to shoot.",
         "pass": {"trigger": "buttonPressed", "button": "next"}, "button": "Next",
         "helper": {"kind": "arrowToBuilding", "building": "arrow_tower", "text": "Your tower is filled with wood: each shot uses some."}},
        {"id": "readCamp", "icon": "Buildings/lumber_camp", "text": "Click the {lumber_camp} to see its card.",
         "pass": {"trigger": "selected", "kind": "lumber_camp"},
         "helper": {"kind": "arrowToBuilding", "building": "lumber_camp", "text": "It cuts the trees around it and sends the {wood} down its belt."}},
        {"id": "camp2", "icon": "Buildings/lumber_camp", "text": "We need more {wood} to grow the base. Build a {lumber_camp} on a gold spot.",
         "pass": {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 2}, "spots": "lumber_camp",
         "helper": {"kind": "arrowToBar", "building": "lumber_camp", "text": "Each gold spot is beside trees."}},
        {"id": "belt", "icon": "Buildings/belt", "text": "Click the camp, drag to the {hearthfire} and drop: you draw the belt's path. Belts can cross.",
         "pass": {"trigger": "itemsArrived", "kind": "hearthfire", "item": "wood", "count": 3},
         "helper": {"kind": "greenRoad", "to": "core", "text": "Press on the camp, let go on the fire."}},
        {"id": "camp3", "icon": "Buildings/lumber_camp", "text": "One more {lumber_camp} on a gold spot, belted to the {hearthfire}.",
         "pass": {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 3}, "spots": "lumber_camp",
         "helper": {"kind": "arrowToBar", "building": "lumber_camp", "text": "Each gold spot is beside trees."}},
        {"id": "camp4", "icon": "Buildings/lumber_camp", "text": "A fourth {lumber_camp}: walls and towers need lots of {wood}.",
         "pass": {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 4}, "spots": "lumber_camp",
         "helper": {"kind": "arrowToBar", "building": "lumber_camp", "text": "Any spot beside trees works."}},
        {"id": "sawmill", "icon": "Buildings/sawmill", "text": "Build a {sawmill} and belt {wood} into a red arrow.",
         "pass": {"trigger": "itemsArrived", "kind": "sawmill", "item": "wood", "count": 3},
         "helper": {"kind": "arrowToBar", "building": "sawmill", "text": "Red arrows go in, blue come out."}},
        {"id": "planks", "icon": "Items/plank", "text": "Belt its {plank} from the blue arrow to the {hearthfire}.",
         "pass": {"trigger": "itemsArrived", "kind": "hearthfire", "item": "plank", "count": 3},
         "helper": {"kind": "arrowToBuilding", "building": "sawmill", "text": "Start the belt on the blue arrow."}},
        {"id": "wall", "icon": "Buildings/palisade", "text": "Close the road with a {palisade}: drag a line across it.",
         "pass": {"trigger": "wallEdges", "kind": "palisade", "count": 6}, "skippedText": "Your wall is already there.",
         "helper": {"kind": "arrowToBar", "building": "palisade", "text": "Pick the wooden wall, then drag across the road."}},
        {"id": "gate", "icon": "Buildings/gate", "text": "Make a {gate} in it: your hero passes, monsters do not.",
         "pass": {"trigger": "wallEdges", "kind": "gate", "count": 1}, "skippedText": "Your gate is already there.",
         "helper": {"kind": "arrowToBuilding", "building": "palisade", "text": "Click a piece of wall, then Make gate on its card."}},
        {"id": "volley", "icon": "Buildings/volley_tower", "text": "Build a {volley_tower} that reaches the road: it rains arrows on crowds.",
         "pass": {"trigger": "towerCovers", "kind": "volley_tower", "count": 1},
         "helper": {"kind": "coverRoad", "place": "volleySpot", "text": "Green on the ground is the road it reaches. High ground reaches further."}},
        {"id": "feedVolley", "icon": "Items/wood", "text": "Belt {wood} to the {volley_tower}: no {wood}, no shots.",
         "pass": {"trigger": "towerHolding", "kind": "volley_tower", "item": "wood", "count": 5},
         "helper": {"kind": "arrowToBuilding", "building": "volley_tower", "text": "Draw a belt from a camp or the fire's out side to the tower."}},
        {"id": "ballista", "icon": "Buildings/ballista_mast", "text": "Build a {ballista_mast} that reaches the road: it pierces armour.",
         "pass": {"trigger": "towerCovers", "kind": "ballista_mast", "count": 1},
         "helper": {"kind": "coverRoad", "place": "ballistaSpot", "text": "Green on the ground is the road it reaches."}},
        {"id": "feedBallista", "icon": "Items/wood", "text": "Belt {wood} to the {ballista_mast}. Then the night can come.",
         "pass": {"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 5},
         "helper": {"kind": "arrowToBuilding", "building": "ballista_mast", "text": "Draw a belt to the ballista."}},
    ],
}
for s in GAME["steps"]:
    s.setdefault("then", {"do": "next"})

p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
d["games"] = [g for g in d["games"] if g["id"] not in (GAME["id"], "abbey-opening")] + [GAME]
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print(f"{GAME['id']}: {len(GAME['steps'])} steps written")
