#!/bin/bash
# The proof that training repeats: two runs from fresh weights with the same recipe (content, code, stage, population, seeds) must end
# with the same weights, bit for bit. Usage: bash tools/concept-learner/same-twice.sh [rounds]
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
n="${1:-3}"
for i in a b; do
  rm -f "$here/out/state-twice-$i.json"
  make -C "$root" concept-learner-chunk ARGS="train --generations $n --pop 48 --seeds 3 --nights 1 --state state-twice-$i --dump yes" 2>&1 | grep -E "generation|failed|rror" | tail -1
done
if cmp -s "$here/out/state-twice-a.json" "$here/out/state-twice-b.json"; then echo "SAME: $n rounds from fresh weights twice give the same weights, bit for bit"; else echo "DIFFERENT: the two runs do not give the same weights"; fi
