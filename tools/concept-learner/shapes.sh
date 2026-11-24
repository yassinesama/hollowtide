#!/bin/bash
# The shapes comparison (his words of 24 Nov: sizes and numbers of hidden layers, each trained to saturation "whatever the number of
# games it take"; design added "reduced inputs"). The lighter plan, design's word of 24 Nov 08:30 after the measured pace:
#   two draws a shape; first every shape plays 20 rounds (two blocks of 10, a test point after each); then decide.py drops any shape
#   whose two draws are both below the best shape by more than its own gap and at least 2 percent; the shapes kept go on, one block of
#   10 rounds after another, until saturation.py says the shape is done. One run at a time: every chunk takes the build lock.
# Usage: bash tools/concept-learner/shapes.sh <night> <stage> [weights file to start every draw from; none: fresh weights]
#   The start file (design, 24 Nov): the night 8 brain with a fresh hidden layer, made once:
#     cp guard/brain-night8-passed.json out/shapes-start.json; bash pinned.sh <pin> fresh-hidden --state shapes-start --stage <stage> --camp-cap 0 --hidden 12
#   SHAPES="none 12 24,12 reduced" (others: 24 48 48,24 24,24,24); "reduced" is 12 hidden units with masks-reduced.json.
#   TEST: the test seeds of every point (default: the file out/wide-seeds, else 1-8). MAX=400 rounds at most. PIN: the commit every
#   run plays (default: HEAD now; give the same one to go on after a stop). DRAWS=2.
#   It RESUMES: a draw whose curve and weights exist goes on from the round its curve reached (so a stop loses at most one block).
#   out/stop-shapes ends it after the running block. GO_ON=yes: after the decision go on to saturation (default: stop and send the table).
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
night="${1:?the night every shape is trained to}"; stage="${2:?the stage}"; from="${3:-}"
shapes="${SHAPES:-none 12 24,12 reduced}"; max="${MAX:-400}"; draws="${DRAWS:-2}"
test="${TEST:-$(cat "$here/out/wide-seeds" 2>/dev/null || echo 1-8)}"
pin="$(git -C "$root" rev-parse "${PIN:-HEAD}")"   # one commit for the whole comparison: every shape and draw plays the same code and content
say() { echo "$(date +%H:%M:%S) shapes: $*"; }
say "night $night, stage $stage, commit $(git -C "$root" rev-parse --short "$pin"), test seeds $test, shapes: $shapes, $draws draws each"
tag() { echo "$1" | tr ',' '-'; }
# rounds a draw has behind it: the last point of its curve less the first (0 when there is no curve or no weights yet)
done_rounds() { [ -f "$here/proofs/$1.json" ] && [ -f "$here/out/proof-$2.json" ] && python3 -c "import json; p=sorted(x['round'] for x in json.load(open('$here/proofs/$1.json'))['points']); print(p[-1]-p[0])" 2>/dev/null || echo 0; }
# one block of 10 rounds and its point for one draw of one shape
block() {
  local shape="$1" draw="$2" t; t="$(tag "$shape")"
  local hidden="$shape" masks="" name="shape-$t-d$draw" file="shape-n$night-$t-draw$draw" keep=yes skip=yes start
  [ "$shape" = none ] && hidden=0
  [ "$shape" = reduced ] && { hidden=12; masks="masks-reduced.json"; }
  start="$here/out/proof-$name.json"
  if [ "$(done_rounds "$file" "$name")" -eq 0 ]; then keep=no; skip=no; start="$from"; else cp "$start" "$here/out/$name-carry.json"; start="$here/out/$name-carry.json"; fi
  FROM="$start" FILE="$file" STAGE="$stage" HIDDEN="$hidden" MASKS="$masks" DRAW="$draw" SEEDS="$test" POINTS=10 KEEP="$keep" SKIP_START="$skip" COMMIT="$pin" FULL=yes \
    bash "$here/proof.sh" "$name" "$night" 10 2>&1 | grep --line-buffered -E "proof point|rror|xception|did not build|could not"
}
# every draw of a shape up to a number of rounds
upto() {
  local shape="$1" want="$2" t d; t="$(tag "$shape")"
  for d in $(seq 0 $((draws - 1))); do
    while [ "$(done_rounds "shape-n$night-$t-draw$d" "shape-$t-d$d")" -lt "$want" ] && [ ! -f "$here/out/stop-shapes" ]; do block "$shape" "$d"; done
  done
}
# 1. every shape to 20 rounds
for shape in $shapes; do upto "$shape" 20; say "$shape has $(done_rounds "shape-n$night-$(tag "$shape")-draw0" "shape-$(tag "$shape")-d0") and $(done_rounds "shape-n$night-$(tag "$shape")-draw1" "shape-$(tag "$shape")-d1") rounds"; done
[ -f "$here/out/stop-shapes" ] && { say "stopped (out/stop-shapes)"; exit 0; }
# 2. the decision at 20 rounds
python3 "$here/decide.py" 20 "$night" $(for s in $shapes; do tag "$s"; done) | while read -r l; do say "$l"; done
kept="$(python3 "$here/decide.py" 20 "$night" $(for s in $shapes; do tag "$s"; done) | sed -n 's/^keep: //p')"
# design, 24 Nov: after the decision the table goes to him and nothing more plays until he says (GO_ON=yes to run on to saturation)
[ "${GO_ON:-no}" = yes ] || { say "decision made, kept: $kept; stopped before saturation (design's rule): send him the table"; exit 0; }
# 3. the shapes kept, to saturation
for shape in $shapes; do
  t="$(tag "$shape")"; echo " $kept " | grep -q " $t " || continue
  round=20
  while [ "$round" -lt "$max" ] && [ ! -f "$here/out/stop-shapes" ]; do
    if python3 "$here/saturation.py" $(for d in $(seq 0 $((draws - 1))); do echo "$here/proofs/shape-n$night-$t-draw$d.json"; done) > "$here/out/saturation-$t.txt"; then say "$shape at round $round: saturated ($(tr '\n' ';' < "$here/out/saturation-$t.txt"))"; break; fi
    round=$((round + 10)); upto "$shape" "$round"; say "$shape at round $round: not yet"
  done
done
say "ended"
