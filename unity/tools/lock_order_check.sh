#!/usr/bin/env bash
# The build lock serves in arrival order (23 Nov, design: bots took the lock back to back for over an hour while the learner,
# waiting since before, never got a turn). On a lock of its own (BUILD_LOCK_DIR, never the real one): run "a" takes the lock and,
# the moment it ends, asks again ("a2"), like a bot run in a loop; "b" and "c" arrived while "a" held it. Right is a, b, c, a2.
# Exit 0 when the order is right. make lock-check; health.py --full runs it before a push.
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
if [ "$got" = "a b c a2" ]; then
  echo "lock order: ok, served in arrival order ($got)"
  exit 0
fi
echo "lock order: FAIL, served $got; right is a b c a2 (the run that asked again went before runs already waiting)"
exit 1
