#!/usr/bin/env bash
# The build lock serves in arrival order (23 Nov, design: bots took the lock back to back for over an hour while the learner,
# waiting since before, never got a turn). Everything runs on a lock of its own (BUILD_LOCK_DIR, never the real one).
#
# 1. Order: run "a" takes the lock and, the moment it ends, asks again ("a2"), like a bot run in a loop; "b" and "c" arrived while
#    "a" held it. Right is a, b, c, a2.
# 2. The learners' shared turn (23 Nov, his decision: both learners train at once, 6 games each): learner chunk L1 holds the turn,
#    concept learner chunk C1 arrives and joins it at once; then a build B arrives, then learner chunk L2. L1 ends first; L2 must
#    not join beside C1 while B waits: B goes when the turn is empty, L2 after it. Right is "L1 starts, C1 starts, L1 ends, C1 ends,
#    B, L2".
# 3. One build at a time inside a shared turn (23 Nov: both learners built tools/headless at once, MSB3030): two build steps
#    (build-step.sh) started together run one after the other. Right is "start, end, start, end".
# 4. A light run (a bot build or a short test game, --light) joins beside a learner chunk at once: L1 holds, X arrives; right is
#    "L1 starts, X starts, X ends, L1 ends". A light run that goes past LIGHT_MAX is stopped: Z sleeps 8 s with LIGHT_MAX=2, and its
#    end is never written.
# 5. Every run ends whole: each machine recorder it started writes "recorder stopped" (a recorder that never stopped kept a copy of
#    with-lock.sh alive for hours, holding the caller's pipe and the quiet gate).
# 6. A locked command called under the lock finishes in the same turn (see the case at the end).
# 7. Two light runs at a time beside a learner chunk, never three (24 Nov, design: five script sessions shared one light place):
#    L1 holds, X (light, 4 s) and Y (light, 1 s) join it at once, Z (light) arriving while both are inside waits for one to end.
# 8. The queue by rank (28 Nov, the lead's decision, after a content commit's tests waited 30 min behind proof builds): H holds the
#    lock, then learner chunk L, a proof build P (pass_side.sh), a test run T and a build for his game G (swap_side.sh) arrive in that
#    order. Right is "H G T P L": his game's build first, then tests, then proof builds, learner chunks last; arrival order inside a rank.
# Exit 0 when all eight hold. make lock-check; health.py --full runs it before a push.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
dir="$(mktemp -d -t ht-lock-check)"
trap 'find "$dir" -delete 2>/dev/null' EXIT
mkdir -p "$dir/one" "$dir/two"
locker="${WITH_LOCK:-$HERE/with-lock.sh}"   # WITH_LOCK: another copy of the lock script to try
# run <lock folder> <name> <seconds> [lock options]
run() {
  local d="$1" name="$2" secs="$3"; shift 3
  BUILD_LOCK_DIR="$d" bash "$locker" --no-grant "$@" bash -c "echo s$name >> '$d/order.txt'; sleep $secs; echo e$name >> '$d/order.txt'" > /dev/null 2>&1
}

( run "$dir/one" a 7; run "$dir/one" a2 1 ) &
sleep 2; run "$dir/one" b 1 &
sleep 2; run "$dir/one" c 1 &
wait

( run "$dir/two" L1 3 --pair learner ) &
sleep 1; run "$dir/two" C1 8 --pair concept-learner &
sleep 1; run "$dir/two" B 1 &
sleep 1; run "$dir/two" L2 1 --pair learner &
wait

starts() { grep '^s' "$1" | sed 's/^s//' | tr '\n' ' ' | sed 's/ $//'; }
got="$(starts "$dir/one/order.txt")"
if [ "$got" != "a b c a2" ]; then
  echo "lock order: FAIL, served $got; right is a b c a2 (the run that asked again went before runs already waiting)"
  exit 1
fi
shared="$(tr '\n' ' ' < "$dir/two/order.txt" | sed 's/ $//')"
if [ "$shared" != "sL1 sC1 eL1 eC1 sB eB sL2 eL2" ]; then
  echo "lock order: FAIL, the learners' shared turn went $shared; right is sL1 sC1 eL1 eC1 sB eB sL2 eL2 (s starts, e ends: C1 beside L1, the build before L2)"
  exit 1
