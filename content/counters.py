"""What kills each enemy fastest, worked out from the content numbers (16 Nov, for the wave designer page).

For every enemy and boss, every attacker the player has is scored: each tower with each ammo it eats, each unit, the hero's
bow and sword. From the numbers: damage a hit after the enemy's resist, immune and weakTo; hits to kill one; seconds to kill
one at full fire; ammo items a kill (towers only); and for a crowd, how many it hurts at once (splash, cone, chain, sword arc,
pierce) at the crowd spacing in limits.json. Then each enemy gets: the best tower and ammo, the best unit, bow or sword, and
what does nothing against it, each with a one line reason that shows the numbers.

What the numbers cannot tell (a rock landing where a runner was, a shield facing the tower, a boss charge or breath, a flyer
dodging) is marked "unmeasured: ask sim" on that row, not guessed.

Writes content/counters.json. Run: python3 -I content/counters.py
Base content, as the abbey reads it (maxRing 2). Ring 0 maps make runners weaker (rings.json "0"); that row says so."""
import json
import sys
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name):
    with open(os.path.join(HERE, name)) as f:
        return json.load(f)


ENEMIES = load("enemies.json")
BUILDINGS = load("buildings.json")
UNITS = load("units.json")
HERO = load("hero.json")
ITEMS = load("items.json")
SPACING = load("limits.json").get("crowdSpacing", 1.25)
RING0 = load("rings.json").get("0", {}).get("enemies", {})
# 16 Nov (sim 554c947): the pairs the numbers cannot settle, fought for real in the headless sim (one defender, a swarm of 10
# or one boss, ammo kept full, cut at 120 s). Rerun: dotnet run --project tools/headless -- counters out.json
MEASURED_FILE = os.path.join(HERE, "..", "tools", "headless", "counters-sim.json")
GROUP = 10   # a crowd to score area attacks on: one swarm of ten
MAP_RING = 2  # the abbey's maxRing: the best picks use only what it can build (the full list keeps everything)


def multiplier(e, kind, vs=None):
    """19 Nov (one source rule, sim rules 60): the attacker's vs table against the enemy's class is the truth (missing = 1)."""
    return float((vs or {}).get(e.get("class"), 1.0))


def crowd_hit(area_m2, chain=0, pierce=0):
    """How many of a swarm of GROUP one shot hurts: the crowd packs one enemy per SPACING squared."""
    if chain:
        return min(GROUP, chain)
    if pierce:
        return min(GROUP, pierce)
    if area_m2 <= 0:
        return 1
    return max(1, min(GROUP, int(area_m2 / (SPACING * SPACING))))


def name_of(item):
    return ITEMS.get(item, {}).get("name", item)


