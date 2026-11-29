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
# 23 Nov (his ask: "quick fixes for the bots so we can iterate quicker"; bots: a headless build and a 1 seed test game sat 10 minutes
# behind learner chunks): a light run. A run started with --light (make bots-build, make bots-quick) may join a turn held only by
# learner chunks, one light run at a time, on the same rule (only when every run waiting ahead of it is a chunk of a learner already
# inside). It is stopped after LIGHT_MAX seconds (300), so light stays light: a build or a short test game, never a sweep.
# 24 Nov (design: five script sessions shared one light place beside the trainer's 5 minute rounds, and their commits starved): up to
# LIGHT_SLOTS light runs at a time (2), still only beside learner chunks.
# 28 Nov (his call: tests before training, FTT-444; the lead's ranks that evening): arrival order inside a rank. A build that goes into
# his game first, then tests and every other run, then proof builds, learner chunks last; see rank_of below. A running chunk is never stopped.
#
# Every heavy run also needs a grant: the file unity/.build-grant, written by shift-game-design
# (first line the session name, second the purpose). Without it the run is refused. The grant is
# moved into the lock when the lock is taken, so it is gone when the run ends, however it ends: one
# grant, one run. Several steps that make one run go under one call (make mac does).
#
# Usage: unity/tools/with-lock.sh [--no-grant] [--pair <name> | --light] <command> [arguments...]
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
    --light) light=1; shift ;;
    *) break ;;
  esac
done
# 23 Nov (74f070ac put the rules test targets under the lock, and a caller that wrapped make sim-on-live-content in with-lock then
# waited for the lock its own parent held, from 20:56, with everyone queued behind): re-entrant for the holder's own command. A run
# whose command was started by a run inside the lock (HT_LOCK_HOLDER, set below) runs at once in that same turn, no ticket, no wait.
if [ -n "${HT_LOCK_HOLDER:-}" ] && [ -f "$LOCK/run-$HT_LOCK_HOLDER" ] && kill -0 "$HT_LOCK_HOLDER" 2>/dev/null; then
  say "already inside the lock turn of process $HT_LOCK_HOLDER: running at once: $*"
  exec "$@"
fi
tag="${pair:+pair:$pair}"; tag="${tag:-solo}"
[ "${light:-0}" = 1 ] && tag="light"
LIGHT_MAX="${LIGHT_MAX:-300}"
LIGHT_SLOTS="${LIGHT_SLOTS:-2}"
if [ "$need_grant" -eq 1 ] && [ ! -f "$GRANT" ] && [ ! -f "$STANDING" ]; then refuse "$*"; fi
# 29 Nov (the Mac froze and restarted: a Unity proof run beside his open game plus tests; the lead's rule): a Unity run (a build, a
# smoke, a proof scene) never goes beside his game, whatever the beside-his-game switch says; only dotnet tests and bots may. It waits
# here, before taking a ticket, until no copy of the game but our own proof apps is running. pass_side.sh refuses one that opens later.
UNITY_RUN='pass_side\.sh|release_build\.sh|final_proof\.sh|final_build\.sh|parade\.sh|mac_smoke\.py|icons\.sh|swap_side\.sh|Unity\.app|-batchmode|make[^|;]* (mac|parade|play|icons|exact|unity-[a-z-]+)( |$)'
# 29 Nov (his rule: "The lock is about building and playing together"): only Unity runs, and what writes into the Unity project
# (make sim-sync), take turns here. Every other run (rules tests, ui-check, live content, bots) starts at once, side by side, never
# behind a build. BUILD_LOCK_DIR (the lock's own test, lock_order_check.sh) keeps every run on its test lock.
if [ -z "${BUILD_LOCK_DIR:-}" ] && ! printf '%s' "$*" | grep -qE "$UNITY_RUN|sim-sync|sim_stamp\.sh"; then
  say "not a Unity run: starts at once, no lock: $*"
  exec "$@"
