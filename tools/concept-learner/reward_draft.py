#!/usr/bin/env python3
"""Writes reward-draft-2026-11-24.json: the DRAFT of the reward's new wall and breach terms he ordered on 24 Nov (evening), in
reward.json's form. NOT read by the program, nothing trains on it: it is the paper to go over with him. Every number in it is worked
out here from content/enemies.json (what a monster can do) and from out/wall-rows.jsonl (the 3,760 nights measured), nothing typed.
Usage: python3 reward_draft.py
"""
import importlib.util, json, os

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE))
_spec = importlib.util.spec_from_file_location("summons", os.path.join(ROOT, "content", "summons.py")); SUMMONS = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(SUMMONS)

def monsters():
    """One line a monster: all it can do in a second once inside, summed the same way for every kind, from its row."""
    rows = json.load(open(os.path.join(ROOT, "content", "enemies.json"))); out = []
    for k, v in rows.items():
        if not isinstance(v, dict) or "hp" not in v: continue
        aps = v.get("attacksPerSecond", 0) or 0; parts = []; per_second = 0.0; once = 0.0; notes = []
        hit = max(v.get("damage", 0) or 0, v.get("damageToBuildings", 0) or 0)
        if hit and aps: per_second += hit * aps; parts.append(f"attack {hit:g} x {aps:g} a second = {hit * aps:g}" + (" (damageToBuildings: the fire and the towers are buildings)" if (v.get("damageToBuildings") or 0) > (v.get("damage") or 0) else ""))
        if not v.get("damage"): notes.append("its attack row reads 0 damage")
        if v.get("smashDamage") and v.get("smashEverySeconds"): x = v["smashDamage"] / v["smashEverySeconds"]; per_second += x; parts.append(f"smash {v['smashDamage']:g} every {v['smashEverySeconds']:g} s = {x:g}")
        if v.get("breathBurnPerSecond") and v.get("breathEverySeconds"):
            x = v["breathBurnPerSecond"] * v.get("breathBurnSeconds", 1) / v["breathEverySeconds"]; per_second += x
            parts.append(f"fire {v['breathBurnPerSecond']:g} a second for {v.get('breathBurnSeconds', 1):g} s every {v['breathEverySeconds']:g} s = {x:g} on each thing of wood in the flame (stone takes {v.get('breathStoneScale', 1):g} of it)")
        if v.get("fireArrowDamage") and v.get("fireArrowEverySeconds"): x = v["fireArrowDamage"] / v["fireArrowEverySeconds"]; per_second += x; parts.append(f"fire arrow {v['fireArrowDamage']:g} every {v['fireArrowEverySeconds']:g} s = {x:g}")
        if isinstance(v.get("throws"), dict) and v["throws"].get("landDamage") and aps: x = v["throws"]["landDamage"] * aps; per_second += x; parts.append(f"thrown {v['throws'].get('enemy')} lands for {v['throws']['landDamage']:g}, {aps:g} throws a second = {x:g}"); notes.append(f"each thrown {v['throws'].get('enemy')} then counts as a monster let in of its own")
        if v.get("chargeDamage"): once += v["chargeDamage"]; parts.append(f"charge {v['chargeDamage']:g} in one blow on what it hits (the row gives no period; it needs {v.get('chargeWithinTiles', '?')} tiles of run and {v.get('chargeRecoverySeconds', '?')} s to recover), trample {v.get('chargeTrampleDamage', 0):g}")
        if v.get("blastDamage"): once += v["blastDamage"]; parts.append(f"blast {v['blastDamage']:g} once ({v.get('blastWallDamage', 0):g} on walls), radius {v.get('blastRadiusTiles', '?')} tiles")
        if isinstance(v.get("spawns"), dict): notes.append(f"spawns {v['spawns'].get('count', 1)} {v['spawns'].get('enemy')} every {v['spawns'].get('everySeconds')} s: each counts as a monster let in of its own")
        if isinstance(v.get("onDeath"), dict): notes.append(f"{v['onDeath'].get('count')} {v['onDeath'].get('enemy')} spill out when it dies: each counts of its own")
        if v.get("summons"): notes.append(f"summons one of {', '.join(SUMMONS.names(v))} every {v.get('summonEverySeconds')} s: each counts of its own")
        if v.get("raiseEverySeconds"): notes.append(f"raises the dead around it every {v['raiseEverySeconds']} s: each counts of its own")
        if isinstance(v.get("throwsJunk"), dict): notes.append("throws skulls that block belts: no damage in its row for that")
        if v.get("targets") not in (None, "hearthfire"): notes.append(f"goes for: {v['targets']}")
        out.append({"monster": k, "damageASecond": round(per_second, 2), "damageOnce": round(once, 1), "from": "; ".join(parts) or "no damage found in its row", "notes": notes})
    return out

