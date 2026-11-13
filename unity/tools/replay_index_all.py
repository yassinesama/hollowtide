"""Every recorded bot game (menu and pool) in one file, for comparing with headless runs of the same seeds (13 Nov).

For each game: personality, map, seed, ring, the night it reached, the last tick, the end hash, the sim and content commits,
the exact sim options the app used, and the state hash every 600 ticks from its botrun log. Writes
replays-all.json beside the replays folder and prints its path.
Usage: python3 -I unity/tools/replay_index_all.py
"""
import json
import os
import re

DATA = os.path.expanduser("~/Library/Application Support/hollowtide/Hollowtide")
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LOGS = os.path.join(ROOT, "unity/Logs/botrun")
OPTIONS = ("Sim.Create(mapData, content, seed, SimOptions { MaxRing = 3, Profile = \"desktop\", Tutorial = false, GuidedId = null, "
           "CrowdSpacingScale = 1, ExtraNights = max(0, 12 - GameContent.Build(content, 3, \"desktop\").Calendar.TotalNights) }); "
           "bot = new Bot(sim, personality: Personality.Named(name).Scaled(), jitterSeed: seed); each tick bot.Step() then sim.Tick()")

games = []
for folder in ("replays", "replays-pool"):
    base = os.path.join(DATA, folder)
    if not os.path.isdir(base):
        continue
    for name in sorted(os.listdir(base)):
        try:
            meta = json.load(open(os.path.join(base, name, "meta.json")))
            marks = json.load(open(os.path.join(base, name, "marks.json")))
        except (OSError, ValueError):
            continue
        hashes = {}
        log = os.path.join(LOGS, name + ".log")
        if os.path.exists(log):
            for line in open(log, errors="replace"):
                m = re.search(r"botrun hash: tick (\d+) ([0-9a-f]{16})", line)
                if m:
                    hashes[int(m.group(1))] = m.group(2)
        games.append({
            "id": meta["id"], "folder": folder, "personality": meta["personality"], "map": meta["map"], "seed": meta["seed"],
            "ring": meta["ring"], "nights": sum(1 for m in marks if m["kind"] == "night"), "outcome": meta["outcome"],
            "end_tick": meta["ticks"], "end_hash": meta.get("hash"), "sim": meta["simCommit"], "content": meta["contentCommit"],
            "log": os.path.join(base, name, "log.txt"), "hash_every_600": hashes,
        })
out = os.path.join(DATA, "replays-all.json")
json.dump({"options": OPTIONS, "games": games}, open(out, "w"), indent=1)
print(f"{len(games)} games -> {out}")
