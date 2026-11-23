#!/usr/bin/env bash
# Runs a command while holding the Unity build lock (CONTRACT.md section 7b2), so two sessions never
# run Unity on the same project or write the same app at once. The lock is a directory: making it
# either works (we hold it) or fails (someone else does, so wait). It is removed when the command
# ends, even on failure. A lock older than 30 minutes is treated as left over and taken.
#
# 23 Nov (design: bots held the lock back to back from 01:53 to 03:10 while the learner waited from 23:53): the lock serves in
# arrival order. A run that has to wait leaves a ticket in unity/.build-queue (its arrival second and its process number); the lock
# goes to the oldest ticket whose run is still alive, so a run that ends and asks again queues behind whoever was already waiting.
# A ticket whose run is gone is cleared by the next waiter. unity/tools/lock_order_check.sh proves the order (make lock-check).
#
# Every heavy run also needs a grant: the file unity/.build-grant, written by shift-game-design
# (first line the session name, second the purpose). Without it the run is refused. The grant is
# moved into the lock when the lock is taken, so it is gone when the run ends, however it ends: one
# grant, one run. Several steps that make one run go under one call (make mac does).
#
# Usage: unity/tools/with-lock.sh [--no-grant] <command> [arguments...]
# --no-grant holds the lock only, for what starts no Unity work: the upload after a web build, and
# Yassine's own make play.
# BUILD_LOCK_DIR (tests only): a folder holding the lock and the queue instead of unity/.
set -uo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
BASE="${BUILD_LOCK_DIR:-$HERE}"
LOCK="$BASE/.build-lock"
QUEUE="$BASE/.build-queue"
GRANT="$HERE/.build-grant"
# 19 Nov (Yassine: "allow audit to run build or any tests while I play"): a STANDING grant, unity/.build-grant-standing, written by
# shift-game-design like a grant (first line the session name, second the purpose). It is not used up by a run: while the file is
# there, the session named in it runs without asking each time. The lock still holds, so runs never overlap. Remove the file to end it.
STANDING="$HERE/.build-grant-standing"

say() { echo "$(date +%H:%M:%S) build lock: $*"; }

refuse() {
  say "REFUSED, no grant for: $*"
  say "ask shift-game-design for this run (CONTRACT.md section 7b2); $GRANT is its to write"
  exit 75
}

need_grant=1
if [ "${1:-}" = "--no-grant" ]; then need_grant=0; shift; fi
if [ "$need_grant" -eq 1 ] && [ ! -f "$GRANT" ] && [ ! -f "$STANDING" ]; then refuse "$*"; fi

# The ticket: arrival second then process number, both zero padded, so the names sort in arrival order.
mkdir -p "$QUEUE"
ticket="$QUEUE/$(printf '%012d-%08d' "$(date +%s)" "$$")"
echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$ticket"
trap 'rm -f "$ticket"' EXIT

# My turn: no live ticket older than mine. Tickets of runs that are gone are cleared on the way.
my_turn() {
  local t pid
  for t in "$QUEUE"/*; do
    [ -e "$t" ] || continue
    [ "$t" = "$ticket" ] && return 0
    pid="${t##*-}"; pid=$((10#$pid))
    if kill -0 "$pid" 2>/dev/null; then return 1; fi
    rm -f "$t"
  done
  return 0
}

waited=0
until my_turn && mkdir "$LOCK" 2>/dev/null; do
  owner_pid="$(awk '{print $2}' "$LOCK/owner" 2>/dev/null)"
  if [ -d "$LOCK" ] && [ -n "$owner_pid" ] && ! kill -0 "$owner_pid" 2>/dev/null; then
    say "the run holding the lock is gone (process $owner_pid), taking it over"
    find "$LOCK" -delete
    continue
  fi
  # 21 Nov: only a lock with no live owner is taken by age (a bot run may hold it for an hour; its owner is alive, so it waits).
  if [ -z "$owner_pid" ] && [ -d "$LOCK" ] && [ -n "$(find "$LOCK" -maxdepth 0 -mmin +30 2>/dev/null)" ]; then
    say "lock older than 30 minutes, taking it over ($(cat "$LOCK/owner" 2>/dev/null))"
    find "$LOCK" -delete
    continue
  fi
  if [ $((waited % 30)) -eq 0 ]; then
    ahead=0; for t in "$QUEUE"/*; do [ "$t" = "$ticket" ] && break; [ -e "$t" ] && ahead=$((ahead + 1)); done
    say "waiting, held by $(cat "$LOCK/owner" 2>/dev/null), $ahead waiting ahead of this run"
  fi
  sleep 5
  waited=$((waited + 5))
done
rm -f "$ticket"
echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/owner"
recorder=""
trap '[ -n "$recorder" ] && kill "$recorder" 2>/dev/null; find "$LOCK" -delete 2>/dev/null' EXIT
trap 'exit 143' TERM INT HUP
if [ "$need_grant" -eq 1 ]; then
  # The grant may have gone while this run waited for the lock; mv lets only one run have it.
  mv "$GRANT" "$LOCK/grant" 2>/dev/null || cp "$STANDING" "$LOCK/grant" 2>/dev/null || refuse "$*"
  say "grant: $(tr '\n' ' ' < "$LOCK/grant")"
fi
say "taken for: $*"
# 18 Nov: the Mac's state every 5 s for the whole run (machine-recorder.sh stops when this script ends, and is stopped by the
# EXIT trap above). 23 Nov: started as a plain command, never as "test && command &": that form forks a copy of this script that
# waits on the recorder while the recorder watches that copy, so the pair never ended and held the caller's pipe open for hours.
# The recorder is told this script's process number (HT_RECORDER_WATCH) instead of guessing it from its parent.
# Under BUILD_LOCK_DIR (tests) it writes to that folder, so lock_order_check.sh checks it stops too.
rec_dir="$HOME/Library/Logs/hollowtide/machine"
[ -n "${BUILD_LOCK_DIR:-}" ] && rec_dir="$BUILD_LOCK_DIR/machine"
HT_RECORDER_WATCH=$$ HT_RECORDER_DIR="$rec_dir" bash "$(dirname "$0")/machine-recorder.sh" "$*" &
recorder=$!
say "machine record: $rec_dir/$(date +%Y-%m-%d).log"
# 18 Nov (his Mac froze at 23:29 under a build plus test games): the run's peak memory, the biggest single program it started
# (Unity's build, usually), printed by time -l as "maximum resident set size" in bytes, then said in MB.
# 21 Nov (bots: a stray bash and tee stayed alive after a run): no tee. The command's own errors go to the terminal through fd 3,
# time's report alone goes to the file; dotnet's helper processes that outlive the run held tee's pipe open, so tee never ended.
/usr/bin/time -l bash -c '"$@" 2>&3' with-lock "$@" 3>&2 2> "$LOCK/time.txt"
status=$?
sleep 1
peak=$(awk '/maximum resident set size/ {print int($1 / 1048576)}' "$LOCK/time.txt" 2>/dev/null)
[ -n "$peak" ] && say "peak memory of one program in this run: ${peak} MB"
say "released (exit $status)"
exit $status
