#!/bin/bash
# The shapes comparison (his order of 24 Nov: "Train the on all nights and then play a full game with it. ... Compare the diff
# architecture"): fresh weights, every shape trained on all the written nights, two draws, the same recipe, pin and test seeds.
# INTERLEAVED so a comparison exists early: draw 0 of every shape 10 rounds, then draw 1 of every shape 10 rounds, then all to 20, ...
# After every pass (10 rounds over the shapes, one draw) table.py writes one table into the log: architecture against architecture, the
# same number of rounds. At 20 rounds decide.py drops a shape whose two draws are both below both of the best's; from 40 rounds
# saturation.py ends a shape whose draws have stopped gaining. No stop for a decision. One run at a time: every chunk takes the lock.
# Usage: bash tools/concept-learner/shapes.sh <night> <stage> [weights file to start every draw from; none: fresh weights]
#   SHAPES="none 12 24,12 reduced" (others: 24 48 48,24 24,24,24); "reduced" is 12 hidden units with masks-reduced.json.
#   TEST: the test seeds of every point (default: out/wide-seeds, else 1-8). MAX=400 rounds at most (said in the log when reached).
#   PIN: the commit every run plays (default HEAD now; the same one to go on after a stop). FILMS=yes (default): after the first
#   table one full game film a shape into his Replays (average brain, seed 1, --nights 20), and one more when a shape saturates.
#   It RESUMES: a draw whose curve and weights exist goes on from the round its curve reached. out/stop-shapes ends it after the block.
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
night="${1:?the night every shape is trained to}"; stage="${2:?the stage}"; from="${3:-}"
shapes="${SHAPES:-none 12 24,12 reduced}"; max="${MAX:-400}"
test="${TEST:-$(cat "$here/out/wide-seeds" 2>/dev/null || echo 1-8)}"
pin="$(git -C "$root" rev-parse "${PIN:-HEAD}")"
say() { echo "$(date +%H:%M:%S) shapes: $*"; }
say "night $night, stage $stage, commit $(git -C "$root" rev-parse --short "$pin"), test seeds $test, shapes: $shapes, 2 draws each, interleaved"
tag() { echo "$1" | tr ',' '-'; }
hidden_of() { case "$1" in none) echo 0;; reduced) echo 12;; *) echo "$1";; esac; }
masks_of() { [ "$1" = reduced ] && echo "masks-reduced.json"; }
done_rounds() { [ -f "$here/proofs/$1.json" ] && [ -f "$here/out/proof-$2.json" ] && python3 -c "import json; p=sorted(x['round'] for x in json.load(open('$here/proofs/$1.json'))['points']); print(p[-1]-p[0])" 2>/dev/null || echo 0; }
rounds_of() { local t; t="$(tag "$1")"; done_rounds "shape-n$night-$t-draw$2" "shape-$t-d$2"; }
block() {   # one block of 10 rounds and its point for one draw of one shape
  local shape="$1" draw="$2" t; t="$(tag "$shape")"
  local name="shape-$t-d$draw" file="shape-n$night-$t-draw$draw" keep=yes skip=yes start
  start="$here/out/proof-$name.json"
  if [ "$(rounds_of "$shape" "$draw")" -eq 0 ]; then keep=no; skip=no; start="$from"; else cp "$start" "$here/out/$name-carry.json"; start="$here/out/$name-carry.json"; fi
  FROM="$start" FILE="$file" STAGE="$stage" HIDDEN="$(hidden_of "$shape")" MASKS="$(masks_of "$shape")" DRAW="$draw" SEEDS="$test" POINTS=10 KEEP="$keep" SKIP_START="$skip" COMMIT="$pin" FULL=yes BRAINS=yes \
    bash "$here/proof.sh" "$name" "$night" 10 2>&1 | grep --line-buffered -E "proof point|rror|xception|did not build|could not"
}
film() {   # one full game film of a shape's average brain (draw 0) into his Replays; a film takes its own lock turns, training goes on
  local shape="$1" rounds="$2" t label masks; t="$(tag "$shape")"; label="$(echo "$shape" | tr ',' ' ')"; masks="$(masks_of "$shape")"
  [ "${FILMS:-yes}" = yes ] || return 0
  [ -f "$here/out/film-shape-$t-$rounds.log" ] && return 0   # recorded already (a run that resumed)
  cp "$here/out/proof-shape-$t-d0.json" "$here/out/film-shape-$t.json"
  [ -n "$masks" ] && masks="$here/out/masks-frozen-shape-$t-$masks"
  ( COMMIT="$pin" bash "$here/pinned.sh" "film-$t" films --seeds 1 --nights 20 --hero fight --name "Brain_size_${label// /_},_${rounds}_rounds:_full_game,_all_nights" --state "film-shape-$t" --stage "$stage" --camp-cap 0 --hidden "$(hidden_of "$shape")" ${masks:+--masks "$masks"} > "$here/out/film-shape-$t-$rounds.log" 2>&1
    echo "$(date +%H:%M:%S) shapes: film of $shape at $rounds rounds: $(grep -h 'films:' "$here/out/film-shape-$t-$rounds.log" | tail -1 | cut -c1-160)"
    find "$here/out/proof-src/film-$t" -type l -delete 2>/dev/null; find "$here/out/proof-src/film-$t" -delete 2>/dev/null ) &
}
confirm() {   # a shape's end: its best round by nights and its last round on 40 fresh seeds, each draw (confirm.py); beside the training, in its own lock turns
  local shape="$1" t masks; t="$(tag "$shape")"; masks="$(masks_of "$shape")"; [ -n "$masks" ] && masks="$here/out/masks-frozen-shape-$t-$masks"
  ( for d in 0 1; do python3 "$here/confirm.py" "$night" "$stage" "$(hidden_of "$shape")" "$pin" "$t" "$d" $masks 2>&1 | tail -1 | while read -r l; do say "$l"; done; done
    find "$here/out/proof-src/confirm-$t" -type l -delete 2>/dev/null; find "$here/out/proof-src/confirm-$t" -delete 2>/dev/null
    python3 "$here/export.py" "$night" $(for s in ${ALL:-$shapes}; do tag "$s"; done) ) &
}
active="$shapes"; target=10; filmed=no
while [ "$target" -le "$max" ] && [ -n "$active" ] && [ ! -f "$here/out/stop-shapes" ]; do
  for draw in 0 1; do
    for shape in $active; do
      [ -f "$here/out/stop-shapes" ] && break
      [ "$(rounds_of "$shape" "$draw")" -lt "$target" ] && block "$shape" "$draw"
    done
    # the table goes to the log, its long breakdown lines to a file of their own (out/shapes-table-<rounds>.txt holds both)
    python3 "$here/table.py" "$target" "$night" $(for s in $shapes; do tag "$s"; done) > "$here/out/shapes-table-$target.txt"
    grep -v "^breakdown:" "$here/out/shapes-table-$target.txt" | while read -r l; do say "$l"; done
    # the page's one data file, written from the runs' own files and committed at every pass (ALL: every shape of the comparison, also those of an earlier instance)
    python3 "$here/export.py" "$night" $(for s in ${ALL:-$shapes}; do tag "$s"; done) && python3 "$here/brains.py" index "$night" && ( cd "$root" && until [ ! -f .git/index.lock ]; do sleep 3; done; git add tools/concept-learner/proofs/shapes-all-nights.json tools/concept-learner/proofs/brains.csv tools/concept-learner/proofs/shape-n$night-*.json 2>/dev/null; git commit -q -m "concept learner: the shapes comparison's data after a pass ($target rounds, draw $draw)" -- tools/concept-learner/proofs/shapes-all-nights.json tools/concept-learner/proofs/brains.csv tools/concept-learner/proofs/shape-n$night-*.json > "$here/out/shapes-commit.log" 2>&1 || say "the pass's data was not committed: see out/shapes-commit.log" )
    if [ "$filmed" = no ] && [ "$draw" -eq 0 ] && [ "$target" -eq 10 ] && [ ! -f "$here/out/stop-shapes" ]; then for shape in $active; do film "$shape" 10; done; fi
    filmed=yes
  done
  [ -f "$here/out/stop-shapes" ] && break
  if [ "$target" -eq 20 ]; then
    python3 "$here/decide.py" 20 "$night" $(for s in $active; do tag "$s"; done) | while read -r l; do say "$l"; done
    kept="$(python3 "$here/decide.py" 20 "$night" $(for s in $active; do tag "$s"; done) | sed -n 's/^keep: //p')"
    # his order of 24 Nov: NO SHAPE IS DROPPED (DROP=yes to drop); what the rule would have dropped is said, everything plays on
    next=""; for shape in $active; do if echo " $kept " | grep -q " $(tag "$shape") "; then next="$next $shape"; elif [ "${DROP:-no}" = yes ]; then say "$shape is dropped at 20 rounds"; else say "$shape would have been dropped at 20 rounds by the rule; it plays on (no shape is dropped)"; next="$next $shape"; fi; done; active="$next"
  fi
  if [ "$target" -ge 40 ]; then
    next=""
    for shape in $active; do
      t="$(tag "$shape")"
      if python3 "$here/saturation.py" "$night" "$here/proofs/shape-n$night-$t-draw0.json" "$here/proofs/shape-n$night-$t-draw1.json" > "$here/out/saturation-$t.txt"; then say "$shape at round $target: saturated ($(tr '\n' ';' < "$here/out/saturation-$t.txt"))"; film "$shape" "$target"; confirm "$shape"; else next="$next $shape"; fi
    done
    active="$next"
  fi
  target=$((target + 10))
done
[ "$target" -gt "$max" ] && [ -n "$active" ] && say "the $max round cap is reached with these shapes not saturated:$active"
[ -f "$here/out/stop-shapes" ] && say "stopped (out/stop-shapes) at target $target, shapes still going:$active"
wait; say "ended"
