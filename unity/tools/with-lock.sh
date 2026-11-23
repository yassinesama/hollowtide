#!/usr/bin/env bash
# Runs a command while holding the Unity build lock (CONTRACT.md section 7b2), so two sessions never
# run Unity on the same project or write the same app at once. The lock is a directory: making it
# either works (we hold it) or fails (someone else does, so wait). It is removed when the last run
# inside it ends, even on failure. A lock older than 30 minutes with no owner is treated as left over and taken.
#
# 23 Nov (design: bots held the lock back to back from 01:53 to 03:10 while the learner waited from 23:53): the lock serves in
# arrival order. A run that has to wait leaves a ticket in unity/.build-queue (its arrival second and its process number); the lock
# goes to the oldest ticket whose run is still alive, so a run that ends and asks again queues behind whoever was already waiting.
# A ticket whose run is gone is cleared by the next waiter. unity/tools/lock_order_check.sh proves the order (make lock-check).
#
# 23 Nov (his decision, docs/DESIGN.md: "use the 12 cores ... 6 each"): a shared turn. A run started with --pair <name> (the two
# learners: make learner-chunk is "learner", make concept-learner-chunk is "concept-learner") may join a turn held by exactly one
# run of ANOTHER pair name, so one chunk of each learner runs side by side. It joins only when no run that cannot join (a build, a
# rules test run, a bot run, the push check, a chunk of a learner already inside) waits ahead of it; such a run gets the lock as soon
# as the turn is empty, so the learners never starve anyone. Everything else is one run at a time, as before. While anyone is in the
# turn the lock directory exists; each run inside has a file run-<process> in it, and the last one out removes the lock.
#
# Every heavy run also needs a grant: the file unity/.build-grant, written by shift-game-design
# (first line the session name, second the purpose). Without it the run is refused. The grant is
# moved into the lock when the lock is taken, so it is gone when the run ends, however it ends: one
# grant, one run. Several steps that make one run go under one call (make mac does).
#
# Usage: unity/tools/with-lock.sh [--no-grant] [--pair <name>] <command> [arguments...]
# --no-grant holds the lock only, for what starts no Unity work: the upload after a web build, and
# Yassine's own make play.
# BUILD_LOCK_DIR (tests only): a folder holding the lock and the queue instead of unity/.
set -uo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
BASE="${BUILD_LOCK_DIR:-$HERE}"
LOCK="$BASE/.build-lock"
QUEUE="$BASE/.build-queue"
MUTEX="$BASE/.build-lock-mutex"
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
pair=""
while [ $# -gt 0 ]; do
  case "$1" in
    --no-grant) need_grant=0; shift ;;
    --pair) pair="${2:-}"; shift 2 ;;
    *) break ;;
  esac
done
tag="${pair:+pair:$pair}"; tag="${tag:-solo}"
if [ "$need_grant" -eq 1 ] && [ ! -f "$GRANT" ] && [ ! -f "$STANDING" ]; then refuse "$*"; fi

# The small mutex: taking, joining and leaving the turn happen one at a time, so a run never joins a lock that is being made or
# emptied. Held for a few milliseconds; a mutex whose process is gone is cleared.
mutex_on() {
  local p
  until mkdir "$MUTEX" 2>/dev/null; do
    p="$(cat "$MUTEX/pid" 2>/dev/null)"
    if [ -n "$p" ] && ! kill -0 "$p" 2>/dev/null; then find "$MUTEX" -delete 2>/dev/null; continue; fi
    if [ -z "$p" ] && [ -n "$(find "$MUTEX" -maxdepth 0 -mmin +1 2>/dev/null)" ]; then find "$MUTEX" -delete 2>/dev/null; continue; fi
    sleep 0.1
  done
  echo $$ > "$MUTEX/pid"
}
mutex_off() { find "$MUTEX" -delete 2>/dev/null; }

# The runs in the turn now, one line each: "<process> <tag>"; runs that are gone are cleared on the way.
inside() {
  local f p
  for f in "$LOCK"/run-*; do
    [ -e "$f" ] || continue
    p="${f##*/run-}"
    if kill -0 "$p" 2>/dev/null; then echo "$p $(awk '{print $1}' "$f")"; else rm -f "$f"; fi
  done
}

# The ticket: arrival second then process number, both zero padded, so the names sort in arrival order. First word inside: the tag.
mkdir -p "$QUEUE"
ticket="$QUEUE/$(printf '%012d-%08d' "$(date +%s)" "$$")"
echo "$tag $(whoami) $$ $(date +%H:%M:%S) $*" > "$ticket"
trap 'rm -f "$ticket"' EXIT