fi
mkdir -p "$dir/three"
step() { BUILD_LOCK_DIR="$dir/three" bash "$(dirname "$locker")/build-step.sh" bash -c "echo s >> '$dir/three/order.txt'; sleep 2; echo e >> '$dir/three/order.txt'" 2> /dev/null; }
step & step & wait
builds="$(tr '\n' ' ' < "$dir/three/order.txt" | sed 's/ $//')"
if [ "$builds" != "s e s e" ]; then
  echo "lock order: FAIL, two learner builds went $builds; right is s e s e (one build at a time, build-step.sh)"
  exit 1
fi
mkdir -p "$dir/four" "$dir/five"
( run "$dir/four" L1 6 --pair learner ) &
sleep 1; run "$dir/four" X 1 --light &
wait
light="$(tr '\n' ' ' < "$dir/four/order.txt" | sed 's/ $//')"
if [ "$light" != "sL1 sX eX eL1" ]; then
  echo "lock order: FAIL, a light run beside a learner chunk went $light; right is sL1 sX eX eL1 (it joins at once)"
  exit 1
fi
LIGHT_MAX=2 run "$dir/five" Z 8 --light
capped="$(tr '\n' ' ' < "$dir/five/order.txt" | sed 's/ $//')"
if [ "$capped" != "sZ" ]; then
  echo "lock order: FAIL, a light run past LIGHT_MAX went $capped; right is sZ (stopped before its end)"
  exit 1
fi
mkdir -p "$dir/seven"
( run "$dir/seven" L1 10 --pair learner ) &
sleep 1; run "$dir/seven" X 4 --light &
sleep 1; run "$dir/seven" Y 2 --light &
sleep 0.5; run "$dir/seven" Z 1 --light &
wait
seven="$(tr '\n' ' ' < "$dir/seven/order.txt" | sed 's/ $//')"
most=$(awk '/^s[XYZ]$/ {n++; if (n > m) m = n} /^e[XYZ]$/ {n--} END {print m + 0}' "$dir/seven/order.txt")
case "$seven" in sL1\ sX\ sY*) two=1 ;; *) two=0 ;; esac
if [ "$two" -ne 1 ] || [ "$most" -ne 2 ]; then
  echo "lock order: FAIL, light runs beside a learner chunk went $seven ($most at once); right is X and Y together at once, never three"
  exit 1
fi
mkdir -p "$dir/eight"
( run "$dir/eight" H 4 ) &
sleep 1; run "$dir/eight" L 1 --pair learner &
named() {   # named <name> <word the command carries>: a 1 s run whose command holds that word, as a proof or a swap build's does
  BUILD_LOCK_DIR="$dir/eight" bash "$locker" --no-grant bash -c "echo s$1 >> '$dir/eight/order.txt'; sleep 1; echo e$1 >> '$dir/eight/order.txt'" "$2" > /dev/null 2>&1
}
sleep 0.5; named P pass_side.sh &
sleep 0.5; run "$dir/eight" T 1 &
sleep 0.5; named G swap_side.sh &
wait
eight="$(starts "$dir/eight/order.txt")"
if [ "$eight" != "H G T P L" ]; then
  echo "lock order: FAIL, with a learner chunk, a proof build, a test run and his game's build waiting they went $eight; right is H G T P L (his game's build, tests, proof builds, learner chunks)"
  exit 1
fi
# 9. A proof build steps up after LOCK_STEP_UP (28 Nov night: a batch waited 30 min under commit tests): H holds 3 s, proof P arrives,
#    then six tests T1..T6, one a second, 2 s each. With a step-up of 3 s, P goes right after H, not after the last test.
mkdir -p "$dir/nine"
( LOCK_STEP_UP=3 run "$dir/nine" H 3 ) &
sleep 0.5; ( BUILD_LOCK_DIR="$dir/nine" LOCK_STEP_UP=3 bash "$locker" --no-grant bash -c "echo sP >> '$dir/nine/order.txt'; sleep 1; echo eP >> '$dir/nine/order.txt'" pass_side.sh > /dev/null 2>&1 ) &
for i in 1 2 3 4 5 6; do sleep 1; ( LOCK_STEP_UP=3 run "$dir/nine" "T$i" 2 ) & done
wait
nine="$(starts "$dir/nine/order.txt")"
case "$nine" in "H P "*) ;; *)
  echo "lock order: FAIL, a proof build under a stream of tests went $nine; right is H P then the tests (it steps up after LOCK_STEP_UP)"
  exit 1 ;;
