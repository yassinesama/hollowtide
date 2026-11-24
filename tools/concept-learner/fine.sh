#!/bin/bash
# The FINE PHASE of one try of one shape (design, 24 Nov): from the try's BEST round by nights (judge.py), train on with small steps
# (floor-fine.json: nudges a twelfth of their start; the centre moves 30 percent a round), a test point after every block. Every
# point is judged on nights against the best accepted one: ACCEPTED when its nights held (8 seeds, both settings) are not lower by
# more than 2; else ROLLED BACK (the accepted weights are put back and every nudge is halved). It ends after two rollbacks in a row,
# or when 3 points in a row bring no new best (never before 30 rounds), or at MAX rounds. The same for every shape and try.
# Usage: bash tools/concept-learner/fine.sh <night> <stage> <shape: none|12|24,12|reduced|48|24,24,24> <draw>
#   PIN: the commit (default: the comparison's, out/shapes-n12-pin). BLOCK=10 rounds a block. MAX=200. FROM_ROUND: start from this round
#   instead of the best one. Its curve: proofs/shape-n<night>-<tag>-fine-draw<d>.json (the tables and the data file read it as the
#   shape "<tag>-fine"); its brains: out/brains/<tag>-fine-d<d>/. out/stop-shapes ends it after the running block.
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
night="${1:?night}"; stage="${2:?stage}"; shape="${3:?shape}"; draw="${4:?draw}"
t="$(echo "$shape" | tr ',' '-')"; block="${BLOCK:-10}"; max="${MAX:-200}"
case "$shape" in none) hidden=0;; reduced) hidden=12;; *) hidden="$shape";; esac
masks=""; [ "$shape" = reduced ] && masks="masks-reduced.json"
pin="$(git -C "$root" rev-parse "${PIN:-$(cat "$here/out/shapes-n12-pin")}")"
test="${TEST:-$(cat "$here/out/wide-seeds" 2>/dev/null || echo 1-8)}"
name="shape-$t-fine-d$draw"; file="shape-n$night-$t-fine-draw$draw"; acc="$here/out/$name-accepted.json"
say() { echo "$(date +%H:%M:%S) fine: $shape try $((draw + 1)): $*"; }
key() { python3 -c "
import sys; sys.path.insert(0, '$here')
from judge import series
p = series('$here/proofs/$file.json', $night)[-1]; print(p['nights'], p['round'], p['score'])"; }
if [ ! -f "$here/proofs/$file.json" ]; then
  from="${FROM_ROUND:-$(python3 -c "
import sys; sys.path.insert(0, '$here')
from judge import series, key
pts = series('$here/proofs/shape-n$night-$t-draw$draw.json', $night); print(max([p for p in pts if p['round'] > pts[0]['round']] or pts, key=key)['round'])")}"
  python3 "$here/brains.py" load "$t" "$draw" "$from" "$here/out/proof-shape-$t-d$draw.json" "$acc" || { say "the brain of round $from is not kept"; exit 1; }
  say "starts from round $from (the best by nights), commit $(git -C "$root" rev-parse --short "$pin"), blocks of $block rounds"
  keep=no; skip=no; echo "$from" > "$here/out/$name-from"
else
  [ -f "$acc" ] || { say "its curve is there but its accepted weights are not: cannot go on"; exit 1; }
  keep=yes; skip=yes; from="$(cat "$here/out/$name-from")"
fi
best=""; quiet=0; rollbacks=0; rounds=0
[ "$keep" = yes ] && { set -- $(key); best="$1"; rounds=$(( $2 - from )); }
while [ "$rounds" -lt "$max" ] && [ ! -f "$here/out/stop-shapes" ]; do
  cp "$acc" "$here/out/$name-carry.json"
  FROM="$here/out/$name-carry.json" FILE="$file" STAGE="$stage" HIDDEN="$hidden" MASKS="$masks" DRAW="$draw" SEEDS="$test" POINTS="$block" KEEP="$keep" SKIP_START="$skip" COMMIT="$pin" FULL=yes BRAINS=yes \
    FLOOR=floor-fine.json FLOOR_FROM="$from" MOVE=0.3 bash "$here/proof.sh" "$name" "$night" "$block" 2>&1 | grep --line-buffered -E "proof point|rror|xception|did not build|could not"
  [ -f "$here/proofs/$file.json" ] || { say "no curve was written: stopping"; exit 1; }
  rounds=$((rounds + block)); set -- $(key); now="$1"
  if [ -z "$best" ]; then
    # the first block also measured the start (the accepted weights themselves, on this run's seeds): that is the mark
    best="$(python3 -c "
import sys; sys.path.insert(0, '$here')
from judge import series
print(series('$here/proofs/$file.json', $night)[0]['nights'])")"
    say "the start holds $best nights"
  fi
  if [ "$now" -lt $((best - 2)) ]; then
    rollbacks=$((rollbacks + 1)); quiet=$((quiet + 1))
    say "round $2: $now nights held against $best: ROLLED BACK ($rollbacks in a row), every nudge is halved"
    COMMIT="$pin" bash "$here/pinned.sh" "halve-$name" halve --state "$name-accepted" --stage "$stage" --camp-cap 0 --hidden "$hidden" ${masks:+--masks "$here/out/masks-frozen-shape-$t-fine-$masks"} 2>&1 | grep -E "^halve|rror|xception"
    [ "$rollbacks" -ge 2 ] && { say "two rollbacks in a row: ended, the accepted brain holds $best nights"; break; }
  else
    rollbacks=0; cp "$here/out/proof-$name.json" "$acc"
    if [ "$now" -gt "$best" ]; then say "round $2: $now nights held, a new best (was $best): accepted"; best="$now"; quiet=0; else quiet=$((quiet + 1)); say "round $2: $now nights held against the best $best: accepted, no gain ($quiet in a row)"; fi
  fi
  keep=yes; skip=yes
  [ "$quiet" -ge 3 ] && [ "$rounds" -ge 30 ] && { say "3 points in a row with no new best: saturated, the accepted brain holds $best nights"; break; }
done
find "$here/out/proof-src/halve-$name" -type l -delete 2>/dev/null; find "$here/out/proof-src/halve-$name" -delete 2>/dev/null
say "ended after $rounds rounds of small steps"
