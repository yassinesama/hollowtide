"""21 Nov: his final rule is "towers shoot always, except when a cliff in front of them prevents them" (sim rules 95, World.Sight.cs), so the stone chapter is flat again and its towers
step says what it said before. 20 Nov (rules 95: walls block a ground tower's sight, high ground sees over them; the stone chapter's base now stands on high
ground, content/guided_maps.py): the stone chapter's towers step says why ("Walls block shots from towers on the ground; build up
high to shoot over"). Also the wood chapter's planks wait (his words: "only 3 planks passing, cause the rest will follow"): it passes
when 3 planks have ARRIVED at the fire during the step, not when the pile holds 3 (the step before already brings 3, so the pile
test passed on sight). Run once: python3 -I content/tutorial_sight.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "tutorial.json")
d = json.load(open(p))
games = {g["id"]: g for g in d["games"]}
towers = next(s for s in games["guided-stone"]["steps"] if s["id"] == "towers")
towers["text"] = "Two more {arrow_tower}, fed {stone_arrow}: a {belt_junction} on the arrow belt feeds each."   # 21 Nov: only a cliff hides a target (his rule), so the wall line and the hill went
wait = next(s for s in games["guided-wood"]["steps"] if s["id"] == "planksWait")
wait["pass"] = {"trigger": "itemsArrived", "kind": "hearthfire", "item": "plank", "count": 3}
open(p, "w").write(json.dumps(d, indent=2, ensure_ascii=False) + "\n")
print("guided-stone towers: its plain line; guided-wood planksWait: 3 planks arrive at the fire")
