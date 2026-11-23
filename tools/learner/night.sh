#!/bin/bash
# The learner's training loop (23 Nov, his order: train without stopping until it holds 9 nights on the abbey): chunks of a few minutes under
# the build lock, a pause between them so builds and the concept learner get their turn, and every few chunks the best policy on the test
# games 1 to 4. A game falling later than ever before is a record: its line goes to out/records.log and the best and worst game are filmed
# into his Replays menu again. Stops only when out/stop exists, or an hour is given and reached.
# Usage: bash tools/learner/night.sh [HH:MM]   Log: tools/learner/out/night.log, evals in out/evals.log, records in out/records.log
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
until_hm="${1:-}"
nights="${LEARNER_NIGHTS:-9}"
log="$here/out/night.log"
mkdir -p "$here/out"
n=0
echo "$(date +%H:%M:%S) training starts${until_hm:+, until $until_hm}" >> "$log"
quiet_tests() { while pgrep -f "dotnet test|vstest" > /dev/null; do sleep 30; done; }   # no chunk beside a test run; the build lock queues it behind any other run
while [ ! -e "$here/out/stop" ]; do
  now=$(date +%H:%M)
  if [ -n "$until_hm" ] && [[ "$now" > "$until_hm" && "$now" < "12:00" ]]; then echo "$(date +%H:%M:%S) $until_hm reached, training ends" >> "$log"; break; fi
  quiet_tests
  make -C "$repo" learner-chunk ARGS="train --minutes ${LEARNER_MINUTES:-4} --nights $nights" >> "$log" 2>&1
  n=$((n + 1))
  if [ $((n % ${LEARNER_EVAL_EVERY:-3})) -eq 0 ]; then
    quiet_tests
    eval_out="$(make -C "$repo" learner-chunk ARGS="eval --seeds 1-4 --nights $nights" 2>&1 | grep -E '^seed|games, nights')"
    { echo "$(date +%H:%M:%S) eval after chunk $n"; echo "$eval_out"; } >> "$here/out/evals.log"
    if verdict="$(echo "$eval_out" | python3 -I "$here/record.py" "$here/out" "$nights")"; then
      echo "$(date +%H:%M:%S) $verdict" >> "$here/out/records.log"
      cp "$here/out/state.json" "$here/out/record-state.json"
      bash "$here/films.sh" --seeds 1-4 --nights "$nights" >> "$log" 2>&1
      echo "$(date +%H:%M:%S) filmed" >> "$here/out/records.log"
    else
      echo "$(date +%H:%M:%S) $verdict" >> "$here/out/evals.log"
    fi
  fi
  sleep 30
done
echo "$(date +%H:%M:%S) training stopped after $n chunks" >> "$log"
