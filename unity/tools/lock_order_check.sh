#!/usr/bin/env bash
# The build lock serves in arrival order (23 Nov, design: bots took the lock back to back for over an hour while the learner,
# waiting since before, never got a turn). On a lock of its own (BUILD_LOCK_DIR, never the real one): run "a" takes the lock and,
# the moment it ends, asks again ("a2"), like a bot run in a loop; "b" and "c" arrived while "a" held it. Right is a, b, c, a2.
# 23 Nov: and every run ends whole: each machine recorder it started writes "recorder stopped" (a recorder that never stopped kept
# a copy of with-lock.sh alive for hours, holding the caller's pipe and the quiet gate).
# Exit 0 when the order is right and every recorder stopped. make lock-check; health.py --full runs it before a push.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
dir="$(mktemp -d -t ht-lock-check)"
trap 'find "$dir" -delete 2>/dev/null' EXIT
order="$dir/order.txt"
: > "$order"
locker="${WITH_LOCK:-$HERE/with-lock.sh}"   # WITH_LOCK: another copy of the lock script to try
run() { BUILD_LOCK_DIR="$dir" bash "$locker" --no-grant bash -c "echo $1 >> '$order'; sleep ${2:-1}" > /dev/null 2>&1; }

( run a 7; run a2 1 ) &
sleep 2; run b 1 &
sleep 2; run c 1 &
wait

got="$(tr '\n' ' ' < "$order" | sed 's/ $//')"
if [ "$got" != "a b c a2" ]; then
  echo "lock order: FAIL, served $got; right is a b c a2 (the run that asked again went before runs already waiting)"
  exit 1
fi
sleep 6   # a recorder looks every 5 s whether its run is gone
started=$(cat "$dir"/machine/*.log 2>/dev/null | grep -c "recorder started")
stopped=$(cat "$dir"/machine/*.log 2>/dev/null | grep -c "recorder stopped")
if [ "$started" -ne 4 ] || [ "$stopped" -ne 4 ]; then
  echo "lock order: FAIL, $started machine recorders started and $stopped stopped for 4 runs; a recorder that outlives its run keeps a copy of with-lock.sh alive"
  exit 1
fi
echo "lock order: ok, served in arrival order ($got), every run ended with its recorder"
exit 0