# Older live tickets than mine, one tag per line. Tickets of runs that are gone are cleared on the way.
ahead_of_me() {
  local t pid
  for t in "$QUEUE"/*; do
    [ -e "$t" ] || continue
    [ "$t" = "$ticket" ] && return 0
    pid="${t##*-}"; pid=$((10#$pid))
    if kill -0 "$pid" 2>/dev/null; then awk '{print $1; exit}' "$t"; else rm -f "$t"; fi
  done
}

# Try once to enter, under the mutex. Prints nothing; exit 0 when in.
try_enter() {
  local ahead now_in
  ahead="$(ahead_of_me)"
  if [ ! -d "$LOCK" ]; then
    [ -n "$ahead" ] && return 1                                  # not my turn: someone older waits
    mkdir "$LOCK" 2>/dev/null || return 1
    return 0
  fi
  # A shared turn: only a pair run, only beside exactly one run of another pair name, and only when every run waiting ahead
  # of me is a chunk of a learner already inside (it waits for its own learner's chunk to end, not for me).
  [ "$tag" = solo ] && return 1
  now_in="$(inside)"
  [ "$(echo "$now_in" | grep -c .)" -eq 1 ] || return 1
  case "$(echo "$now_in" | awk '{print $2}')" in pair:*) ;; *) return 1 ;; esac
  [ "$(echo "$now_in" | awk '{print $2}')" = "$tag" ] && return 1
  local a
  for a in $ahead; do echo "$now_in" | awk '{print $2}' | grep -qx "$a" || return 1; done
  return 0
}

waited=0
while true; do
  mutex_on
  if try_enter; then
    echo "$tag $(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/run-$$"
    [ -f "$LOCK/owner" ] || echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/owner"
    mutex_off
    break
  fi
  owner_pid="$(awk '{print $2}' "$LOCK/owner" 2>/dev/null)"
  if [ -d "$LOCK" ] && [ -z "$(inside)" ] && [ -n "$owner_pid" ] && ! kill -0 "$owner_pid" 2>/dev/null; then
    say "the run holding the lock is gone (process $owner_pid), taking it over"
    find "$LOCK" -delete
    mutex_off
    continue
  fi
  # 21 Nov: only a lock with no live owner is taken by age (a bot run may hold it for an hour; its owner is alive, so it waits).
  if [ -z "$owner_pid" ] && [ -z "$(inside)" ] && [ -d "$LOCK" ] && [ -n "$(find "$LOCK" -maxdepth 0 -mmin +30 2>/dev/null)" ]; then
    say "lock older than 30 minutes, taking it over ($(cat "$LOCK/owner" 2>/dev/null))"
    find "$LOCK" -delete
    mutex_off
    continue
  fi
  mutex_off
  if [ $((waited % 30)) -eq 0 ]; then
    ahead=0; for t in "$QUEUE"/*; do [ "$t" = "$ticket" ] && break; [ -e "$t" ] && ahead=$((ahead + 1)); done
    say "waiting, held by $(cat "$LOCK/owner" 2>/dev/null), $ahead waiting ahead of this run"
  fi
  sleep 5
  waited=$((waited + 5))
done
rm -f "$ticket"

# Leaving: my run file goes; the last one out removes the lock; if I was named owner and someone stays, they become the owner.
leave() {
  mutex_on
  rm -f "$LOCK/run-$$"
  local rest
  rest="$(inside)"
  if [ -z "$rest" ]; then
    find "$LOCK" -delete 2>/dev/null
  elif [ "$(awk '{print $2}' "$LOCK/owner" 2>/dev/null)" = "$$" ]; then
    cut -d' ' -f2- "$LOCK/run-$(echo "$rest" | head -1 | awk '{print $1}')" > "$LOCK/owner" 2>/dev/null
  fi
  mutex_off
}
recorder=""
trap '[ -n "$recorder" ] && kill "$recorder" 2>/dev/null; leave' EXIT
trap 'exit 143' TERM INT HUP
if [ "$need_grant" -eq 1 ]; then
  # The grant may have gone while this run waited for the lock; mv lets only one run have it.
  mv "$GRANT" "$LOCK/grant-$$" 2>/dev/null || cp "$STANDING" "$LOCK/grant-$$" 2>/dev/null || refuse "$*"
  say "grant: $(tr '\n' ' ' < "$LOCK/grant-$$")"
fi
if [ "$tag" = solo ]; then say "taken for: $*"; else say "taken ($tag, may share with the other learner) for: $*"; fi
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
/usr/bin/time -l bash -c '"$@" 2>&3' with-lock "$@" 3>&2 2> "$LOCK/time-$$.txt"
status=$?
sleep 1
peak=$(awk '/maximum resident set size/ {print int($1 / 1048576)}' "$LOCK/time-$$.txt" 2>/dev/null)
[ -n "$peak" ] && say "peak memory of one program in this run: ${peak} MB"
say "released (exit $status)"
exit $status
