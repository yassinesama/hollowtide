#!/bin/bash
# Training with no end: a chunk, then the test games (a new record is written to out/records.log and re-filmed into his Replays), again
# and again. Each chunk queues on the build lock on its own, so a build, a test run or the brute force learner gets its turn between them.
# It ends when every test game holds nights 1 to 8 (arrives at night 9, his goal of 23 Nov), or when tools/concept-learner/out/stop exists.
# Usage: bash tools/concept-learner/chunks.sh [minutes each]
set -u
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
minutes="${1:-4}"
# EXTRA: more arguments for every train and eval, for example EXTRA='--wave runner:3@0,husk:1@25' to learn a wave idea
extra="${EXTRA:-}"
rm -f "$here/out/stop"
i=0
while true; do
  [ -f "$here/out/stop" ] && { echo "$(date +%H:%M:%S) stop file: ending"; break; }
  i=$((i + 1))
  echo "$(date +%H:%M:%S) chunk $i"
  # one night at a time (23 Nov): games stop at the dawn after the first night not yet held by all four test games
  # and never past stages.json "stayOnNight" (his "stay on night N until told")
  stage=$(python3 -c "
import json
stay = json.load(open('$here/stages.json')).get('stayOnNight', 9)
try: held = min(json.load(open('$here/out/record.json'))['held'])
except Exception: held = 0
print(min(9, stay, held + 1))" 2>/dev/null || echo 1)
  echo "$(date +%H:%M:%S) learning night $stage"
  make -C "$root" concept-learner-chunk ARGS="train --minutes $minutes --pop 48 --seeds 3 --nights $stage $extra" 2>&1 | grep --line-buffered -E "generation|chunk|failed|error"
  make -C "$root" concept-learner-chunk ARGS="eval --nights $stage --kinds yes $extra" 2>&1 | grep --line-buffered -E "falls on|seed [0-9]+:|night [0-9]+|base alone:|hero drill:|together:|NEW RECORD|films:|failed|error"
  if python3 -c "import json,sys; sys.exit(0 if min(json.load(open('$here/out/record.json'))['held']) >= 8 else 1)" 2>/dev/null; then
    echo "$(date +%H:%M:%S) goal reached: every test game holds nights 1 to 8"
    break
  fi
  sleep 20
done
