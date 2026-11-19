"""19 Nov afternoon (Yassine: "teach about repair too after the first night, to repair damage if any"): the guided game's repair
step covers walls, gates, towers and buildings (sim's nothingHurt, ui's arrowToHurt) and is skipped with a short line when the
night did no damage (sim's skippedText); the plain game shows the same lesson at dawn 1 only when something is hurt (sim's
dawn_hurt); the first day checklist gets its morning row. Prices as the sim has them: a building repairs for at most half its
build price (repairShare 0.5 times the health it lacks), a ruin is restored for half its price, a wall piece mends with a
little of its own material (palisade: 1 wood per 300 health). Keys as ui has them: R on a selected card or a box selection.
Run once: python3 -I content/repair_lesson.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
LINE = ("Morning: repair the night's damage. Select a hurt wall or building, or drag a box over several, and press R: it repairs "
        "what is hurt and restores what is a ruin. A building costs at most half its price, a wall a little wood.")

p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
g = [g for g in d["games"] if g["id"] == "guided-wood"][0]
s = [s for s in g["steps"] if s["id"] == "repair"][0]
s.update({
    "icon": "Buildings/palisade",
    "text": "Morning: repair the night's damage. Select what is hurt, or box several, then press R.",
    "skippedText": "Nothing to repair this time.",
    "pass": {"trigger": "nothingHurt"},
    "mission": "Repair the damage",
    "helper": {"kind": "arrowToHurt", "text": "The arrow shows the most hurt piece: select it and press R."},
})
for tok in ("card:repair", "select:volley_tower", "select:ballista_mast", "select:gate"):
    if tok not in s["allow"]:
        s["allow"].append(tok)
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")

p = os.path.join(HERE, "advice.json")
t = open(p).read()
end = t.rindex("\n  ]")
t = t[:end] + ",\n    " + json.dumps({"id": "dawn_repair", "when": "dawn_hurt", "night": 1, "line": LINE, "icon": "Buildings/palisade"}) + t[end:]
json.loads(t)
open(p, "w").write(t)

p = os.path.join(HERE, "words.json")
w = open(p).read()
a = '"level_up": "Your main base can level up'
assert w.count(a) == 1
w = w.replace(a, '"repair": "Morning: repair the night\'s damage (select it, or box several, and press R)", ' + a)
json.loads(w)
open(p, "w").write(w)
print("repair lesson written")