esac
# 10. A free lock that the runs said to be ahead never take is taken (28 Nov night: old and new waiters each waited for the other,
#     75 min): a ticket of a live process that never enters sits ahead of X; with a fallback of 5 s, X runs within LOCK_MAX_WAIT 20 s.
mkdir -p "$dir/ten/.build-queue"
sleep 30 & stuck=$!
printf 'solo nobody %s 00:00:00 a run on an older lock script\n' "$stuck" > "$dir/ten/.build-queue/$(printf '%012d-%08d' $(( $(date +%s) - 10 )) "$stuck")"
LOCK_FREE_FALLBACK=5 LOCK_MAX_WAIT=20 run "$dir/ten" X 1
kill "$stuck" 2>/dev/null; wait "$stuck" 2>/dev/null
ten="$(starts "$dir/ten/order.txt" 2>/dev/null)"
if [ "$ten" != "X" ]; then
  echo "lock order: FAIL, behind a run that never takes the free lock, X went '$ten'; right is X (taken after LOCK_FREE_FALLBACK)"
  exit 1
fi
sleep 6   # a recorder looks every 5 s whether its run is gone
started=$(cat "$dir"/*/machine/*.log 2>/dev/null | grep -c "recorder started")
stopped=$(cat "$dir"/*/machine/*.log 2>/dev/null | grep -c "recorder stopped")
if [ "$started" -ne 29 ] || [ "$stopped" -ne 29 ]; then
  echo "lock order: FAIL, $started machine recorders started and $stopped stopped for 29 runs; a recorder that outlives its run keeps a copy of with-lock.sh alive"
  exit 1
fi
# 6. A locked command called by a run that already holds the lock finishes in that same turn (23 Nov 20:56: make sim-on-live-content
#    took the lock itself since 74f070ac, a caller wrapped it in with-lock, and it waited for its own parent's lock with everyone
#    queued behind). The inner run is given LOCK_MAX_WAIT so a broken lock fails this check in seconds instead of hanging it.
mkdir -p "$dir/six"
t0=$(date +%s)
BUILD_LOCK_DIR="$dir/six" bash "$locker" --no-grant bash -c "LOCK_MAX_WAIT=10 BUILD_LOCK_DIR='$dir/six' bash '$locker' --no-grant bash -c 'echo inner >> \"$dir/six/order.txt\"'" > /dev/null 2>&1
took=$(( $(date +%s) - t0 ))
if ! grep -q inner "$dir/six/order.txt" 2>/dev/null || [ "$took" -ge 10 ]; then
  echo "lock order: FAIL, a locked command called under the lock did not finish in the same turn (${took}s); it waits for its own parent's lock"
  exit 1
fi
# 11. A number the Mac gave again is not the run (29 Nov: after a restart a ticket of 01:21 and the mutex named process numbers the
#     Mac had handed to unrelated programs, and every run hung). A ticket and a mutex, written 60 s before their live process started,
#     sit in front of X; right: X runs at once (within LOCK_MAX_WAIT 8 s, the free lock fallback far later).
mkdir -p "$dir/eleven/.build-queue"
sleep 45 & stranger=$!
old="$(date -r $(( $(date +%s) - 60 )) +%Y%m%d%H%M.%S)"
t="$dir/eleven/.build-queue/$(printf '%012d-%08d' $(( $(date +%s) - 60 )) "$stranger")"
printf 'solo nobody %s 00:00:00 a run from before the restart\n' "$stranger" > "$t"; touch -t "$old" "$t"
mkdir "$dir/eleven/.build-lock-mutex"; echo "$stranger" > "$dir/eleven/.build-lock-mutex/pid"; touch -t "$old" "$dir/eleven/.build-lock-mutex/pid"
t0=$(date +%s); LOCK_FREE_FALLBACK=60 LOCK_MAX_WAIT=8 run "$dir/eleven" X 1; took=$(( $(date +%s) - t0 ))
kill "$stranger" 2>/dev/null; wait "$stranger" 2>/dev/null
eleven="$(starts "$dir/eleven/order.txt" 2>/dev/null)"
if [ "$eleven" != "X" ] || [ "$took" -ge 10 ]; then
  echo "lock order: FAIL, behind a ticket and a mutex naming a reused process number, X went '$eleven' after ${took}s (it waited for the stranger to end); right is X at once"
  exit 1
fi
echo "lock order: ok, a ticket and a mutex naming a reused process number were cleared; served in arrival order ($got), the two learners shared a turn and the build went before the next chunk, their builds took turns, a light run joined beside a learner and one too long was stopped, every run ended with its recorder, a locked command called under the lock finished in the same turn, two light runs shared a learner's turn and never three, his game's build then a test then a proof build went before a waiting learner chunk, a proof build under a stream of tests stepped up, a free lock nobody ahead took was taken"
exit 0
