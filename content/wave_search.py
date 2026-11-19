"""Wave search (19 Nov, Yassine via design: "a wave is a composed attack, not a count"). For one of his saved bases at dusk, headless with
nobody at the controls, find the SMALLEST attack of each shape that breaks it: the fire is hurt, or at least BREAK_TOWERS of his towers are
wrecked. The shipped wave is then set a little under the cheapest one, since the hero coming in to help is what the player adds.

A shape is an ordered list of groups: (enemy, share, delay seconds after the night starts). The search scales every share by one number
and bisects on it. Cost of an attack = the summed hit points of its monsters, so a shape is compared with another by what it spends.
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

# Shapes: groups of (enemy, share at size 1, delay in seconds). Delay is how long after the night starts the group comes; the sim's wave rows
# do not order groups yet, so a delay is read as that row's secondsApart until the format carries a real one (asked of sim).
SHAPES = {
    "runner swarm": [("runner", 100, 0)],
    "runners then archers": [("runner", 80, 0), ("bone_archer", 20, 20)],
    "dome over archers": [("shield_husk", 4, 0), ("bone_archer", 24, 0)],
    "runners first then dome and archers": [("runner", 60, 0), ("shield_husk", 3, 15), ("bone_archer", 18, 15)],
    "fire elementals in a crowd": [("runner", 60, 0), ("fire_elemental", 10, 10)],
    "dome over husks": [("shield_husk", 3, 0), ("husk", 6, 0), ("runner", 40, 0)],
}


def enemies():
    with open(os.path.join(CONTENT, "enemies.json")) as f:
        return json.load(f)


def wave(shape, k):
    rows = []
    for e, share, delay in shape:
        c = max(1, round(share * k))
        rows.append({"enemy": e, "count": c, "groups": min(c, 2), "secondsApart": max(1, delay)})
    return {"night": 0, "byRift": {"rift_a": [], "rift_b": rows}}


def cost(w, hp):
    return sum(r["count"] * hp[r["enemy"]]["hp"] for r in w["byRift"]["rift_b"])


def play(state, w, tag):
    os.makedirs(os.path.join(HERE, "..", "unity", "build", "wave_search"), exist_ok=True)
    wf = os.path.join(HERE, "..", "unity", "build", "wave_search", tag + ".json")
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


def search(state, name, shape, hp):
    lo, hi = LOW, HIGH
    broke, why = play(state, wave(shape, hi), "probe")
    if broke is None:
        return None, why, None
    if not broke:
        return None, f"holds even at x{hi}: {why}", None
    best = (hi, why)
    for _ in range(STEPS):
        mid = (lo + hi) / 2
        broke, why = play(state, wave(shape, mid), "probe")
        if broke:
            hi, best = mid, (mid, why)
        else:
            lo = mid
    w = wave(shape, best[0])
    return w, best[1], cost(w, hp)


def main():
    state = sys.argv[1]
    names = sys.argv[2].split(",") if len(sys.argv) > 2 else list(SHAPES)
    hp = enemies()
    results = []
    for n in names:
        w, why, c = search(state, n, SHAPES[n], hp)
        if w is None:
            print(f"{n}: {why}", flush=True)
            continue
        rows = ", ".join(f"{r['enemy']} {r['count']}" for r in w["byRift"]["rift_b"])
        print(f"{n}: breaks at {rows}; cost {c} hp; {why}", flush=True)
        results.append((c, n, rows))
    if results:
        c, n, rows = min(results)
        print(f"cheapest: {n} ({rows}), {c} hp")


if __name__ == "__main__":
    main()
