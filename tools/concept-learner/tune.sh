#!/bin/bash
# Tries numbers of a building row on a copy of the content (never the real one): for each tweak, a side copy of the kept weights is
# trained a chunk on night 1, then the four test games are played as a look. One line per tweak in out/tune.txt.
# Usage: bash tools/concept-learner/tune.sh "<tweak>" ["<tweak>" ...]   a tweak: lumber_camp.secondsPerItem=2  (or "none" for today's content)
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
i=${START:-0}
for t in "$@"; do
  i=$((i + 1)); cp "$here/out/state.json" "$here/out/state-tune-$i.json"
  extra=""; [ "$t" != "none" ] && extra="--tweak $t"
  case "$t" in cap=*) extra="--camp-cap ${t#cap=}";; esac   # "cap=3": at most 3 camps (a trial of a cap by the fire's level)
  make -C "$root" concept-learner-chunk ARGS="train --minutes ${MINUTES:-4} --pop 48 --seeds 3 --nights 1 --state state-tune-$i $extra" > /dev/null 2>&1
  echo "== $t" | tee -a "$here/out/tune.txt"
  make -C "$root" concept-learner-chunk ARGS="eval --nights 1 --record no --state state-tune-$i $extra" 2>&1 | grep -E "falls on|seed 1:|night 1: fight" | cut -c1-1200 | tee -a "$here/out/tune.txt"
done