def attackers():
    """Every way the player hurts an enemy, as dicts with the same keys."""
    out = []
    for tname, t in BUILDINGS.items():
        if not isinstance(t, dict) or t.get("kind") != "tower" or t.get("retired"):
            continue
        for item, f in t.get("feeds", {}).items():
            if ITEMS.get(item, {}).get("retired"):
                continue
            area = 0.0
            if f.get("splashRadius"):
                area = math.pi * f["splashRadius"] ** 2
            elif f.get("coneDegrees"):
                area = math.pi * t["range"] ** 2 * f["coneDegrees"] / 360
            out.append({"id": f"{tname}+{item}", "kind": "tower", "label": f"{t['displayName']} with {name_of(item)}",
                        "damage": f["damage"], "damageKind": f["damageKind"], "perSecond": f["shotsPerSecond"],
                        "burn": f.get("burnDamagePerSecond", 0), "burnSeconds": f.get("burnSeconds", 0),
                        "hitsAir": t.get("hitsAir", False), "hitsGround": t.get("hitsGround", True), "waterOnly": t.get("hitsWaterOnly", False),
                        "range": t["range"], "minRange": t.get("minRange", 0), "shotsPerItem": f.get("shotsPerItem", 1),
                        "crowd": crowd_hit(area, f.get("chain", 0), f.get("pierceCount", 2 if f.get("effect") == "pierce" else 0)),
                        "level": t.get("level"), "ring": t.get("ring"), "effect": f.get("effect"), "projectile": f.get("projectile"),
                        "vs": dict(t.get("vs", {}), **f.get("vs", {}))})
    for uname, u in UNITS.items():
        area = math.pi * u["range"] ** 2 * u.get("coneDegrees", 0) / 360 if u.get("coneDegrees") else 0.0
        out.append({"id": f"unit:{uname}", "kind": "unit", "label": u["displayName"], "damage": u["damage"], "damageKind": u["damageKind"],
                    "perSecond": u["attacksPerSecond"], "burn": u.get("burnDamagePerSecond", 0), "burnSeconds": u.get("burnSeconds", 0),
                    "hitsAir": u.get("hitsAir", False), "hitsGround": True, "waterOnly": False, "range": u["range"], "minRange": 0,
                    "shotsPerItem": None, "crowd": crowd_hit(area), "ring": u.get("ring"), "effect": u.get("effect"), "projectile": u.get("projectile"),
                    "vs": u.get("vs", {})})
    sword_area = math.pi * HERO["swordRange"] ** 2 * HERO["swordArcDegrees"] / 360
    out.append({"id": "hero:bow", "kind": "hero", "label": "Hero's bow", "damage": HERO["bowDamage"], "damageKind": HERO["bowDamageKind"],
                "perSecond": HERO["bowShotsPerSecond"], "burn": 0, "burnSeconds": 0, "hitsAir": True, "hitsGround": True, "waterOnly": False,
                "range": HERO["bowRange"], "minRange": 0, "shotsPerItem": None, "crowd": 1, "effect": None, "projectile": "arrow", "vs": HERO.get("vs", {})})
    out.append({"id": "hero:sword", "kind": "hero", "label": "Hero's sword", "damage": HERO["swordDamage"], "damageKind": HERO["swordDamageKind"],
                "perSecond": HERO["swordHitsPerSecond"], "burn": 0, "burnSeconds": 0, "hitsAir": False, "hitsGround": True, "waterOnly": False,
                "range": HERO["swordRange"], "minRange": 0, "shotsPerItem": None, "crowd": crowd_hit(sword_area), "effect": "stagger", "projectile": None, "vs": HERO.get("vs", {})})
    return out


def reaches(a, e):
    if e.get("flies"):
        return a["hitsAir"]
    if e.get("swims") == "only":
        return a["waterOnly"] or a["kind"] != "tower" or a["hitsGround"]
    return a["hitsGround"] and not a["waterOnly"]


def unmeasured(a, e):
    """Pairs whose real result depends on movement or a special the numbers do not hold."""
    why = []
    if a.get("projectile") in ("rock", "firePot", "icePot") and e.get("speed", 0) >= 3:
        why.append("a thrown shot lands where the enemy stood; fast ones walk out of it (Lead shot tech helps)")
    if e.get("shield") and a["damageKind"] in e["shield"].get("blocks", []):
        sh = e["shield"]   # 17 Nov: frontTakes is the share let through in front (0 blocks it all), backTakes the weak back
        why.append(f"its shield lets {sh.get('frontTakes', 0):g} of {a['damageKind']} through from the front ({sh['arcDegrees']} degrees); from behind it takes x{sh.get('backTakes', 1):g}")
    if e.get("ignoresTowers") and a["kind"] == "tower":
        why.append("it ignores towers and leaps walls; how long it stays in range is a walk, not a number")
    if e.get("onlyTowersHurt") and a["kind"] != "tower":
        why.append("only towers hurt it")
    if e.get("chargeDamage") and a["kind"] in ("unit", "hero") and a["range"] < 3:
        why.append(f"its charge does {e['chargeDamage']} to what stands in front")
    if e.get("breathEverySeconds") and a["kind"] in ("unit", "hero") and a["range"] < e.get("breathTiles", 0):
        why.append(f"its breath reaches {e['breathTiles']} m, further than this one stands")
    return why


