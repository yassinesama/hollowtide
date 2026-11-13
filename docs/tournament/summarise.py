"""Print the numbers behind the bot tournament findings, so each finding quotes a counted number.
Usage: python3 summarise.py <run folder>"""
import collections
import json
import pathlib
import statistics as st
import sys

run = pathlib.Path(sys.argv[1])
G = [json.loads(l) for l in open(run / "games.jsonl") if l.strip()]
N = [json.loads(l) for l in open(run / "nights.jsonl") if l.strip()]
P = sorted({g["personality"] for g in G})
M = sorted({g["map"] for g in G})


def lasted(g):
    return g["lost_night"] - 1 if g["result"] == "lost" else g["last_night"]


print("games", len(G), "results", collections.Counter(g["result"] for g in G), "winter reached", sum(g["reached_winter"] for g in G), "survived", sum(g["survived_winter"] for g in G))
for p in sorted(P, key=lambda p: -st.mean(lasted(g) for g in G if g["personality"] == p)):
    gs = [g for g in G if g["personality"] == p]
    ls = [lasted(g) for g in gs]
    dmg = collections.Counter()
    for g in gs:
        dmg.update(g["damage_by"])
    tot = sum(dmg.values()) or 1
    top = ", ".join(f"{s} {v / tot * 100:.0f}%" for s, v in dmg.most_common(3))
    kill = collections.Counter(g.get("killed_by") for g in gs if g["result"] == "lost").most_common(3)
    lost = collections.Counter(g["lost_night"] for g in gs if g["result"] == "lost").most_common(3)
    print(f"{p:12} mean {st.mean(ls):.2f} median {st.median(ls)} best {max(ls)} winter {sum(g['reached_winter'] for g in gs)} | lost on {lost} | killed {kill} | dmg {top} | hero deaths {sum(g['hero_deaths'] for g in gs)} | empty-at-night min median {st.median(g['tower_empty_seconds_at_night'] for g in gs) / 60:.1f} | stolen median {st.median(g['items_stolen'] for g in gs)}")
print()
print("by map, mean nights survived over all personalities")
for m in M:
    gs = [g for g in G if g["map"] == m]
    print(f"{m:14} {st.mean(lasted(g) for g in gs):.2f}  best personality {max(P, key=lambda p: st.mean(lasted(g) for g in gs if g['personality'] == p))}  lost night 1 {sum(1 for g in gs if g['result'] == 'lost' and g['lost_night'] == 1)}/{len(gs)}")
print()
kills = collections.Counter(g.get("killed_by") for g in G if g["result"] == "lost")
print("killed by over all", kills.most_common(8))
night_lost = collections.Counter(g["lost_night"] for g in G if g["result"] == "lost")
print("lost night over all", sorted(night_lost.items()))
src = collections.Counter()
for g in G:
    src.update(g["damage_by"])
t = sum(src.values())
print("damage sources over all", [(s, f"{v / t * 100:.1f}%") for s, v in src.most_common(12)])
k = collections.Counter()
for g in G:
    k.update(g["kills_by"])
print("kills over all", k.most_common(8))
techs = collections.Counter(t.split("@")[0] for g in G for t in g["techs"])
print("techs", techs.most_common())
hc = [g for g in G if g["personality"] == "hero_carry"]
print("hero_carry hero share", sum(g["damage_by"].get("hero_bow", 0) + g["damage_by"].get("hero_sword", 0) for g in hc) / max(1, sum(sum(g["damage_by"].values()) for g in hc)))
for p in P:
    gs = [g for g in G if g["personality"] == p]
    print(p, "hero share", round(sum(g["damage_by"].get("hero_bow", 0) + g["damage_by"].get("hero_sword", 0) for g in gs) / max(1, sum(sum(g["damage_by"].values()) for g in gs)) * 100, 1), "units share", round(sum(g["damage_by"].get("units", 0) for g in gs) / max(1, sum(sum(g["damage_by"].values()) for g in gs)) * 100, 1))