fi
his_game_open() { ps -Ao comm= | awk '$0 ~ /Hollowtide(UI)?\.app\/Contents\/MacOS\/Hollowtide(UI)?$/ && $0 !~ /\/unity\/build\/mac-side\//' | grep -q .; }
if printf '%s' "$*" | grep -qE "$UNITY_RUN" && his_game_open; then
  say "waiting: his game is open, and a Unity run never goes beside it (29 Nov freeze): $*"
  while his_game_open; do sleep 10; done
  say "his game is closed: going on with: $*"
fi

# owner_alive <pid> <file>: the run that wrote <file> is still alive. 29 Nov (after the Mac restarted, a ticket of 01:21 and the
# mutex named process numbers the Mac had given to unrelated programs at 02:00, and every run hung): a file written before the machine
# booted, or a process that started after its file was written, is a stranger with a reused number, so the file counts as dead.
BOOTED="$(sysctl -n kern.boottime 2>/dev/null | sed -E 's/.*sec = ([0-9]+).*/\1/')"
owner_alive() {
  local p="$1" f="$2" written started
  kill -0 "$p" 2>/dev/null || return 1
  written="$(stat -f %m "$f" 2>/dev/null)" || return 0
  [ -n "$BOOTED" ] && [ "$written" -lt "$BOOTED" ] && return 1
  started="$(LC_ALL=C date -j -f "%a %b %d %T %Y" "$(LC_ALL=C ps -o lstart= -p "$p" | sed 's/^ *//; s/ *$//')" +%s 2>/dev/null)" || return 0
  [ -n "$started" ] && [ "$started" -gt $((written + 1)) ] && return 1
  return 0
}

# The small mutex: taking, joining and leaving the turn happen one at a time, so a run never joins a lock that is being made or
# emptied. Held for a few milliseconds; a mutex whose process is gone is cleared.
mutex_on() {
  local p
  until mkdir "$MUTEX" 2>/dev/null; do
    p="$(cat "$MUTEX/pid" 2>/dev/null)"
    if [ -n "$p" ] && ! owner_alive "$p" "$MUTEX/pid"; then find "$MUTEX" -delete 2>/dev/null; continue; fi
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
    if owner_alive "$p" "$f"; then echo "$p $(awk '{print $1}' "$f")"; else rm -f "$f"; fi
  done
}

# The ticket: arrival second then process number, both zero padded, so the names sort in arrival order. First word inside: the tag.
mkdir -p "$QUEUE"
ticket="$QUEUE/$(printf '%012d-%08d' "$(date +%s)" "$$")"
echo "$tag $(whoami) $$ $(date +%H:%M:%S) $*" > "$ticket"
trap 'rm -f "$ticket"' EXIT

# 28 Nov (his call: tests before training; FTT-444): the queue serves by rank first, arrival second. A waiting run of a better rank
# goes before older runs of a worse one. A running chunk is never stopped: only who enters next changes.
# 28 Nov evening (the lead's decision, after a content commit's tests waited 30 min behind proof builds, which all go through
# pass_side.sh): rank 0 a build that goes into his game (swap_side.sh in the command, or HIS_GAME=1 written in it, as the final build
# does: with-lock.sh env HIS_GAME=1 bash release_build.sh ...); rank 1 every test and every other run (the commit gate's stamps, sim,
# ui, live, bots, the push); rank 2 a proof build or proof scenes (pass_side.sh, release_build.sh, parade.sh, parade_repeat.sh);
# rank 3 a learner chunk (--pair).
HIS_BUILD='swap_side\.sh|HIS_GAME=1'
PROOF='pass_side\.sh|release_build\.sh|parade\.sh|parade_repeat\.sh'
# 28 Nov night (the lead, after a proof batch waited 30 min under a stream of commit tests): a ticket that has waited LOCK_STEP_UP
# seconds (900) moves up one rank, never to rank 0: his game's build is never passed, a proof build gets in within about 15 minutes.
# The age is the ticket file's own time, so every waiter reads the same rank for it.
STEP_UP="${LOCK_STEP_UP:-900}"
rank_of() {   # rank_of <ticket or run file>: 0, 1, 2 or 3
  local r age
  r="$(awk -v his="$HIS_BUILD" -v proof="$PROOF" 'NR == 1 { if ($1 ~ /^pair:/) print 3; else if ($0 ~ his) print 0; else if ($0 ~ proof) print 2; else print 1; exit }' "$1")"
  age=$(( $(date +%s) - $(stat -f %m "$1" 2>/dev/null || date +%s) ))
  [ "${r:-1}" -ge 2 ] && [ "$age" -ge "$STEP_UP" ] && r=$((r - 1))
  echo "${r:-1}"
}
my_rank="$(rank_of "$ticket")"

