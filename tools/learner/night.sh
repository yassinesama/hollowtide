#!/bin/bash
# The learner's night: train chunks of a few minutes under the build lock, with a pause between them so builds and pushes can pass,
# and every few chunks the best policy so far on the test seeds 1 to 12. Stops at the hour given (default 08:00) or when out/stop exists.
# Usage: bash tools/learner/night.sh [HH:MM]   Log: tools/learner/out/night.log, evals in out/evals.log
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
until_hm="${1:-08:00}"
log="$here/out/night.log"
mkdir -p "$here/out"
n=0
echo "$(date +%H:%M:%S) night starts, until $until_hm" >> "$log"
if ! grep -q "^score" "$here/out/lane-bar.txt" 2>/dev/null; then   # the bar: the lane bot on the same test seeds, once
  while pgrep -f "dotnet test|vstest" > /dev/null; do sleep 30; done   # no chunk beside a test run; the build lock queues it behind any bot run or build (make quiet stays red while anyone waits for the lock, so waiting for it never got a turn)
  make -C "$repo" bots-play PLAN=tools/headless/bots/lane.json SEEDS=12 > "$here/out/lane-bar.txt" 2>&1
fi
while [ ! -e "$here/out/stop" ]; do
  now=$(date +%H:%M)
  if [[ "$now" > "$until_hm" && "$now" < "12:00" ]]; then echo "$(date +%H:%M:%S) $until_hm reached, night ends" >> "$log"; break; fi
  while pgrep -f "dotnet test|vstest" > /dev/null; do sleep 30; done   # no chunk beside a test run; the build lock queues it behind any bot run or build (make quiet stays red while anyone waits for the lock, so waiting for it never got a turn)
  make -C "$repo" learner-chunk ARGS="train --minutes ${LEARNER_MINUTES:-4}" >> "$log" 2>&1
  n=$((n + 1))
  if [ $((n % 5)) -eq 0 ]; then
    echo "$(date +%H:%M:%S) eval after chunk $n" >> "$here/out/evals.log"
    while pgrep -f "dotnet test|vstest" > /dev/null; do sleep 30; done   # no chunk beside a test run; the build lock queues it behind any bot run or build (make quiet stays red while anyone waits for the lock, so waiting for it never got a turn)
    make -C "$repo" learner-chunk ARGS="eval --seeds 1-12" 2>&1 | grep -E '^seed|games, nights' >> "$here/out/evals.log"
  fi
  sleep 30
done
echo "$(date +%H:%M:%S) night stopped after $n chunks" >> "$log"
