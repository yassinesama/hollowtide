"""Wave search (19 Nov, Yassine via design: "a wave is a composed attack, not a count"). For one of his saved bases at dusk, headless with
nobody at the controls, find the SMALLEST attack of each shape that breaks it: the fire is hurt, or at least BREAK_TOWERS of his towers are
wrecked. The shipped wave is then set a little under it (about 80%), since the hero coming in to help is what the player adds.

A shape is an ordered list of groups: (enemy, share, delay seconds after the wave starts[, extra]). extra is a dict of row fields such as
{"follows": "shield_husk"} (sim rules 52: keep inside that kind's dome), or for a boss {"hpScale": 1.5}. The search scales every share by
one number and bisects on it (a boss count too, never below 1). Cost of an attack = the summed hit points of its monsters.
The night is played with the headless tool's try-night (sim SetNightWave on the loaded state); a save from an older content is loaded
with the content it was saved on (docs/playtest/replays/<run>-content, sim e88d8fc8).

Usage: python3 -I wave_search.py <state file> [shape names, comma separated]   (env TOOL: the headless binary, CONTENT: content folder)
Prints one line per shape: the smallest breaking size, its cost and what broke, then the cheapest shape."""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
CONTENT = os.environ.get("CONTENT", HERE)
TOOL = os.environ.get("TOOL", "")
BREAK_TOWERS = 0.3          # a share of his towers wrecked counts as broken, as does any hurt to the fire
LOW, HIGH, STEPS = 0.25, 16.0, 6
DOME = {"follows": "shield_husk"}

SHAPES = {
    "runner swarm": [("runner", 100, 0)],
    "runners and bats": [("runner", 90, 0), ("bat", 10, 0)],
    "runners then archers": [("runner", 80, 0), ("bone_archer", 20, 20)],
    "hound pack in a crowd": [("runner", 80, 0), ("bone_archer", 10, 10), ("bone_hound", 3, 5, {"hpScale": 0.3})],
    "dome over archers": [("shield_husk", 4, 0), ("bone_archer", 24, 5, DOME)],
    "runners first then dome and archers": [("runner", 60, 0), ("shield_husk", 3, 15), ("bone_archer", 18, 20, DOME)],
    "ox behind runners": [("runner", 100, 0), ("bone_archer", 10, 10), ("rift_ox", 1, 20, {"hpScale": 1.5})],
    "fire elementals in a crowd": [("runner", 60, 0), ("fire_elemental", 10, 10)],
    "dome over husks": [("shield_husk", 3, 0), ("husk", 6, 5, DOME), ("runner", 40, 0)],
    "drake over a crowd": [("runner", 100, 0), ("bone_archer", 10, 10), ("ember_drake", 1, 20, {"hpScale": 1.5})],
    "catapults behind a crowd": [("runner", 80, 0), ("shield_husk", 2, 10), ("skeleton_catapult", 3, 15)],
    "rams under domes": [("runner", 60, 0), ("shield_husk", 3, 10), ("ram_carrier", 3, 15, DOME), ("bone_archer", 12, 15, DOME)],
    # 19 Nov (Yassine via design): the order of first appearances, up to two new kinds a night, each threat arriving as the thing it beats
    # becomes his main defence (fire for wood, the ox for a wall line, rams for stone, catapults for towers). No fire or ice elementals.
    "archers with hounds": [("runner", 70, 0), ("bone_archer", 20, 15), ("bone_hound", 2, 10, {"hpScale": 0.3})],
    "exploders behind runners": [("runner", 80, 0), ("exploder", 12, 15)],
    "drake over domes and archers": [("runner", 50, 0), ("shield_husk", 3, 10), ("bone_archer", 18, 15, DOME), ("ember_drake", 1, 20, {"hpScale": 1.0})],
    "rams and catapults": [("runner", 60, 0), ("shield_husk", 3, 10), ("ram_carrier", 3, 15, DOME), ("skeleton_catapult", 3, 15)],
    "bone dragon over a crowd": [("runner", 100, 0), ("bone_archer", 10, 10), ("bone_dragon", 1, 20, {"hpScale": 0.5})],
    "kites and the rift mother": [("runner", 80, 0), ("bat", 10, 0), ("carrion_kite", 10, 10), ("rift_mother", 1, 15, {"hpScale": 1.0})],
    "necromancer behind a crowd": [("runner", 100, 0), ("bone_archer", 10, 10), ("necromancer", 1, 20, {"hpScale": 0.2})],
    "colossus under domes": [("runner", 100, 0), ("bone_archer", 10, 10), ("shield_husk", 3, 10), ("skull_colossus", 1, 20, {"hpScale": 0.8})],
}