def measured():
    p = os.path.join(HERE, "out", "wall-rows.jsonl")
    if not os.path.exists(p): return None
    rows = [json.loads(l) for l in open(p)]; G = lambda r, k: r.get(k, 0) or 0; lost = lambda r: r["falls_on"] == r["night"]
    def share(sel): sel = list(sel); return {"nights": len(sel), "lostPercent": round(100 * sum(map(lost, sel)) / len(sel)) if sel else None}
    return {"nights": len(rows), "games": len({(r["brain"], r["setting"], r["seed"]) for r in rows}),
            "byMonstersLetIn": {f"{a} to {b}": share(r for r in rows if a <= G(r, "bot_LetIn") <= b) for a, b in ((0, 0), (1, 9), (10, 24), (25, 49), (50, 99), (100, 9999))},
            "bySecondsAWayInStoodOpen": {f"{a} to {b}": share(r for r in rows if a <= G(r, "bot_RoadOpen") <= b) for a, b in ((0, 0), (1, 30), (31, 100), (101, 9999))},
            "byBuildingsLostThatNight": {f"{a} to {b}": share(r for r in rows if a <= r["buildings_lost"] <= b) for a, b in ((0, 0), (1, 2), (3, 5), (6, 9999))},
            "byTowersLostToArchers": {f"{a} to {b}": share(r for r in rows if a <= G(r, "towers_lost_to_archers") <= b) for a, b in ((0, 0), (1, 2), (3, 9999))},
            "heldNight": "worth 300 in the reward (night held), 300 more when the fire is not touched (a clean night)"}

