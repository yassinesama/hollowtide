#!/usr/bin/env bash
# The replay viewer's batch (13 Nov, design): bot games played in the app on its own engine, each written to replays/<id>/,
# one after another (never two games at once). Then pick_replays.py keeps about 20 for the menu.
# Usage: unity/tools/with-lock.sh bash unity/tools/record_batch.sh "<personalities>" "<maps>" <first seed> <last seed>
#   e.g. "yassine optimiser turtle" "maps/valley maps/mountain-hold" 1 20
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
personalities="${1:?personalities}"; maps="${2:?maps}"; first="${3:?first seed}"; last="${4:?last seed}"
done_n=0; failed=0; start=$SECONDS
for map in $maps; do
  for p in $personalities; do
    for seed in $(seq "$first" "$last"); do
      id="$p-$(basename "$map")-$seed"
      if bash "$ROOT/unity/tools/botrun.sh" "$p" "$seed" "$map" "$id" | grep "^botrun: $id"; then done_n=$((done_n + 1)); else failed=$((failed + 1)); echo "batch: $id failed"; fi
    done
  done
done
echo "batch: $done_n games recorded, $failed failed, $((SECONDS - start)) s"
python3 -I "$ROOT/unity/tools/pick_replays.py"
