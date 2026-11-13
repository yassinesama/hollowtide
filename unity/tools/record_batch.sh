#!/usr/bin/env bash
# The replay viewer's batch (13 Nov, design): bot games played in the app on its own engine, each written to replays/<id>/.
# WORKERS copies of the app record side by side (default 2, design 13 Nov: one game is ~100 to 250 s on the app's Mono),
# each taking the next game from the list. Then pick_replays.py keeps about 20 for the menu.
# Usage: unity/tools/with-lock.sh bash unity/tools/record_batch.sh "<personalities>" "<maps>" <first seed> <last seed>
#   e.g. "yassine optimiser turtle" "maps/valley maps/mountain-hold" 1 10
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
personalities="${1:?personalities}"; maps="${2:?maps}"; first="${3:?first seed}"; last="${4:?last seed}"
# BATCH_PREFIX names the games apart (il2cpp-) so another engine's batch never overwrites these; BOTRUN_APP picks the app.
WORKERS="${WORKERS:-2}"   # two side by side (design 13 Nov: the Mac crashed once with two full copies; these are lighter)
if ! bash "$ROOT/tools/one-game.sh"; then echo "batch held (a game is open)"; exit 2; fi
list="$(mktemp)"; results="$(mktemp)"
for map in $maps; do for p in $personalities; do for seed in $(seq "$first" "$last"); do echo "$p $seed $map ${BATCH_PREFIX:-}$p-$(basename "$map")-$seed"; done; done; done > "$list"
total="$(wc -l < "$list" | tr -d ' ')"
echo "batch: $total games, $WORKERS side by side"
start=$SECONDS
# xargs runs WORKERS at a time, each line one game.
BOTRUN_BATCH=1 xargs -P "$WORKERS" -L 1 bash -c 'bash "$0/unity/tools/botrun.sh" "$1" "$2" "$3" "$4" | grep -E "^botrun: ($4|no result|the game did not start|stopped)"' "$ROOT" < "$list" | tee "$results"
ok="$(grep -c "^botrun: .* at tick" "$results")"
echo "batch: $ok of $total recorded, $((SECONDS - start)) s"
rm -f "$list" "$results"
# A comparison batch (BATCH_PREFIX set) leaves the menu as it is.
[ -z "${BATCH_PREFIX:-}" ] && python3 -I "$ROOT/unity/tools/pick_replays.py"