def score(a, e, hp):
    m = multiplier(e, a["damageKind"], a.get("vs"))
    if e.get("onlyTowersHurt") and a["kind"] != "tower":
        m = 0.0
    hit = a["damage"] * m
    burn = a["burn"] * m
    if not reaches(a, e) or hit + burn <= 0:
        return {"id": a["id"], "label": a["label"], "kind": a["kind"], "works": False,
                "why": "cannot reach it" if not reaches(a, e) else f"{e['displayName']} takes no {a['damageKind']}"}
    dps = hit * a["perSecond"] + burn
    hits = math.ceil(hp / hit) if hit > 0 else None
    secs = hp / dps
    row = {"id": a["id"], "label": a["label"], "kind": a["kind"], "works": True, "ring": a.get("ring") or 0, "damagePerHit": round(hit, 2), "multiplier": round(m, 2),
           "hitsToKill": hits, "secondsToKillOne": round(secs, 1), "hurtsAtOnce": a["crowd"],
           "crowdKillsPerMinute": round(60 * a["crowd"] / secs, 1)}
    if a["shotsPerItem"]:
        row["ammoPerKill"] = round(hits / a["shotsPerItem"], 2) if hits else None
        # One shot that hurts several of a swarm spends its ammo on all of them.
        row["ammoPerKillInSwarm"] = round(hits / a["shotsPerItem"] / a["crowd"], 2) if hits else None
    if a.get("level") is not None:
        row["fireLevel"] = a["level"]
    why = unmeasured(a, e)
    if why:
        row["unmeasured"] = "ask sim: " + "; ".join(why)
    return row


def line(r, e, hp, swarm=False):
    if not r["works"]:
        return f"{r['label']}: {r['why']}"
    hit = r["damagePerHit"]
    kills = f"{r['hitsToKill']} hit{'s' if r['hitsToKill'] != 1 else ''}" if r["hitsToKill"] else "burn only"
    s = f"{r['label']}: {hit:g} a hit against {hp} hp, {kills}, {r['secondsToKillOne']:g} s each"
    if r.get("ammoPerKill") is not None:
        s += f", {(r['ammoPerKillInSwarm'] if swarm else r['ammoPerKill']):g} ammo a kill" + (" in a swarm" if swarm and r["hurtsAtOnce"] > 1 else "")
    if swarm and r["hurtsAtOnce"] > 1:
        s += f", hurts {r['hurtsAtOnce']} of a swarm at once"
    return s


def measured_rows():
    """{(enemy, defender id): fight row} from the sim's bench; defender ids match ours (hero:sword, unit:knight, tower+ammo)."""
    if not os.path.exists(MEASURED_FILE):
        return {}
    with open(MEASURED_FILE) as f:
        d = json.load(f)
    out = {}
    for r in d.get("fights", []):
        dfd = r["defender"]
        if dfd in ("sword", "bow"):
            dfd = "hero:" + dfd
        elif "+" not in dfd and ":" not in dfd:
            dfd = "unit:" + dfd
        out[(r["enemy"], dfd)] = r
    return out


def fight_line(r):
    who = f"{r['killed']} of {r['count']}" if r["count"] > 1 else ("killed it" if r["killed"] else "did not kill it")
    s = f"measured: {who} in {r['seconds']:g} s"
    if r.get("shots"):
        s += f", {r['shots']} shots"
    if r.get("defenderFell"):
        s += ", the defender fell"
    if r.get("note"):
        s += f" ({r['note']})"
    return s


