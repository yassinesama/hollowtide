#!/usr/bin/env python3
"""A FAKE game for testing the wave designer's live link without Unity. Its numbers are made up.

Usage: fake_game.py [--live DIR] [--night N] [--no-retry] [--fast] [--seconds S]
Test it against a server started with WAVES_LIVE=DIR, so made up rows never land in the real live/ folder.
Writes live/status.json every second (with "fake": true, which the page shows) and a made up row in live/results.json
when each night ends, in the shape agreed with shift-world on 16 Nov. Reads live/command.json like the game: acts once
per id, deletes it, reports in status.lastCommand. --no-retry answers "the game cannot retry yet", like the first real
version. --fast makes a day 4 s, a dusk 2 s and a night 8 s. Stop it with ctrl c; it deletes live/status.json on exit.
"""
import argparse
import datetime
import json
import pathlib
import random
import time

ROOT = pathlib.Path(__file__).resolve().parents[3]
LIVE = ROOT / "live"
DESIGN = ROOT / "content/maps/abbey-waves-design.json"
DEFENDERS = ["arrow_tower+wood", "arrow_tower+stone_arrow", "hero:sword", "hero:bow", "unit:pyromancer", "flame_tower+coal", "other"]


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def write(name, data):
    LIVE.mkdir(exist_ok=True)
    tmp = LIVE / ("." + name + ".tmp")
    tmp.write_text(json.dumps(data, indent=1) + "\n")
    tmp.replace(LIVE / name)


def design():
    try:
        return json.loads(DESIGN.read_text())
    except (OSError, ValueError):
        return {"waves": [], "saved": None}


def result(night, attempt, outcome, seconds):
    d = design()
    w = next((x for x in d.get("waves", []) if x.get("night") == night), {"rift_a": [{"enemy": "runner", "count": 20}], "rift_b": []})
    spawned, killed, left, through = {}, {}, {}, {}
    total = 0
    for r in ("rift_a", "rift_b"):
        spawned[r], killed[r], left[r] = {}, {}, {}
        for e in w.get(r, []):
            n = e["count"]
            lost = random.randint(0, max(1, n // 12)) if outcome != "held" or random.random() < 0.4 else 0
            spawned[r][e["enemy"]] = n
            killed[r][e["enemy"]] = n - lost
            if lost:
                left[r][e["enemy"]] = lost
                through[e["enemy"]] = through.get(e["enemy"], 0) + lost
            total += n - lost
    weights = [random.random() for _ in DEFENDERS]
    s = sum(weights)
    kills = {k: int(total * wt / s) for k, wt in zip(DEFENDERS, weights)}
    kills = {k: v for k, v in kills.items() if v}
    damage = {k: int(v * random.randint(25, 60)) for k, v in kills.items()}
    hp_left = 500 - sum(through.values()) * random.randint(8, 20)
    return {"map": "abbey", "night": night, "attempt": attempt, "outcome": outcome, "written": now(), "seconds": seconds,
            "designSaved": d.get("saved"), "fake": True, "baseHp": {"start": 500, "left": max(0, hp_left)},
            "heroDeaths": random.choice([0, 0, 1]), "wallsLost": {"palisade": random.randint(0, 4)}, "buildingsLost": {},
            "spawned": spawned, "killed": killed, "left": left, "reachedFire": through, "killsBy": kills,
            "damageBy": damage, "damageTotal": sum(damage.values()), "damageTakenFire": max(0, 500 - max(0, hp_left)),
            "damageTakenWalls": random.randint(0, 900),
            "ammoSpent": {"wood": random.randint(5, 30), "stone_arrow": random.randint(0, 10)}}


def main():
    global LIVE
    ap = argparse.ArgumentParser()
    ap.add_argument("--live", default=str(LIVE))
    ap.add_argument("--night", type=int, default=2)
    ap.add_argument("--no-retry", action="store_true")
    ap.add_argument("--fast", action="store_true")
    ap.add_argument("--seconds", type=float, default=0)
    a = ap.parse_args()
    LIVE = pathlib.Path(a.live)
    lengths = {"day": 4, "dusk": 2, "night": 8} if a.fast else {"day": 20, "dusk": 5, "night": 30}
    night, attempt, phase, t0, last_cmd, seen = a.night, 1, "dusk", time.time(), None, set()
    reached = {a.night}   # nights whose dusk this fake run has passed: what goto_night can go back to
    results = (json.loads((LIVE / "results.json").read_text()) if (LIVE / "results.json").exists() else {"version": 1, "attempts": []})
    start = time.time()
    print(now(), "fake game started on night", night, flush=True)
    try:
        while not a.seconds or time.time() - start < a.seconds:
            cmd_path = LIVE / "command.json"
            if cmd_path.exists():
                try:
                    cmd = json.loads(cmd_path.read_text())
                except ValueError:
                    cmd = {}
                cmd_path.unlink()
                if cmd.get("id") and cmd["id"] not in seen:
                    seen.add(cmd["id"])
                    if cmd.get("do") == "goto_night" and cmd.get("night") not in reached:
                        last_cmd = {"id": cmd["id"], "result": "refused", "why": "night %s was not reached in this run" % cmd.get("night")}
                    elif a.no_retry:
                        last_cmd = {"id": cmd["id"], "result": "refused", "why": "the game cannot retry yet"}
                    else:
                        if phase == "night":
                            results["attempts"].append(result(night, attempt, "retried", round(time.time() - t0, 1)))
                            write("results.json", results)
                        night, attempt, phase, t0 = cmd["night"], attempt + 1, "dusk", time.time()
                        last_cmd = {"id": cmd["id"], "result": "done", "why": "back to the start of night %d" % night}
                    print(now(), "command", cmd.get("do"), cmd.get("night"), last_cmd["result"], flush=True)
            if time.time() - t0 > lengths[phase]:
                if phase == "night":
                    outcome = random.choice(["held", "held", "lost"])
                    results["attempts"].append(result(night, attempt, outcome, lengths["night"]))
                    write("results.json", results)
                    print(now(), "night", night, "attempt", attempt, outcome, flush=True)
                    phase, night, attempt = "day", night + 1, 1
                else:
                    phase = "dusk" if phase == "day" else "night"
                reached.add(night)
                t0 = time.time()
            left = lengths[phase] - (time.time() - t0)
            write("status.json", {"version": 1, "written": now(), "fake": True, "map": "abbey", "night": night, "phase": phase,
                                  "attempt": attempt, "canRetry": not a.no_retry, "tick": int((time.time() - start) * 20),
                                  "secondsLeft": round(left, 1), "fire": {"hp": 500, "max": 500},
                                  "enemiesAlive": random.randint(5, 40) if phase == "night" else 0,
                                  "designSaved": design().get("saved"), "lastCommand": last_cmd,
                                  "restorable": None if a.no_retry else {"run": "fake", "nights": sorted(reached), "why": {}}})
            time.sleep(1)
    except KeyboardInterrupt:
        pass
    (LIVE / "status.json").unlink(missing_ok=True)
    print(now(), "fake game stopped", flush=True)


if __name__ == "__main__":
    main()
