#!/usr/bin/env python3
"""How a brain of the shapes comparison is judged (his order of 24 Nov: points are not the truth). One place, read by table.py,
decide.py and saturation.py: NIGHTS FIRST. In order: the total of nights held (the test games, both settings, every night), then the
mean night a game falls on, then the wall pieces lost (fewer is better); the points only as the last tie breaker, always shown."""
import json, os

def points(path):
    if not os.path.exists(path): return []
    return sorted(json.load(open(path))["points"], key=lambda p: p["round"])

def facts(p, night):
    out = {"round": p["round"], "score": p["score"], "seconds": p.get("seconds") or 0, "err": len(p.get("errorGames") or []), "terms": p.get("terms") or {}}
    for k in ("together", "base"):
        falls = [night + 1 if f == 99 or f > night else f for f in p["held"][k]]
        out[k] = {"byNight": [sum(1 for f in falls if f > n) for n in range(1, night + 1)], "fallsOn": sum(falls) / len(falls), "held": sum(f - 1 for f in falls), "games": len(falls)}
    out["nights"] = out["together"]["held"] + out["base"]["held"]
    out["fallsOn"] = (out["together"]["fallsOn"] + out["base"]["fallsOn"]) / 2
    out["walls"] = sum(n.get("piecesLost", 0) for n in p.get("togetherNights", []))
    return out

def key(f):
    """Higher is better: nights held, the night it falls on, fewer wall pieces lost, then points."""
    return (f["nights"], round(f["fallsOn"], 3), -round(f["walls"], 2), f["score"])

def at(path, rounds, night):
    pts = points(path)
    p = next((x for x in pts if x["round"] == pts[0]["round"] + rounds), None) if pts else None
    if not p: return None
    f = facts(p, night); f["secondsARound"] = (f["seconds"] - (pts[0].get("seconds") or 0)) / rounds if rounds else 0
    return f

def series(path, night): return [facts(p, night) for p in points(path)]


NAMES = {"none": "Blank none", "12": "Blank 12", "24-12": "Blank 24-12", "reduced": "Blank 12 fewer inputs", "48": "Blank 48", "24-24-24": "Blank 24-24-24"}
def shown(tag, rounds=None, draw=None):
    """The name of a brain of the comparison everywhere (his order of 24 Nov, less confusing names): "Blank 12, 10 rounds, try 1".
    Blank = trained from blank weights on all nights; the brain trained stage by stage before is "Iterative 12 (91 rounds)"."""
    s = NAMES.get(tag, "Blank " + tag)
    if rounds is not None: s += f", {rounds} rounds"
    if draw is not None: s += f", try {draw + 1}"
    return s
