#!/usr/bin/env python3
"""The rollback rule at a test point (design, 24 Nov, after round 96 lost nights it held).

Usage: python3 accept.py <curve file> <accepted totals file> <night being trained>
Reads the curve's last point's wide test (seeds that give different games, towers alone and full game).
  total = nights held, added over every game of both settings (a game that holds 7 nights counts 7)
  last passed night = the night before the one being trained: games holding it, per setting
The new centre is ACCEPTED when the total is not lower than the accepted one's by more than 2 and the last passed night is not
lower at all in either setting. With no accepted totals yet, the point is the first accepted centre.
Prints one line; writes the totals file on accept; exits 0 on accept, 1 on reject, 2 when the point has no wide test.
"""
import json, os, sys

def main(curve, totals, night):
    p = json.load(open(curve))["points"][-1]
    w = p.get("wide")
    if not w: print("accept: the point has no wide test: nothing judged"); return 2
    b, t = w["base"]["heldByNight"], w["together"]["heldByNight"]
    last = night - 1
    now = {"round": p["round"], "total": sum(b) + sum(t), "lastPassedNight": last,
           "full": t[last - 1] if last >= 1 else None, "towersAlone": b[last - 1] if last >= 1 else None,
           "trainedNightFull": t[night - 1], "trainedNightTowersAlone": b[night - 1], "games": w["together"]["of"], "seeds": w["seeds"]}
    if not os.path.exists(totals):
        json.dump(now, open(totals, "w")); print(f"accept: first accepted centre, round {now['round']}: total nights held {now['total']}, night {last} held full game {now['full']} and towers alone {now['towersAlone']} of {now['games']}"); return 0
    acc = json.load(open(totals))
    why = []
    if now["total"] < acc["total"] - 2: why.append(f"total nights held {now['total']} against {acc['total']} (more than 2 lower)")
    if last >= 1 and acc.get("lastPassedNight") == last:
        if now["full"] < acc["full"]: why.append(f"night {last} full game {now['full']} against {acc['full']}")
        if now["towersAlone"] < acc["towersAlone"]: why.append(f"night {last} towers alone {now['towersAlone']} against {acc['towersAlone']}")
    if why:
        print(f"REJECT round {now['round']} against the accepted round {acc['round']}: " + "; ".join(why)); return 1
    json.dump(now, open(totals, "w"))
    print(f"accept: round {now['round']}: total nights held {now['total']} (accepted before: {acc['total']}), night {last} held full game {now['full']} and towers alone {now['towersAlone']} of {now['games']}; night {night}: full game {now['trainedNightFull']}, towers alone {now['trainedNightTowersAlone']}")
    return 0

if __name__ == "__main__":
    if len(sys.argv) != 4: print(__doc__); sys.exit(2)
    sys.exit(main(sys.argv[1], sys.argv[2], int(sys.argv[3])))
