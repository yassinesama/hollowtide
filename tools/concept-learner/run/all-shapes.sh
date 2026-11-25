#!/bin/bash
# the comparison while the scripts are being fixed (design, 24 Nov 21:10): no ranking with fewer than 4 tries a shape, so TRIES FIRST:
# 1. none, 12, 24,12, reduced: tries 1 to 4, each to 10 rounds (interleaved by try)   2. 48 and 24,24,24: tries 1 to 4 to 10 rounds
# 3. all six, four tries, to 20 rounds. No run past 20 rounds on these scripts.
cd "$(dirname "$0")/.." || exit 1
while pgrep -f "tools/concept-learner/chunk.sh train .*proof-shape-" >/dev/null; do sleep 5; done
ALLS="none 12 24,12 reduced 48 24,24,24"; P=$(cat out/shapes-n12-pin)
run() { [ -f out/stop-shapes ] && exit 0; PIN=$P ALL="$ALLS" MAX="$3" DRAWS="$2" SHAPES="$1" bash shapes.sh 12 4 >> out/shapes.log 2>&1; }
run "none 12 24,12 reduced" 4 10
run "48 24,24,24" 4 10
run "$ALLS" 4 20