def enemies():
    with open(os.path.join(CONTENT, "enemies.json")) as f:
        return json.load(f)


def wave(shape, k, hp):
    rows, bosses = [], []
    for g in shape:
        e, share, delay = g[:3]
        extra = g[3] if len(g) > 3 else {}
        c = max(1, round(share * k))
        if hp[e].get("boss"):
            bosses += [{"enemy": e, "rift": "rift_b", "hpScale": extra.get("hpScale", 1.0)}] * c
            continue
        row = {"enemy": e, "count": c, "groups": min(c, 2), "secondsApart": 10, "delaySeconds": delay}
        row.update(extra)
        rows.append(row)
    w = {"night": 0, "byRift": {"rift_a": [], "rift_b": rows}}
    if bosses:
        w["bosses"] = bosses
    return w


def cost(w, hp):
    return int(sum(r["count"] * hp[r["enemy"]]["hp"] for r in w["byRift"]["rift_b"]) + sum(hp[b["enemy"]]["hp"] * b["hpScale"] for b in w.get("bosses", [])))


def describe(w):
    return ", ".join(f"{r['enemy']} {r['count']}" for r in w["byRift"]["rift_b"]) + "".join(f", {b['enemy']} x{b['hpScale']}" for b in w.get("bosses", []))


def play(state, w, tag):
    folder = os.path.join(HERE, "..", "unity", "build", "wave_search")
    os.makedirs(folder, exist_ok=True)
    wf = os.path.join(folder, tag + ".json")
    json.dump(w, open(wf, "w"))
    out = subprocess.run([TOOL, "try-night", state, wf, "--content", CONTENT], capture_output=True, text=True,
                         env={"DOTNET_ROOT": os.path.expanduser("~/.dotnet"), "PATH": "/usr/bin:/bin"}).stdout
    res = next((l for l in out.splitlines() if l.startswith("result")), "")
    if not res:
        return None, out[-300:]
    fire = res.split("fire lowest ")[1].split(" of ")
    low, full = float(fire[0]), float(fire[1].split(",")[0])
    t = res.split("towers ")[1].split(";")[0].split(" then ")
    before, after = int(t[0]), int(t[1])
    broke = low < full or res.startswith("result: FIRE OUT") or (before and (before - after) / before >= BREAK_TOWERS)
    why = f"fire {low:.0f} of {full:.0f}, towers {before} then {after}, walls {res.split('walls lost ')[1].split(';')[0]}"
    return broke, why


def search(state, shape, hp):
    lo, hi = LOW, HIGH
    broke, why = play(state, wave(shape, hi, hp), "probe")
    if broke is None:
        return None, why, None
    if not broke:
        return None, f"holds even at x{hi}: {why}", None
    best = (hi, why)
    for _ in range(STEPS):
        mid = (lo + hi) / 2
        broke, why = play(state, wave(shape, mid, hp), "probe")
        if broke:
            hi, best = mid, (mid, why)
        else:
            lo = mid
    w = wave(shape, best[0], hp)
    return w, best[1], cost(w, hp)


def main():
    state = sys.argv[1]
    names = sys.argv[2].split(",") if len(sys.argv) > 2 else list(SHAPES)
    hp = enemies()
    results = []
    for n in names:
        w, why, c = search(state, SHAPES[n], hp)
        if w is None:
            print(f"{n}: {why}", flush=True)
            continue
        ship = wave(SHAPES[n], 0.8 * (cost(w, hp) / max(1, cost(wave(SHAPES[n], 1, hp), hp))), hp)
        print(f"{n}: breaks at {describe(w)}; cost {c} hp; {why}; ship at 80%: {describe(ship)}", flush=True)
        results.append((c, n, describe(w)))
    if results:
        c, n, rows = min(results)
        print(f"cheapest: {n} ({rows}), {c} hp")


if __name__ == "__main__":
    main()