# The live tickets that go before mine, one tag per line: older ones of my rank or better, and newer ones of a better rank.
# Tickets of runs that are gone are cleared on the way.
ahead_of_me() {
  local t pid r older=1
  my_rank="$(rank_of "$ticket")"   # mine may have stepped up while I waited
  for t in "$QUEUE"/*; do
    [ -e "$t" ] || continue
    if [ "$t" = "$ticket" ]; then older=0; continue; fi
    pid="${t##*-}"; pid=$((10#$pid))
    if ! owner_alive "$pid" "$t"; then rm -f "$t"; continue; fi
    r="$(rank_of "$t")"
    if [ "$r" -lt "$my_rank" ] || { [ "$older" = 1 ] && [ "$r" -eq "$my_rank" ]; }; then awk '{print $1; exit}' "$t"; fi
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
  # A light run: beside learner chunks only, up to LIGHT_SLOTS lights at a time, same rule for who waits ahead.
  [ "$tag" = solo ] && return 1
  local tags_in pairs_in lights_in all_in a
  now_in="$(inside)"
  tags_in="$(echo "$now_in" | awk 'NF {print $2}')"
  all_in=$(echo "$tags_in" | grep -c .)
  pairs_in=$(echo "$tags_in" | grep -c '^pair:')
  lights_in=$(echo "$tags_in" | grep -cx light)
  [ "$all_in" -eq $((pairs_in + lights_in)) ] || return 1          # nobody else shares: a build, a test run, the push
  if [ "$tag" = light ]; then
    [ "$pairs_in" -ge 1 ] && [ "$lights_in" -lt "$LIGHT_SLOTS" ] || return 1
  else
    [ "$pairs_in" -eq 1 ] || return 1
    echo "$tags_in" | grep -qx "$tag" && return 1
  fi
  # A learner never joins past a waiting run of a better rank (28 Nov, FTT-444); a learner chunk waiting for its own learner does not stop me.
  for a in $ahead; do
    case "$a" in pair:*) ;; *) [ "$tag" = light ] || return 1 ;; esac
    echo "$tags_in" | grep -qx "$a" || return 1
  done
  return 0
}

waited=0
free_for=0
# 28 Nov night (the queue stood still 75 min: waiters on an older copy of this script and waiters on the new one each saw the other
# ahead): when the lock has been free LOCK_FREE_FALLBACK seconds (60) while runs said to be ahead of me never took it, they are stuck,
# and I take it. The mutex still lets only one in; a run that is really about to enter does so within its 5 s look.
FREE_FALLBACK="${LOCK_FREE_FALLBACK:-60}"
while true; do
  mutex_on
  if [ ! -d "$LOCK" ] && [ "$free_for" -ge "$FREE_FALLBACK" ] && mkdir "$LOCK" 2>/dev/null; then
    say "the lock stood free ${free_for}s while the runs ahead never took it: taking it"
    echo "$tag $(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/run-$$"
    echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/owner"
    mutex_off
    break
  fi
  if try_enter; then
    echo "$tag $(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/run-$$"
    [ -f "$LOCK/owner" ] || echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/owner"
    mutex_off
    break
  fi
  owner_pid="$(awk '{print $2}' "$LOCK/owner" 2>/dev/null)"
  if [ -d "$LOCK" ] && [ -z "$(inside)" ] && [ -n "$owner_pid" ] && ! owner_alive "$owner_pid" "$LOCK/owner"; then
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
    ahead=$(ahead_of_me | grep -c .)
    say "waiting, held by $(cat "$LOCK/owner" 2>/dev/null), $ahead waiting ahead of this run"
  fi
  if [ -d "$LOCK" ]; then free_for=0; else free_for=$((free_for + 5)); fi
  sleep 5
  waited=$((waited + 5))
  # 23 Nov (a bots commit held git's index for minutes: its pre-commit's bots-test waited here behind a Unity build, and every
  # session's commit was blocked meanwhile). LOCK_MAX_WAIT=<seconds>: give up after that long in the queue, exit 75, so a commit gate
  # refuses ("commit again after the build") instead of holding the index for a whole build.
  if [ -n "${LOCK_MAX_WAIT:-}" ] && [ "$waited" -ge "$LOCK_MAX_WAIT" ]; then
    rm -f "$ticket"
    say "gave up waiting after ${waited}s (LOCK_MAX_WAIT): held by $(cat "$LOCK/owner" 2>/dev/null | cut -c1-120)"
    exit 75
  fi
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
case "$tag" in
  solo) say "taken for: $*" ;;
  light) say "taken (light, may run beside learner chunks, stopped after ${LIGHT_MAX}s) for: $*" ;;
  *) say "taken ($tag, may share with the other learner) for: $*" ;;
esac
# 18 Nov: the Mac's state every 5 s for the whole run (machine-recorder.sh stops when this script ends, and is stopped by the
# EXIT trap above). 23 Nov: started as a plain command, never as "test && command &": that form forks a copy of this script that
# waits on the recorder while the recorder watches that copy, so the pair never ended and held the caller's pipe open for hours.
# The recorder is told this script's process number (HT_RECORDER_WATCH) instead of guessing it from its parent.
# Under BUILD_LOCK_DIR (tests) it writes to that folder, so lock_order_check.sh checks it stops too.
rec_dir="$HOME/Library/Logs/hollowtide/machine"
[ -n "${BUILD_LOCK_DIR:-}" ] && rec_dir="$BUILD_LOCK_DIR/machine"
HT_RECORDER_WATCH=$$ HT_RECORDER_DIR="$rec_dir" bash "$(dirname "$0")/machine-recorder.sh" "$*" &
recorder=$!
export HT_LOCK_HOLDER=$$   # what this run starts is inside this turn (the re-entrant check at the top)
say "machine record: $rec_dir/$(date +%Y-%m-%d).log"
# 18 Nov (his Mac froze at 23:29 under a build plus test games): the run's peak memory, the biggest single program it started
# (Unity's build, usually), printed by time -l as "maximum resident set size" in bytes, then said in MB.
# 21 Nov (bots: a stray bash and tee stayed alive after a run): no tee. The command's own errors go to the terminal through fd 3,
# time's report alone goes to the file; dotnet's helper processes that outlive the run held tee's pipe open, so tee never ended.
if [ "$tag" != light ]; then
  /usr/bin/time -l bash -c '"$@" 2>&3' with-lock "$@" 3>&2 2> "$LOCK/time-$$.txt"
  status=$?
else
  # A light run is timed: it runs in the background, a watchdog stops its whole tree after LIGHT_MAX seconds. The watchdog's
  # output is closed (a sleeping child holding the caller's pipe is the 23 Nov hang), and it is stopped with its sleep when the run ends.
  kill_tree() { local c; for c in $(pgrep -P "$1"); do kill_tree "$c"; done; kill -TERM "$1" 2>/dev/null; }
  /usr/bin/time -l bash -c '"$@" 2>&3' with-lock "$@" 3>&2 2> "$LOCK/time-$$.txt" &
  cmd=$!
  trap 'kill_tree "$cmd"; exit 143' TERM INT HUP
  ( exec > /dev/null 2>&1 < /dev/null; sleep "$LIGHT_MAX"; touch "$LOCK/light-over-$$"; kill_tree "$cmd" ) &
  dog=$!
  wait "$cmd"
  status=$?
  pkill -P "$dog" 2>/dev/null; kill "$dog" 2>/dev/null
  [ -f "$LOCK/light-over-$$" ] && say "light run stopped after ${LIGHT_MAX}s: light is for a bot build or a short test game"
fi
sleep 1
peak=$(awk '/maximum resident set size/ {print int($1 / 1048576)}' "$LOCK/time-$$.txt" 2>/dev/null)
[ -n "$peak" ] && say "peak memory of one program in this run: ${peak} MB"
say "released (exit $status)"
exit $status