def main():
    att = attackers()
    fights = measured_rows()
    out = {"_about": "What kills each enemy fastest, from the content numbers (content/counters.py, 16 Nov). secondsToKillOne is at full "
                     "fire on one enemy; crowdKillsPerMinute counts how many of a swarm of 10 one shot hurts. Rows with 'unmeasured' "
                     "depend on movement or a special: the sim has to measure them.",
           "crowdSpacingMetres": SPACING, "swarmSize": GROUP, "enemies": {}}
    for ename, e in ENEMIES.items():
        hp = e["hp"]
        rows = [score(a, e, hp) for a in att]
        for r in rows:
            f = fights.get((ename, r["id"]))
            if f and f.get("seconds", 0) <= 0:   # the bench could not stage it (a swimmer needs water): still unmeasured
                r["unmeasured"] = "ask sim: " + (f.get("note") or "the bench could not stage it")
                continue
            if f:
                r["measured"] = {k: f.get(k) for k in ("count", "killed", "allDead", "seconds", "shots", "hits", "ammoUsed", "reachedCore", "defenderFell", "note")}
                r["measuredLine"] = fight_line(f)
                r.pop("unmeasured", None)
        works = [r for r in rows if r["works"]]
        crowd = e.get("ring", 0) <= 1 and not e.get("boss") and hp <= 60   # small ones come in swarms

        def best(kind):
            pool = [r for r in works if r["kind"] == kind and (r.get("ring") or 0) <= MAP_RING]
            # A pair the sim fought and lost (not all dead in 120 s) is no pick; one it won ranks by its measured time.
            lost = [r for r in pool if r.get("measured") and not r["measured"]["allDead"]]
            pool = [r for r in pool if r not in lost] or []
            for r in pool:
                if r.get("measured"):
                    r["secondsToKillOne"] = r["measured"]["seconds"] / max(1, r["measured"]["count"])
            if not pool:
                return None
            key = (lambda r: -r["crowdKillsPerMinute"]) if crowd else (lambda r: r["secondsToKillOne"])
            return sorted(pool, key=key)[0]

        bow = next((r for r in rows if r["id"] == "hero:bow"), None)
        sword = next((r for r in rows if r["id"] == "hero:sword"), None)
        hero = None
        if bow["works"] or sword["works"]:
            cands = [r for r in (bow, sword) if r["works"] and not (r.get("measured") and not r["measured"]["allDead"])]
            for r in cands:
                if r.get("measured"):
                    r["secondsToKillOne"] = r["measured"]["seconds"] / max(1, r["measured"]["count"])
            hero = None if not cands else sorted(cands, key=(lambda r: -r["crowdKillsPerMinute"]) if crowd else (lambda r: r["secondsToKillOne"]))[0]
        entry = {"displayName": e["displayName"], "hp": hp, "boss": bool(e.get("boss")), "flies": bool(e.get("flies")),
                 "comesInSwarms": crowd, "rankedBy": "kills a minute in a swarm of 10" if crowd else "seconds to kill one",
                 "bestTower": best("tower"), "bestUnit": best("unit"), "bestHero": hero,
                 "useless": [line(r, e, hp) for r in rows if not r["works"]],
                 "all": sorted(rows, key=lambda r: (not r["works"], r.get("secondsToKillOne", 1e9)))}
        for k in ("bestTower", "bestUnit", "bestHero"):
            if entry[k]:
                why = entry[k].get("measuredLine") or line(entry[k], e, hp, crowd)
                if entry[k].get("measuredLine"):
                    why = entry[k]["label"] + ": " + why
                entry[k] = dict(entry[k], reason=why)
        entry["lostWhenMeasured"] = [f"{r['label']}: {r['measuredLine']}" for r in rows if r.get("measured") and not r["measured"]["allDead"]]
        if ename in RING0:
            r0 = dict(e, **RING0[ename])
            entry["ring0Note"] = f"on ring 0 maps it has {r0['hp']} hp: " + "; ".join(
                line(score(a, r0, r0["hp"]), r0, r0["hp"]) for a in att if a["id"] in ("arrow_tower+wood", "arrow_tower+stone_arrow", "hero:sword"))
        out["enemies"][ename] = entry
    path = os.path.join(HERE, "counters.json")
    texts = {path: json.dumps(out, indent=1, ensure_ascii=False) + "\n"}
    # The wave designer page's shape (shift-sound, 16 Nov): best and worst ids, how, and which pairs the sim must measure.
    page = {}
    for ename, en in out["enemies"].items():
        picks = [en[k] for k in ("bestTower", "bestUnit", "bestHero") if en[k]]
        page[ename] = {"best": [p["id"] for p in picks],
                       "worst": [r["id"] for r in en["all"] if not r["works"] or (r.get("measured") and not r["measured"]["allDead"])],
                       "measured": False, "computed": True,
                       "how": " | ".join(p["reason"] for p in picks) or "nothing on the abbey hurts it",
                       "needsSim": [r["id"] for r in en["all"] if r.get("unmeasured")],
                       # 16 Nov: what the sim's bench saw for the pairs the numbers could not settle, one line each.
                       "measuredFights": {r["id"]: r["measuredLine"] for r in en["all"] if r.get("measuredLine")}}
        page[ename]["measured"] = bool(page[ename]["measuredFights"])
        if en.get("ring0Note"):
            page[ename]["ring0"] = en["ring0Note"]
    texts[os.path.join(HERE, "counters-page.json")] = json.dumps(page, indent=1, ensure_ascii=False) + "\n"
    # 19 Nov (one source rule): both files are made from the numbers only; --check says whether they still match the numbers.
    if "--check" in sys.argv:
        stale = [os.path.basename(k) for k, t in texts.items() if not os.path.exists(k) or open(k).read() != t]
        if stale:
            print("stale: " + ", ".join(stale) + " no longer match the numbers; run content/counters.py")
            sys.exit(1)
        return
    for k, t in texts.items():
        with open(k, "w") as f:
            f.write(t)
    for ename, en in out["enemies"].items():
        print(f"{ename}: tower {en['bestTower'] and en['bestTower']['id']} | unit {en['bestUnit'] and en['bestUnit']['id']} | hero {en['bestHero'] and en['bestHero']['id']}")
    print(f"wrote {path}")


