"""1 Dec (his words: "have all those building there at first in the tutorial. And you can teach them all we teach but maybe let the first night
come ... I wanted to have the elevator as an example too. Have that whole base copied as a starter for the tutorial and let the nights go as you
said, don't check if they are ready. Let the tutorial go. But once the night land, say it's too late to build, you have to defend with the hero
and show him the walls to protect"; then "copy all the buildings even stone ones and have them there level 1").

Writes two things:
- content/maps/abbey-start.json: the abbey (content/maps/abbey.json) with his base as its start set (content/start-bases/tour.json, made
  from his save with make headless start-set): every building at level 1 ("steps" dropped), the stone pieces kept ("anyLevel"), the trees
  he cut taken away ("cleared"), and "opening": "tour".
- the game "tour" in content/tutorial.json: the steps shown over that abbey. The day's clock runs under them ("holdsDay": false); when the
  first night falls the steps jump to "night" ("nightStep"), whatever step he was on; the rest come on day 2. Nothing is locked.
Run again after an edit: it replaces both."""
import copy
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Where a fresh game lays it, the belt from the east camp ends on the sawmill's door, not inside it (the start-set tool's own check).
BELT_FIXES = {((13.5, 2.5), (8.5, 2.5)): [[13.5, 2.5], [9.5, 2.5]]}

# 1 Dec (his words: "I wanted the stone one to be on the ramp exactly for that and same for the elevator. I just want them to be there as
# part of the map and we should be able to make exceptions for things like that ... But only these exception"): his base stands exactly as he
# built it. The pieces the content check would refuse are named here, each with the one rule it may break ("exempt" on its row, read only
# by content/check.py; the sim lays them as they are).
EXEMPT = {("arrow_tower", (9.0, -21.0)): ["slope"],          # on the ramp, on purpose
          ("lumber_camp", (20.0, -16.0)): ["camera"]}         # a tree in front of it: his choice

PLACES = {
    "core": {"pos": [0, 2]},
    "westGate": {"pos": [-22, 9]},     # his palisade and gate across the west road
    "southWall": {"pos": [2, -16]},    # his stone wall and stone gate on the south road
}


def step(id, icon, text, hint, passes=None, helper=None, **extra):
    s = {"id": id, "icon": icon, "text": text,
         "pass": passes or {"trigger": "buttonPressed", "button": "Next"},
         "helper": dict(helper or {"kind": "arrowToCore"}, text=hint), "then": {"do": "next"}}
    if s["pass"]["trigger"] == "buttonPressed":
        s["button"] = s["pass"]["button"]
        s["doneSeconds"] = 0
    s.update(extra)
    return s


def at(kind):
    return {"kind": "arrowToBuilding", "building": kind}


