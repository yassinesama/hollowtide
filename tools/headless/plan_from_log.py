"""A player's command log (the game's replay .jsonl) turned into a base plan for the plan bot (tools/headless/PlanBot.cs).

21 Nov (bots): his 19 Nov abbey game, which held night 1 on today's rules, is the best start the search has. His builds, belts, walls and
fire growth are kept in his order, without their times (the bot makes each move when it can pay). Hero walks, gathering, focus and the
rest are the bot's own. Upgrades are left out (they name buildings by the game's ids).

    python3 -I tools/headless/plan_from_log.py <log.jsonl> [last day, default 7] > plan.json
"""
import json
import sys


def main():
    path, last = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 7
    lines = open(path).read().splitlines()
    moves, n = [], 0
    day_ticks = 20 * 60 * 5
    for line in lines[1:]:
        c = json.loads(line)
        if "cmd" not in c:
            continue
        a = c["args"]
        if c["cmd"] == "PlaceBuilding":
            n += 1
            moves.append({"do": "build", "id": f"b{n}", "kind": a["Kind"], "x": a["Pos"]["x"], "y": a["Pos"]["y"], "rot": a.get("Rotation", 0)})
        elif c["cmd"] == "PlaceBelt":
            moves.append({"do": "belt", "points": [[p["x"], p["y"]] for p in a["Points"]]})
        elif c["cmd"] == "PlaceWall":
            moves.append({"do": "wall", "kind": a["Kind"], "a": [a["From"]["x"], a["From"]["y"]], "b": [a["To"]["x"], a["To"]["y"]]})
        elif c["cmd"] == "GrowHearthfire":
            moves.append({"do": "grow"})
    print(json.dumps({"name": "his-game-19nov", "moves": moves}, indent=1))


if __name__ == "__main__":
    main()
