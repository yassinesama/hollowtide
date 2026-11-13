"""Keeps each personality's best and worst recorded bot games for the replay viewer's menu (13 Nov, design: Yassine judges
the bots himself).

Reads every replays/<id>/meta.json and marks.json in the app's data folder. Per map and personality it keeps the games that
went furthest (best) and its earliest losses (worst), names each "yassine, valley, night 7 (best)" or "yassine, valley, lost
night 2 (worst)", and writes its "why" line from what happened in that game: the night it fell, the first breach and by
what, the lowest Hearthfire. Games made on another sim, and the rest, move to replays-pool/, out of the menu, kept on disk.
Then it rewrites replays/index.json. Usage: python3 -I unity/tools/pick_replays.py [how many of each, default 3]
"""
import json
import os
import shutil
import sys

DATA = os.path.expanduser("~/Library/Application Support/hollowtide/Hollowtide")
LIVE, POOL = os.path.join(DATA, "replays"), os.path.join(DATA, "replays-pool")


def load(folder):
    games = []
    if not os.path.isdir(folder):
        return games
    for name in sorted(os.listdir(folder)):
        d = os.path.join(folder, name)
        try:
            meta = json.load(open(os.path.join(d, "meta.json")))
            marks = json.load(open(os.path.join(d, "marks.json")))
        except (OSError, ValueError):
            continue
        nights = [m for m in marks if m["kind"] == "night"]
        low = next((m for m in marks if m["kind"] == "lowest_hearthfire"), None)
        loss = next((m for m in marks if m["kind"] == "first_big_loss"), None)
        games.append({"dir": d, "meta": meta, "nights": len(nights), "low": low, "loss": loss, "last_night": nights[-1]["tick"] if nights else None})
    return games


def why(g):
    m = g["meta"]
    parts = []
    if m["outcome"] == "won":
        parts.append("holds every night")
        if g["low"]:
            parts.append(g["low"]["label"][0].lower() + g["low"]["label"][1:])   # only a survivor's lowest says anything
    else:
        # How long the last night held (a lost game's lowest Hearthfire is always 0%).
        held = (m["ticks"] - g["last_night"]) / 20 / 60 if g["last_night"] is not None else None
        parts.append(f"falls {held:.0f} min into night {g['nights']}" if held is not None else f"falls on night {g['nights']}")
    if g["loss"]:
        parts.append(g["loss"]["label"][0].lower() + g["loss"]["label"][1:])
    return f"{m['personality']}: " + ", ".join(parts)


def main():
    games = load(LIVE) + load(POOL)
    # Only games made on the sim this app carries replay exactly; the rest go to the pool.
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    build = open(os.path.join(root, "unity/Assets/Hollowtide/Bridge/Sim/Game/SimBuild.cs")).read()
    sim_now = build.split('public const string Commit = "')[1].split('"')[0]
    old = [g for g in games if g["meta"].get("simCommit") != sim_now]
    games = [g for g in games if g["meta"].get("simCommit") == sim_now]
    for g in old:
        if os.path.dirname(g["dir"]) == LIVE:
            os.makedirs(POOL, exist_ok=True)
            shutil.move(g["dir"], os.path.join(POOL, os.path.basename(g["dir"])))
    if old:
        print(f"pick: {len(old)} games made on another sim set aside")
    if not games:
        print("pick: no recorded games")
        return
    # Per map and personality (design 13 Nov, Yassine judges the bots): its 3 games that went furthest and its 3 earliest losses.
    per = int(sys.argv[1]) if len(sys.argv) > 1 else 3
    groups = {}
    for g in games:
        groups.setdefault((g["meta"]["map"], g["meta"]["personality"]), []).append(g)
    keep = []
    for (mp, pers), gs in sorted(groups.items()):
        gs.sort(key=lambda g: (g["meta"]["outcome"] == "won", g["nights"], g["meta"]["ticks"]), reverse=True)
        best = gs[:per]
        worst = [g for g in reversed(gs) if g not in best][:per]
        place = os.path.basename(mp)
        for g in best:
            g["meta"]["reached"] = f"{pers}, {place}, " + ("won" if g["meta"]["outcome"] == "won" else f"night {g['nights']}") + " (best)"
        for g in worst:
            g["meta"]["reached"] = f"{pers}, {place}, lost night {g['nights']} (worst)"
        keep += best + worst
    os.makedirs(LIVE, exist_ok=True)
    os.makedirs(POOL, exist_ok=True)
    kept_ids = set()
    for g in keep:
        g["meta"]["why"] = why(g)
        target = os.path.join(LIVE, os.path.basename(g["dir"]))
        if g["dir"] != target:
            shutil.move(g["dir"], target)
            g["dir"] = target
        json.dump(g["meta"], open(os.path.join(target, "meta.json"), "w"), indent=1)
        kept_ids.add(g["meta"]["id"])
    for g in games:
        if g["meta"]["id"] not in kept_ids and os.path.dirname(g["dir"]) == LIVE:
            shutil.move(g["dir"], os.path.join(POOL, os.path.basename(g["dir"])))
    index = [{k: g["meta"].get(k) for k in ("id", "personality", "map", "reached", "why", "ticks")} | {"simHash": g["meta"].get("simCommit")} for g in keep]
    json.dump(index, open(os.path.join(LIVE, "index.json"), "w"), indent=1)
    print(f"pick: {len(keep)} of {len(games)} games kept for the menu")
    for g in keep:
        print(f"  {g['meta']['id']}: {g['meta']['reached']} ({g['meta']['why']})")


main()