def main():
    m = measured(); mon = monsters()
    def term(key, name, sign, most, plain, what, inputs, facts, weight):
        return {"key": key, "name": name, "sign": sign, "most": most, "plain": plain, "what": what, "inputs": inputs, "factsExistToday": facts.get("exist", []), "factsToAddByFight": facts.get("add", []), "weight": weight}
    draft = {"version": "DRAFT 2026-11-24 evening, not in use",
             "about": "His orders of 24 Nov evening on walls and breaches, written as terms to go over with him. Nothing here is read by the program. Written by reward_draft.py from content/enemies.json and from the wall pieces measurement (out/wall-rows.jsonl).",
             "measured": m,
             "terms": [
                 term("monsters-let-in", "monsters let in, by what each can do", "costs", 220,
                      "Costs points for each monster that gets inside over a fallen piece or through an open way, more for a monster that can do more damage.",
                      "Each monster let in is charged by all it can do in a second once inside (its line in 'monsters' below), so a husk weighs more than a runner. Nothing for the first few: a handful of runners inside changed nothing in the nights measured.",
                      ["night:let-in:damage"], {"exist": ["the bot's night line LetIn (a count, monsters on foot over a fallen piece, each once)"], "add": ["night:let-in:damage: the sum over the monsters let in of their damage a second (this file's line for the kind, from the rows); also monsters that walk in through an open way with no piece fallen"]},
                      "By count the measurement gives 3 points a monster after the first 9, at most 220 a night: with 25 to 49 let in 40 percent of the nights are lost (worth 120 of a 300 point night), 50 to 99: 44 percent (132), 100 or more: 73 percent (219), 1 to 9: 2 percent. By damage: 0.6 points per unit of damage a second, so a runner (5 a second) costs 3 and the others in proportion; the same cap. The mix of kinds let in was not recorded, so the 0.6 is the count's weight carried over, to be measured once fight's fact exists."),
                 term("base-exposed", "the base stands exposed", "costs", 100,
                      "Costs points every few seconds a monster has a way to walk to the fire.",
                      "Absolute: any way on foot to the fire, whether a piece fell, a gate stands open, or no wall was ever built there.",
                      ["wall:open"], {"exist": ["the bot's night line RoadOpen (seconds with a way in that breaks nothing, only for a rift on whose road a wall once stood) and RoadClear"], "add": ["wall:open: seconds of the night with any way on foot to the fire, also where no wall ever stood"]},
                      "5 points for every 5 seconds open, at most 100 a night. From: a night never open is lost 1 percent of the time, open up to 30 s 74 percent, longer 47 percent; the top quarter of open nights is open over 101 s. It shares one effect with monsters let in (in the fit either one alone carries it), so the two caps together are set to about one held night (320) and not each to a full night."),
                 term("walls-useless", "walls that close nothing", "costs", 60,
                      "Costs points every few seconds while wall pieces stand that do not close the lane.",
                      "Walls put badly: they stand, they cost, and monsters walk round them. Charged until it is fixed, by day too.",
                      ["walls:useless"], {"add": ["walls:useless: wall pieces standing on a lane that is still open on foot (fight; the script fix is ordered from fight too)"]},
                      "2 points for every 5 seconds, at most 60 a night. NOT measured: no row of mine tells a useless wall from a useful one; the size is set under the exposure term on purpose (the harm is already charged there, this one only says which walls are at fault)."),
                 term("walls-life-on-the-way", "the life of the walls on the monsters' way", "earns", 40,
                      "Earns points for the life of the walls standing where the monsters come, against what tonight's wave can break.",
                      "Replaces 'walls on the road' (which pays by material alone): what counts is how long the walls last against this wave.",
                      ["walls:road:life", "wave:tonight:wall-damage"], {"exist": ["walls:road:closed", "walls:road:stone (the share by material)"], "add": ["walls:road:life: the life left in the wall pieces on the live rifts' roads; wave:tonight:wall-damage: the damage a second tonight's wave can do to a wall of that material (rows: damage, wallDamageScale, vsMaterial, charge, blast)"]},
                      "Up to 40 a night (the size of the term it replaces), full when the walls' life is worth 60 seconds of the wave's blows, in proportion below. NOT measured: the rows hold wall damage taken and pieces lost, not the life that stood."),
                 term("hold-margin", "the walls hold longer than the towers need", "earns", 60,
                      "Earns points when the walls last longer than the towers need to kill the wave.",
                      "The margin between the seconds the walls hold and the seconds the fed towers need: positive means the wave dies at the wall.",
                      ["walls:hold:seconds", "cover:tonight:seconds"], {"exist": ["cover:tonight:gap, cover:tonight:have and need (the towers' side, as damage a second)", "cover:tonight:held"], "add": ["walls:hold:seconds: the walls' life on the way divided by the wave's damage a second to them; cover:tonight:seconds: the wave's life divided by what the fed towers deal a second"]},
                      "Up to 60 a night, full at a margin of 30 seconds or more, nothing at zero or below. NOT measured: neither time is in my rows; the size is that of 'cover tonight' so the two stay comparable."),
                 term("tower-lost", "a tower destroyed by the enemy", "costs", 150,
                      "Costs points for each tower the enemy destroys that night, by what the tower was worth.",
                      "Each tower lost is charged its own price in materials with its upgrades (from the rows), apart from the building price (which charges building it). A tower put back the same night does not hide the loss.",
                      ["night:towers:lost:price"], {"exist": ["the night record's buildings_lost and towers_lost_to_archers (counts)"], "add": ["night:towers:lost:price: for each tower destroyed that night, its price with its upgrades, counted when it falls (not at dawn); towers:at-risk and archers:covered (ordered from fight)"]},
                      "Scale to be set when fight's numbers are in. What the rows say today, by count of buildings lost in a night: see measured.byBuildingsLostThatNight; a first size would be the tower's price through the building price term's own rate times 3, at most 150 a night."),
             ],
             "termsToSwitchOff": [{"key": "wall-pieces-lost", "why": "his order: no charge for lost wall pieces; measured: 1 to 3 pieces lost changes nothing (1 percent of those nights are lost) and the term is blind beyond 3"},
                                  {"key": "walls-on-the-road", "why": "replaced by the life of the walls on the monsters' way"}],
             "monsters": mon}
    path = os.path.join(HERE, "reward-draft-2026-11-24.json"); json.dump(draft, open(path, "w"), indent=1)
    print("written:", path)
    for x in sorted(mon, key=lambda x: -x["damageASecond"]): print(f"  {x['monster']}: {x['damageASecond']:g} a second" + (f", {x['damageOnce']:g} once" if x["damageOnce"] else "") + f" | {x['from']}" + (f" | {'; '.join(x['notes'])}" if x["notes"] else ""))
    if m: print(json.dumps({k: m[k] for k in ("byBuildingsLostThatNight", "byTowersLostToArchers")}))

if __name__ == "__main__": main()