STEPS = [
    # Day 1: the base he sees is already running; the clock is running too.
    step("look", "Buildings/hearthfire", "This is your abbey. The building in the middle is your main base: if monsters break it, you lose. This base already works. Look at it while the day runs: night will come by itself.",
         "Press Next when you have looked.", {"trigger": "buttonPressed", "button": "Next"}, {"kind": "arrowToCore"}),
    step("camera", "Buildings/hearthfire", "Move the camera with {key:W} {key:A} {key:S} {key:D} or the cursor at the edge of the screen. Turn it with {key:Q} and {key:E}. The mouse wheel zooms. {key:Space} pauses the game: you can still click and read everything.",
         "Try W A S D, then Q and E, then click the Next button."),
    step("camp", "Buildings/lumber_camp", "A {lumber_camp} cuts the trees around it by itself and sends the {wood} down its belt. Click one to read its card.",
         "Click a Lumber camp.", {"trigger": "selected", "kind": "lumber_camp"}, at("lumber_camp")),
    step("lights", "Buildings/lumber_camp", "Every building has a light. Green works. Amber is slow. Red is stopped, and its card says why.",
         "Press Next."),
    step("tower", "Buildings/arrow_tower", "An {arrow_tower} shoots only what its belt brings: wood becomes its arrows. Click one: its card shows what it holds.",
         "Click an Arrow tower.", {"trigger": "selected", "kind": "arrow_tower"}, at("arrow_tower")),
    step("junction", "Buildings/belt_junction", "One belt can feed two places. A {belt_junction} shares it between both sides. An {belt_overflow} fills one side first, and only when that is full does the rest go on.",
         "Click a junction or an overflow belt on your belts.", {"trigger": "selected", "kind": "belt_overflow"}, at("belt_overflow")),
    step("sawmill", "Buildings/sawmill", "The {sawmill} cuts 2 wood into 1 plank. Red arrows go in, blue arrows come out. Before you place a building, press {key:R} to turn it.",
         "Click the Sawmill.", {"trigger": "selected", "kind": "sawmill"}, at("sawmill")),
    step("volley", "Buildings/volley_tower", "The {volley_tower} rains arrows on a whole crowd at once. It is weak against one big monster.",
         "Click the Volley tower.", {"trigger": "selected", "kind": "volley_tower"}, at("volley_tower")),
    step("ballista", "Buildings/ballista_mast", "The {ballista_mast} shoots one heavy bolt: it pierces armour, where arrows bounce off.",
         "Click the Ballista mast.", {"trigger": "selected", "kind": "ballista_mast"}, at("ballista_mast")),
    step("store", "Buildings/storehouse", "A {storehouse} keeps a stock for the big waves: a belt in fills it by day, a belt out feeds your towers at night.",
         "Click a Storehouse.", {"trigger": "selected", "kind": "storehouse"}, at("storehouse")),
    step("elevator", "Buildings/belt_elevator", "Belts climb. Drag a belt from low ground up a cliff edge: a {belt_elevator} appears on the edge by itself and carries things up.",
         "Press Next."),
    step("build", "Buildings/lumber_camp", "Your turn. Build one more {lumber_camp} on a gold spot, then draw a belt from it to a tower: press on the camp, drag to the tower, let go. A wrong piece: point at it and press {key:X}.",
         "Click the Lumber camp button, then a gold spot.", {"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 4}, {"kind": "arrowToBar", "building": "lumber_camp"}, spots="lumber_camp"),
    step("more", "Buildings/arrow_tower", "Keep building while it is day: more camps, more belts, more towers. When the sky turns red, night is close.",
         "Build what you like. Press Next any time."),
    # Night 1: jumped to when it falls, whatever step he was on.
    step("night", "Units/hero", "Night is here: it is too late to build. Defend with your hero: right click near the monsters, his bow shoots by itself, {key:Tab} takes the axe for a crowd. Your walls hold them while your towers shoot: keep the walls standing.",
         "They come up the south road: your stone wall holds them there. Click a broken wall, then Repair.", {"trigger": "nightOver"}, {"kind": "arrowToPlace", "place": "southWall"}),   # the abbey's first nine nights come from the south rift only
    # Day 2 and after: what the guided tutorial teaches beyond the base.
    step("dawn", "Buildings/hearthfire", "Dawn. You held the night. Check your walls: click a broken piece, then Repair. Then make your base stronger before the next night.",
         "Press Next.", None, {"kind": "arrowToPlace", "place": "southWall"}),
    step("grow", "Buildings/hearthfire", "Your main base has levels. A bigger main base opens new buildings: click it, then Grow. It pays from your pile.",
         "Click the main base, then Grow.", {"trigger": "coreLevel", "count": 2}, {"kind": "arrowToCore"}),
    step("mine", "Buildings/mine", "Stone is your second resource. A {mine} digs it out of grey rock, and a {mason} cuts 2 stone into 1 block: blocks build stone walls and stone towers.",
         "Click the Mine button, then a gold spot.", {"trigger": "buildingPlaced", "kind": "mine", "count": 1}, {"kind": "arrowToBar", "building": "mine"}, spots="mine"),
    step("maker", "Buildings/combiner", "Wood arrows are weak. The {combiner} turns wood and stone into stone arrows, which hit much harder. A tower always shoots its best ammo first.",
         "Click the Arrow maker button, then a gold spot.", {"trigger": "buildingPlaced", "kind": "combiner", "count": 1}, {"kind": "arrowToBar", "building": "combiner"}, spots="combiner"),
    step("free", "Buildings/hearthfire", "You know the whole loop: build by day, feed the towers, defend by night. The nights grow harder. Good luck.",
         "Press Next."),
]

GAME = {"id": "tour", "name": "Tutorial", "map": "abbey-start", "textMax": 320, "holdsDay": False, "nightStep": "night", "skipButton": "Next",
        "places": PLACES, "steps": STEPS}


def base():
    b = json.load(open(os.path.join(HERE, "start-bases", "tour.json")))["prebuilt"]
    for x in b["buildings"]:
        x.pop("steps", None)   # level 1, his word
        if (x["kind"], tuple(x["pos"])) in EXEMPT:
            x["exempt"] = EXEMPT[(x["kind"], tuple(x["pos"]))]
    b["belts"] = [BELT_FIXES.get((tuple(line[0]), tuple(line[-1])), line) for line in b["belts"]]
    b["anyLevel"] = True
    return b


def main():
    abbey = json.load(open(os.path.join(HERE, "maps", "abbey.json")))
    m = copy.deepcopy(abbey)
    m["prebuilt"] = base()
    m["opening"] = "tour"
    m.pop("opensAtNight", None)
    with open(os.path.join(HERE, "maps", "abbey-start.json"), "w") as f:
        json.dump(m, f, indent=1)
        f.write("\n")
    p = os.path.join(HERE, "tutorial.json")
    t = json.load(open(p))
    t["games"] = [g for g in t["games"] if g.get("id") != "tour"] + [GAME]
    with open(p, "w") as f:
        json.dump(t, f, indent=1)
        f.write("\n")
    print(f"abbey-start: {len(m['prebuilt']['buildings'])} buildings, {len(m['prebuilt']['belts'])} belts, {len(m['prebuilt']['walls'])} walls, "
          f"{len(m['prebuilt'].get('cleared', []))} trees cleared; tour: {len(STEPS)} steps")


if __name__ == "__main__":
    main()
