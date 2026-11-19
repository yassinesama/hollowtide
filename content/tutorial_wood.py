"""19 Nov evening (Yassine: the tutorial is separate from the game; "move all that knowledge to the tutorial ... junction, overflow
one as an example, don't teach"). Rewrites the Tutorial's wood chapter (tutorial.json game guided-wood) from the first-day steps the
abbey had, one at a time and unhurried: no step done by one quick click right after another.
The chapter's map now starts with a camp whose belt runs through an overflow junction to an arrow tower and on to the fire
(guided_maps.py), so the overflow is shown, not built. New sim fields used: "spots" (gold camp spots), "demo": "belt" with
"look" (where the ghost starts: the newest of that kind) and "demoTo" (where it goes), the junctionSplit trigger (sim, 19 Nov).
Run again after an edit: it rebuilds the steps from the ids it knows and refuses if one is missing."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
g = [g for g in d["games"] if g["id"] == "guided-wood"][0]
old = {s["id"]: s for s in g["steps"]}
if "fuel" in old:   # already rewritten: start again from the steps it kept
    pass
need = {"readCamp", "volley", "ballista", "hold", "repair", "dawn1"}
missing = need - set(old)
if missing:
    raise SystemExit(f"guided-wood lacks {sorted(missing)}")
camps_allow = ["bar:lumber_camp", "place:lumber_camp", "belt", "bar:belt_junction", "place:belt_junction"]
mill_allow = camps_allow + ["bar:sawmill", "place:sawmill"]
wall_allow = mill_allow + ["bar:palisade", "wall:palisade", "select:palisade", "card:makegate"]
tower_allow = wall_allow + ["bar:volley_tower", "place:volley_tower", "bar:ballista_mast", "place:ballista_mast"]
night = (old.get("feedBallista") or old["junction"])["then"]


def step(**kw):
    kw.setdefault("then", {"do": "next"})
    return kw


steps = [
    step(id="fuel", icon="Items/wood", text="The {arrow_tower} needs {wood} to shoot. This one is full.",
         **{"pass": {"trigger": "buttonPressed", "button": "Next"}}, button="Next", mission="Your first tower",
         helper={"kind": "arrowToBuilding", "building": "arrow_tower", "text": "Each shot uses some of its {wood}."},
         allow=["select:arrow_tower"]),
    # the overflow as an example, not a lesson (Yassine: "overflow one as an example, don't teach")
    step(id="overflowLook", icon="Buildings/belt_overflow", text="This {belt_overflow} feeds the {arrow_tower} first (yellow). The rest goes on to the {hearthfire}.",
         **{"pass": {"trigger": "buttonPressed", "button": "Next"}}, button="Next", mission="Your first tower", look="belt_overflow",
         helper={"kind": "arrowToBuilding", "building": "belt_overflow", "text": "On every piece: red goes in, blue comes out, yellow is served first."},
         allow=["select:arrow_tower", "select:belt_overflow"]),
    dict(old["readCamp"], text="Click the {lumber_camp}: green works, amber is slow, red is stopped, and its card says why.",
         allow=["select:lumber_camp"]),
    step(id="camps", icon="Buildings/lumber_camp", text="We need more {wood} to grow the base. Build two {lumber_camp} on the gold spots.",
         **{"pass": {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 3}}, spots="lumber_camp", mission="Three lumber camps",
         helper={"kind": "arrowToBar", "building": "lumber_camp", "text": "Each gold spot is beside trees."}, allow=camps_allow),
    step(id="belt", icon="Buildings/belt", text="Belt both camps to the {hearthfire}: click a camp, drag to the fire and drop. Belts can cross.",
         **{"pass": {"trigger": "itemsArrived", "kind": "hearthfire", "item": "wood", "count": 20}}, demo="belt", look="lumber_camp",
         demoTo="hearthfire", mission="Belt the wood to the fire",
         helper={"kind": "greenRoad", "to": "core", "text": "Follow the gold belt: press on the camp, let go on the fire."}, allow=camps_allow),
    step(id="sawmill", icon="Buildings/sawmill", text="Build a {sawmill} and belt {wood} into a red arrow: it makes {plank}.",
         **{"pass": {"trigger": "itemsMade", "kind": "sawmill", "item": "plank", "count": 3}}, mission="Make planks",
         helper={"kind": "arrowToBar", "building": "sawmill", "text": "Red arrows go in, blue come out."}, allow=mill_allow),
    step(id="plankFire", icon="Items/plank", text="Belt the {plank} from the sawmill's blue arrow to the {hearthfire}.",
         **{"pass": {"trigger": "itemsArrived", "kind": "hearthfire", "item": "plank", "count": 3}}, demo="belt", look="sawmill",
         demoTo="hearthfire", mission="Make planks",
         helper={"kind": "greenRoad", "to": "core", "text": "Press on the sawmill's blue arrow, let go on the fire."}, allow=mill_allow),
    step(id="wall", icon="Buildings/gate", text="Wall the right side across the road, then make a {gate} in it: your hero passes, monsters do not.",
         **{"pass": {"trigger": "wallEdges", "kind": "gate", "count": 1}}, mission="Wall the right",
         helper={"kind": "arrowToBar", "building": "palisade", "text": "Drag a wooden wall across, click a piece, then Make gate."}, allow=wall_allow),
    # no "save" step: with the chapter's start pile it passed on its first look (ui bench, 19 Nov)
    dict(old["volley"], text="Tonight: runners. Build a {volley_tower} that reaches the road: it rains arrows on crowds.", allow=tower_allow),
    step(id="feedVolley", icon="Items/wood", text="Towers shoot only what you feed them: belt {wood} to the {volley_tower}.",
         **{"pass": {"trigger": "towerHolding", "kind": "volley_tower", "item": "wood", "count": 1}}, demo="belt", demoTo="volley_tower",
         mission="Feed both towers", helper={"kind": "arrowToBuilding", "building": "volley_tower", "text": "Follow the gold belt from a camp."},
         allow=tower_allow),
    dict(old["ballista"], text="Now a {ballista_mast}, reaching the road too: it shoots the bats, and big monsters.", allow=tower_allow),
    # 19 Nov (Yassine: "they should learn about the junction belt"): one line serving two places
    step(id="junction", icon="Buildings/belt_junction", text="One belt, two places: a {belt_junction} on the volley's belt, then a belt to the {ballista_mast}.",
         **{"pass": {"trigger": "junctionSplit", "kind": "belt_junction"}}, demo="belt", look="belt_junction", demoTo="ballista_mast", mission="Feed both towers",
         helper={"kind": "arrowToBar", "building": "belt_junction", "text": "Click the junction, then a tile of the belt; then follow the gold belt."},
         allow=tower_allow),
    old["hold"], old["repair"], old["dawn1"],
]
next(s for s in steps if s["id"] == "junction")["then"] = night
g["steps"] = steps
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print(f"guided-wood: {len(steps)} steps written")