def ammo_window(seconds):
    """Base tower, one exposed target at base HP, first shot ready at zero. No splash, moon, tech or travel time."""
    if not math.isfinite(seconds) or seconds <= 0:
        raise SystemExit("The firing window must be a positive number of seconds.")
    print(f"Base HP, ideal firing window [0, {seconds:g}s), every shot lands. Ammo is whole items per solo kill.")
    print("enemy | tower + feed | damage/hit | hits | ammo | towers needed in window")
    for name in ("runner", "husk", "rift_ox"):
        enemy = ENEMIES[name]
        for a in attackers():
            if a["id"] not in ("arrow_tower+wood", "arrow_tower+stone_arrow", "ballista_mast+wood", "ballista_mast+stone_arrow"):
                continue
            raw = a["damage"] * multiplier(enemy, a["damageKind"], a["vs"])
            hit = max(0, raw - enemy.get("armor", 0)) if a["damageKind"] == "physical" else raw
            if hit == 0:
                print(f"{name} | {a['id']} | blocked")
                continue
            hits = math.ceil(enemy["hp"] / hit)
            per_tower = math.ceil(seconds * a["perSecond"])
            print(f"{name} | {a['id']} | {hit:g} | {hits} | {math.ceil(hits / a['shotsPerItem'])} | {math.ceil(hits / per_tower)}")


if __name__ == "__main__":
    if sys.argv[1:2] == ["--ammo-window"]:
        if len(sys.argv) != 3:
            raise SystemExit("Usage: python3 content/counters.py --ammo-window SECONDS")
        ammo_window(float(sys.argv[2]))
    else:
        main()
