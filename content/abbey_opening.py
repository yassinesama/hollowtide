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
        # 19 Nov (Yassine: "Don't make the creation of 1 lumberjack a step. Have one step being building 2 lumberjacks, total 3 is fine")
        {"id": "camps", "icon": "Buildings/lumber_camp", "text": "We need more {wood} to grow the base. Build two {lumber_camp} on the gold spots.",
         "pass": {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 3}, "spots": "lumber_camp",
         "helper": {"kind": "arrowToBar", "building": "lumber_camp", "text": "Each gold spot is beside trees."}},
        # passes when the pile reaches a sawmill's price: the camps' wood is arriving (a count of arrivals would pass at once on
        # the start camp's own belt)
        {"id": "belt", "icon": "Buildings/belt", "text": "Belt both camps to the {hearthfire}: click a camp, drag to the fire and drop. Belts can cross.",
         "pass": {"trigger": "pileReached", "items": {"wood": 60}}, "demo": "belt",
         "helper": {"kind": "greenRoad", "to": "core", "text": "Press on the camp, let go on the fire."}},
        {"id": "sawmill", "icon": "Buildings/sawmill", "text": "Build a {sawmill} and belt {wood} into a red arrow.",
         "pass": {"trigger": "itemsArrived", "kind": "sawmill", "item": "wood", "count": 3},
         "helper": {"kind": "arrowToBar", "building": "sawmill", "text": "Red arrows go in, blue come out."}},
        {"id": "planks", "icon": "Items/plank", "text": "Belt its {plank} from the blue arrow to the {hearthfire}.",
         "pass": {"trigger": "itemsArrived", "kind": "hearthfire", "item": "plank", "count": 3},
         "helper": {"kind": "arrowToBuilding", "building": "sawmill", "text": "Start the belt on the blue arrow."}},
        # wall and gate in one step (no step done by one quick click right after another)
        {"id": "wall", "icon": "Buildings/gate", "text": "Close the road with a {palisade}, then make a {gate} in it: your hero passes, monsters do not.",
         "pass": {"trigger": "wallEdges", "kind": "gate", "count": 1}, "skippedText": "Your wall and gate are already there.",
         "helper": {"kind": "arrowToBar", "building": "palisade", "text": "Drag a wall across the road, click a piece, then Make gate."}},
        {"id": "volley", "icon": "Buildings/volley_tower", "text": "Build a {volley_tower} that reaches the road, and belt {wood} to it: no {wood}, no shots.",
         "pass": {"trigger": "towerHolding", "kind": "volley_tower", "item": "wood", "count": 5},
         "helper": {"kind": "coverRoad", "place": "volleySpot", "text": "Green on the ground is the road it reaches. High ground reaches further."}},
        {"id": "ballista", "icon": "Buildings/ballista_mast", "text": "Build a {ballista_mast} that reaches the road: it pierces armour.",
         "pass": {"trigger": "towerCovers", "kind": "ballista_mast", "count": 1},
         "helper": {"kind": "coverRoad", "place": "ballistaSpot", "text": "Green on the ground is the road it reaches."}},
        # 19 Nov (Yassine: "they should learn about the junction belt"): where one line must serve two places
        {"id": "junction", "icon": "Buildings/belt_junction", "text": "One belt, two places: put a {belt_junction} on the volley's belt, then belt it to the {ballista_mast}.",
         "pass": {"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 5},
         "helper": {"kind": "arrowToBar", "building": "belt_junction", "text": "Click the junction, then a tile of the belt; then drag from it to the ballista."}},
        # its sibling: the start set's overflow junction
        {"id": "overflow", "icon": "Buildings/belt_overflow", "text": "Click the {belt_overflow}: it feeds the {arrow_tower} first (yellow), the rest goes to the {hearthfire}.",
         "pass": {"trigger": "selected", "kind": "belt_overflow"},
         "helper": {"kind": "arrowToBuilding", "building": "belt_overflow", "text": "On every piece: red goes in, blue comes out, yellow is the lane served first."}},
    ],
}
for s in GAME["steps"]:
    s.setdefault("then", {"do": "next"})

p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
d["games"] = [g for g in d["games"] if g["id"] not in (GAME["id"], "abbey-opening")] + [GAME]
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print(f"{GAME['id']}: {len(GAME['steps'])} steps written")
