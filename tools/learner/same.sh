#!/bin/bash
# Proof that games played side by side give the same result as one at a time (no state shared between games in one program): the best
# policy plays the same seeds with 1 thread and with 6, and every game's line (night it falls on, kills, the fire's lowest per night)
# must match. Prints the games per minute of each. Usage: bash tools/learner/same.sh [seeds, default 1-12]
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
seeds="${1:-1-12}"
for t in 1 6; do
  make -C "$repo" learner-chunk ARGS="eval --seeds $seeds --threads $t" 2>&1 | grep -E '^seed|games, nights' > "$here/out/same-$t.txt"
  echo "threads $t: $(grep -c '^seed' "$here/out/same-$t.txt") games in $(grep -oE '[0-9]+ s$' "$here/out/same-$t.txt")"
done
strip() { grep '^seed' "$1" | sed -E 's/; [0-9.]+ s, thinking [0-9.]+ s//'; }
if diff <(strip "$here/out/same-1.txt") <(strip "$here/out/same-6.txt"); then echo "same: every game matches"; else echo "DIFFERENT: see the lines above"; fi
