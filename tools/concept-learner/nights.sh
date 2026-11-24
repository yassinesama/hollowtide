#!/bin/bash
# The night loop that queues itself (24 Nov, his "the trainer is never idle", design's "a new pin only at a point"): runs of 5 rounds,
# one after the other, each on the newest commit (taken only between runs, so at a test point), each going on from the weights of the
# one before and adding its points to the same curve. When the full game holds the night in every test game, it moves to the next
# night (a new curve), up to stayOnNight of stages.json. One run at a time, each chunk under the build lock like every other.
# Usage: bash tools/concept-learner/nights.sh <night> <weights file to start from> [stage, default 3]
#   FLOOR=floor.json MOVE=0.3 in the environment: the "small steps" recipe (smaller nudges, the centre moves 30 percent a round).
#   With a wide test, every point is judged by accept.py against the last accepted centre (out/<name>-accepted.json, .totals):
#   a point that loses nights is rolled back, the nudges are halved; two rollbacks in a row end the loop.
#   out/pin-hold (a file holding a commit id) keeps the loop on that commit: no new pin until the file is removed.
#   out/wide-seeds (a file holding a seed list, for example 1,3,5,8): the wide test played beside the test seeds at each point.
#   out/stage-now (a file holding a stage name) changes the stage at the next run; out/stop-nights ends the loop after the running run.
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
night="${1:?the night to train to}"; from="${2:?a weights file}"; stage0="${3:-3}"; last=""
while [ ! -f "$here/out/stop-nights" ]; do
  top="$(python3 -c "import json;print(json.load(open('$here/stages.json'))['stayOnNight'])")"
  stage="$(cat "$here/out/stage-now" 2>/dev/null || echo "$stage0")"
  name="n1$night"; file="nights1-$night"
  # out/pin-hold (a file holding one commit id): the loop stays on that commit, no new pin, until the file is removed
  hold="$(cat "$here/out/pin-hold" 2>/dev/null)"
  head="$(git -C "$root" log -1 --format=%h -- sim tools/headless content 'tools/concept-learner/*.cs' 'tools/concept-learner/*.json' 'tools/concept-learner/*.sh' 'tools/concept-learner/*.csproj') $stage"
  [ -n "$hold" ] && head="$hold $stage (held)"
  keep=no; [ -f "$here/proofs/$file.json" ] && keep=yes
  skip=no; [ "$head" = "$last" ] && [ "$keep" = yes ] && skip=yes
  [ "${rolled:-no}" = yes ] && { skip=yes; rolled=no; }
  cp "$from" "$here/out/$name-carry.json" || { echo "nights: no weights file $from"; exit 1; }
  carried=yes   # the copy the widenings below are written into; the first run of this turn must play IT, not a fresh copy
  # one time widenings waiting for a commit (widen*.json with "afterCommit"): done on the newest commit, once (the weights file keeps their id)
  for wf in $([ -z "$hold" ] && ls "$here"/widen*.json); do
    wid="$(python3 -c "import json,sys;d=json.load(open(sys.argv[1]));print(d['id'], d.get('afterCommit',''))" "$wf")"; wcommit="${wid##* }"; wid="${wid%% *}"
    grep -q "$wid" "$here/out/$name-carry.json" && continue
    [ -n "$wcommit" ] && ! git -C "$root" merge-base --is-ancestor "$wcommit" HEAD 2>/dev/null && continue
    [ -d "$here/out/proof-src/wd-$name" ] && find "$here/out/proof-src/wd-$name" -delete
    bash "$here/pinned.sh" "wd-$name" widen --state "$name-carry" --file "$(basename "$wf")" 2>&1 | grep -E "^widen|rror|xception"
  done
  echo "$(date +%H:%M:%S) nights: night $night, stage $stage, newest commit $head, from $from (curve kept: $keep, start point skipped: $skip)"
  pin="${keeppin:-$(git -C "$root" rev-parse "${hold:-HEAD}")}"; keeppin=""; wide="$(cat "$here/out/wide-seeds" 2>/dev/null)"
  # the pass of a night: with a wide test (seeds that give different games) the full game holds the night in every one of them
  # (design, 24 Nov); without one, in every test game of seeds 1 to 4
  passed() {
    python3 - "$here/proofs/$file.json" "$night" <<'PY'
import json, sys
p = json.load(open(sys.argv[1]))["points"][-1]; n = int(sys.argv[2])
w = p.get("wide")
if w:
    t = w["together"]; sys.exit(0 if t["heldByNight"][n - 1] == t["of"] else 1)
row = [x for x in p["togetherNights"] if x["night"] == n]
sys.exit(0 if row and row[0]["held"] == row[0]["of"] else 1)
PY
  }
  move_on() {
    echo "$(date +%H:%M:%S) nights: NIGHT $night PASSED (the full game holds it in every test game${wide:+ of the wide test, seeds $wide})"
    cp "$from" "$here/out/nights1-$night-passed.json"; from="$here/out/nights1-$night-passed.json"; last=""
    night=$((night + 1))
  }
  run() {   # $1: rounds (0: the start point only), $2: skip the start point (yes or no)
    [ "$carried" = yes ] || cp "$from" "$here/out/$name-carry.json"; carried=no
    FROM="$here/out/$name-carry.json" FILE="$file" STAGE="$stage" PROFILE=yes POINTS=5 KEEP="$keep" SKIP_START="$2" COMMIT="$pin" WIDE="$wide" FLOOR="${FLOOR:-}" MOVE="${MOVE:-}" bash "$here/proof.sh" "$name" "$night" "$1"
    [ -f "$here/out/proof-$name.json" ] || { echo "nights: the run left no weights: stopped"; exit 1; }
    from="$here/out/proof-$name.json"; keep=yes
  }
  # the rollback rule (design, 24 Nov): the last accepted centre is kept; a point whose wide test loses nights against it is not
  # trained on: the accepted centre is put back, every nudge is halved, and after two rollbacks in a row the loop stops
  accepted="$here/out/$name-accepted.json"; totals="$here/out/$name-accepted.totals"
  judge() {   # after a point: accept the new centre or roll back; returns 1 when the loop must stop
    [ -n "$wide" ] || return 0
    python3 "$here/accept.py" "$here/proofs/$file.json" "$totals" "$night"; local rc=$?
    [ "$rc" -eq 2 ] && return 0   # no wide test in the point: nothing to judge
    if [ "$rc" -eq 0 ]; then cp "$from" "$accepted"; rollbacks=0; return 0; fi
    [ -f "$accepted" ] || { cp "$from" "$accepted"; return 0; }
    rollbacks=$((${rollbacks:-0} + 1))
    echo "$(date +%H:%M:%S) nights: ROLLBACK $rollbacks: the accepted centre is put back and every nudge is halved"
    [ -d "$here/out/proof-src/wd-$name" ] && { find "$here/out/proof-src/wd-$name" -type l -delete; find "$here/out/proof-src/wd-$name" -delete; }
    COMMIT="$pin" bash "$here/pinned.sh" "wd-$name" halve --state "$name-accepted" --stage "$stage" --camp-cap 0 --hidden 12 2>&1 | grep -E "^halve|rror|xception"
    from="$accepted"; rolled=yes; keeppin="$pin"   # the next five rounds: from the accepted centre, on the same commit, with no new start point
    if [ "$rollbacks" -ge 2 ]; then echo "$(date +%H:%M:%S) nights: two rollbacks in a row: the loop stops and waits for design"; return 1; fi
    return 0
  }
  # on a new commit (or a new night) the weights are first tested as they are: a night already held by all moves on with no round spent
  if [ "$skip" = no ]; then
    run 0 no
    judge || break
    if [ "$from" = "$accepted" ] && [ "${rollbacks:-0}" -gt 0 ]; then continue; fi
    if passed; then move_on; [ "$((night - 1))" -ge "$top" ] && { echo "nights: night $top is the last one of stages.json: the loop ends"; break; }; continue; fi
  fi
  run 5 yes
  last="$head"
  judge || break
  if [ "$from" = "$accepted" ] && [ "${rollbacks:-0}" -gt 0 ]; then continue; fi
  if passed; then move_on; [ "$((night - 1))" -ge "$top" ] && { echo "nights: night $top is the last one of stages.json: the loop ends"; break; }; fi
done
echo "$(date +%H:%M:%S) nights: loop ended"
