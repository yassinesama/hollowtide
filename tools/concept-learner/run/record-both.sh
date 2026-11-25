#!/bin/bash
# both records again, each from an emptied folder (24 Nov: the records held key states of each other's game), on the commit given
cd "$(dirname "$0")/.." || exit 1
C="$(git -C ../.. rev-parse "${1:?commit}")" || exit 1
COMMIT=$C bash pinned.sh recboth learn-test > out/recboth.log 2>&1
bad=$(grep -c '^FAILS\|^fails\|^build failed\|^the pinned commit did not build' out/recboth.log)
echo "pin $(cat out/proof-src/recboth/PINNED) stamps $(cat out/proof-src/recboth/STAMPS): learn-test passes $(grep -c '^passes' out/recboth.log), fails $bad"
if [ "$bad" -ne 0 ] || [ "$(grep -c '^passes' out/recboth.log)" -eq 0 ]; then grep "error CS" out/build-proof.log | sort -u | head -5; echo "NOT GOOD: nothing recorded"; exit 1; fi
cp guard/brain-night8-passed.json out/recon-iterative.json
bash pinned.sh recboth films --films no --seeds 1 --nights 20 --hero fight --name "Iterative_12_91_rounds:_full_game" --state recon-iterative --stage 4 --camp-cap 0 --hidden 12 > out/recon-iterative.log 2>&1
grep -hE "^records:|NOT written|xception" out/recon-iterative.log | cut -c1-330
python3 brains.py load none 0 10 out/proof-shape-none-d0.json out/recon-blank-none.json
bash pinned.sh recboth films --films no --seeds 1 --nights 20 --hero fight --name "Blank_none,_10_rounds,_try_1:_full_game" --state recon-blank-none --stage 4 --camp-cap 0 --hidden 0 > out/recon-blank-none.log 2>&1
grep -hE "^records:|NOT written|xception" out/recon-blank-none.log | cut -c1-330
find out/proof-src/recboth -type l -delete; find out/proof-src/recboth -delete
python3 - <<'PY'
import json, os
base = os.path.expanduser("~/Library/Application Support/hollowtide/Hollowtide/records"); p = base + "/index.json"; d = json.load(open(p))
# the iterative record is written under a name the shell takes; its row is shown with the parentheses. A row of the same id written before is replaced by the new one.
new = [r for r in d if r["personality"] == "Iterative 12 91 rounds: full game"]
if new:
    d = [r for r in d if not (r["personality"] == "Iterative 12 (91 rounds): full game")]
    for r in new: r["personality"] = "Iterative 12 (91 rounds): full game"
assert len({r["id"] for r in d}) == len(d), "two rows with one id"
open(p, "w").write("[\n" + ",\n".join(json.dumps(r, separators=(",", ":"), ensure_ascii=False) for r in d) + "\n]\n")
for r in d:
    if r["personality"] in ("Iterative 12 (91 rounds): full game", "Blank none, 10 rounds, try 1: full game"):
        q = os.path.join(base, r["file"]); keys = sorted(int(k.split(".")[0]) for k in os.listdir(q + "/keys")); marks = json.load(open(q + "/marks.json"))
        size = sum(os.path.getsize(os.path.join(a, x)) for a, _, fs in os.walk(q) for x in fs)
        print(r["personality"], "|", r["id"], "| last night", r["last_night"], "| end tick", r["end_tick"], "hash", r["hash"], "sim", r["sim"], "content", r["content"], "| bytes", r["bytes"], "on disk", size)
        print("   keys:", len(keys), "last", keys[-1], "| keys after the end tick:", sum(1 for k in keys if k > r["end_tick"]), "| marks:", len(marks), "| log head:", open(q + "/log.txt").readline().strip()[:110])
print(len(d), "record rows")
PY
