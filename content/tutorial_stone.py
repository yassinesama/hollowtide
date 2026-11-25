"""19 Nov evening (Yassine: the tutorial carries "different ammo, different result in terms of damage"; steps merged and unhurried).
Rewrites the Tutorial's stone chapter (tutorial.json game guided-stone): the start set's arrow tower, on wood, is switched to stone
arrows and the step passes when it shoots them (sim's ammoChanged); the line gives the damage of a shot per ammo, read from
buildings.json now, so it cannot go stale (words_audit checks it too). Two towers in one step, the ballista built and fed in one.
The gold belt ghost shows each belt (sim's demo, look, demoTo). Run again after an edit: it rebuilds from the ids it knows."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
TOWER = "arrow_tower"
AMMO = ["wood", "stone_arrow", "iron_arrow"]
b = json.load(open(os.path.join(HERE, "buildings.json")))
dmg = {a: b[TOWER]["feeds"][a]["damage"] for a in AMMO}
p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
g = [g for g in d["games"] if g["id"] == "guided-stone"][0]
old = {s["id"]: s for s in g["steps"]}
need = {"grow", "mine", "combiner", "stoneBelt", "woodBelt", "towerFocus", "hold", "holdArchers", "holdBats", "dawn2"}
missing = need - set(old)
if missing:
    raise SystemExit(f"guided-stone lacks {sorted(missing)}")
src = {**old}
tower_allow = sorted(set(old.get("tower3", old.get("towers", {})).get("allow", [])) | set(old["woodBelt"]["allow"]))
mast_allow = sorted(set(old.get("ballistaFeed", old.get("ballista", {})).get("allow", [])) | set(tower_allow))
ammo_line = ("Better ammo hits harder: " + ", ".join(f"{{{a}}} {dmg[a]}" for a in AMMO) +
             f" a shot. Belt {{stone_arrow}} to your {{{TOWER}}}.")
steps = [
    old["grow"],
    dict(old["mine"], text="Build a {mine} on grey rocks: stone is your second resource."),
    dict(old["combiner"], text="Build a {combiner}: 3 wood and 1 stone make 3 stone arrows."),
    dict(old["stoneBelt"], text="Belt the {stone} from the mine into a red arrow of the combiner.", demo="belt", look="mine", demoTo="combiner"),
    dict(old["woodBelt"], text="It needs {wood} too: a {belt_junction} on the wood belt, then a belt to the combiner.",
         demo="belt", look="belt_junction", demoTo="combiner"),
    {"id": "ammo", "icon": "Items/stone_arrow", "text": ammo_line,
     "pass": {"trigger": "ammoChanged", "kind": TOWER}, "then": {"do": "next"}, "mission": "Better arrows",
     "demo": "belt", "look": "combiner", "demoTo": TOWER,
     "helper": {"kind": "arrowToBuilding", "building": TOWER, "text": "Click the tower: its card shows the damage of what it shoots."},
     "allow": tower_allow},
    {"id": "towers", "icon": "Buildings/arrow_tower", "text": "Two more {arrow_tower}, fed {stone_arrow}: a {belt_junction} on the arrow belt feeds each.",
     "pass": {"trigger": "towerHolding", "kind": TOWER, "item": "stone_arrow", "count": 3}, "then": {"do": "next"},
     "mission": "Three towers on stone arrows", "missionCounts": True,
     "helper": {"kind": "arrowToBar", "building": TOWER, "text": "A tower, a junction on the arrow belt, a belt to it."}, "allow": tower_allow},
    {"id": "ballista", "icon": "Buildings/ballista_mast", "text": "Bats fly over walls. Build a {ballista_mast} and belt {wood} to it: it hits air and ground.",
     "pass": {"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 1}, "then": {"do": "next"},
     "mission": "Ready for flyers", "demo": "belt", "demoTo": "ballista_mast",
     "helper": {"kind": "arrowToBar", "building": "ballista_mast", "text": "Pick the mast, then a junction on a wood belt and a belt to it."},
     "allow": mast_allow},
    old["towerFocus"], old["hold"], old["holdArchers"], old["holdBats"], old["dawn2"],
]
g["steps"] = steps
# 19 Nov evening (design, Yassine's no backward compat): the old First Night game is off the Tutorial's path; ui starts nothing
# with it and sim's tests read a frozen copy (be8f4e4e)
d["games"] = [x for x in d["games"] if x["id"] != "first-night"]
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print(f"guided-stone: {len(steps)} steps; ammo line: {ammo_line}")
