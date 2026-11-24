#!/bin/bash
# The shapes comparison (his words of 24 Nov: sizes and numbers of hidden layers, each trained to saturation "whatever the number of
# games it take"; design added "reduced inputs"). Three draws of each shape with the same recipe and test seeds, in blocks of 10
# rounds, a test point after each block, until saturation.py says the shape is done. One run at a time: every chunk takes the build
# lock like any other, and the three draws of a shape take turns block by block so the noise between them can be measured.
# Usage: bash tools/concept-learner/shapes.sh <night> <stage> [weights file to start every draw from; none: fresh weights]
#   The start file for the first pass (design, 24 Nov): the night 8 brain with a fresh hidden layer, made once:
#     cp out/nights1-8-passed.json out/shapes-start.json; bash pinned.sh <pin> fresh-hidden --state shapes-start --stage <stage> --camp-cap 0 --hidden 12
#   then: bash shapes.sh 8 <stage> out/shapes-start.json. The two best shapes run again from fresh weights (no start file) to confirm.
#   SHAPES="none 12 24 48 24,12 48,24 24,24,24 reduced" (default: all eight); "reduced" is 12 hidden units with masks-reduced.json.
#   TEST="1,3,4,8,9,14,15,17" the test seeds of every point (default: the file out/wide-seeds, else 1-8). MAX=400 rounds at most.
#   out/stop-shapes ends it after the running block. Nothing here starts by itself: design gives the word after night 8.
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
night="${1:?the night every shape is trained to}"; stage="${2:?the stage}"; from="${3:-}"
shapes="${SHAPES:-none 12 24 48 24,12 48,24 24,24,24 reduced}"; max="${MAX:-400}"
test="${TEST:-$(cat "$here/out/wide-seeds" 2>/dev/null || echo 1-8)}"
pin="$(git -C "$root" rev-parse HEAD)"   # one commit for the whole comparison: every shape and draw plays the same code and content
echo "$(date +%H:%M:%S) shapes: night $night, stage $stage, commit $(git -C "$root" rev-parse --short "$pin"), test seeds $test, shapes: $shapes"
for shape in $shapes; do
  hidden="$shape"; masks=""; tag="$(echo "$shape" | tr ',' '-')"
  [ "$shape" = none ] && hidden=0
  [ "$shape" = reduced ] && { hidden=12; masks="masks-reduced.json"; }
  round=0; done_shape=no
  while [ "$done_shape" = no ] && [ "$round" -lt "$max" ] && [ ! -f "$here/out/stop-shapes" ]; do
    for draw in 0 1 2; do
      name="shape-$tag-d$draw"; file="shape-n$night-$tag-draw$draw"; keep=yes; skip=yes; start="$here/out/proof-$name.json"
      if [ "$round" -eq 0 ]; then keep=no; skip=no; start="$from"; else cp "$start" "$here/out/$name-carry.json"; start="$here/out/$name-carry.json"; fi
      FROM="$start" FILE="$file" STAGE="$stage" HIDDEN="$hidden" MASKS="$masks" DRAW="$draw" SEEDS="$test" POINTS=10 KEEP="$keep" SKIP_START="$skip" COMMIT="$pin" FULL=yes \
        bash "$here/proof.sh" "$name" "$night" 10 2>&1 | grep -E "proof point|rror|xception|did not build|could not"
    done
    round=$((round + 10))
    if python3 "$here/saturation.py" "$here/proofs/shape-n$night-$tag-draw0.json" "$here/proofs/shape-n$night-$tag-draw1.json" "$here/proofs/shape-n$night-$tag-draw2.json"; then done_shape=yes; fi
    echo "$(date +%H:%M:%S) shapes: $shape at round $round: $([ "$done_shape" = yes ] && echo saturated || echo "not yet")"
  done
  # films of the shape's best draw are recorded by hand after reading the three curves (a film never waits on training)
done
echo "$(date +%H:%M:%S) shapes: ended"
