#!/usr/bin/env bash
# Records one bot game for the replay viewer (13 Nov): the built Mac app plays shift-sim's bot with no window and no sound,
# writes replays/<id>/ in the app's data folder, and quits. Same sim and options as the viewer, so the replay is exact.
# Usage: unity/tools/with-lock.sh bash unity/tools/botrun.sh <personality> <seed> <map> [id] [why]
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# BOTRUN_APP picks another build of the app (the IL2CPP one: unity/build/mac-il2cpp/Hollowtide.app); the Mono app by default.
APP="${BOTRUN_APP:-$ROOT/unity/build/mac/Hollowtide.app}"
personality="${1:?personality}"; seed="${2:?seed}"; map="${3:?map}"; id="${4:-}"; why="${5:-}"
mkdir -p "$ROOT/unity/Logs/botrun"
log="$ROOT/unity/Logs/botrun/${id:-$personality-$seed}.log"
rm -f "$log"
# A batch checks once for an open game and then runs several recordings side by side (BOTRUN_BATCH=1).
if [ -z "${BOTRUN_BATCH:-}" ] && ! bash "$ROOT/tools/one-game.sh"; then echo "botrun held (a game is open)"; exit 2; fi
# In a batch, wait while the Mac is short of memory (design 13 Nov: watch memory, fewer copies if it strains): under 20% free,
# this copy waits, so the batch runs fewer side by side by itself.
if [ -n "${BOTRUN_BATCH:-}" ]; then
  for _ in $(seq 1 600); do
    free="$(memory_pressure -Q 2>/dev/null | sed -n 's/.*free percentage: \([0-9]*\)%.*/\1/p')"
    [ -z "$free" ] || [ "$free" -ge 20 ] && break
    [ "${waited:-}" = "" ] && echo "botrun: $id waits, memory $free% free" >&2 && waited=1
    sleep 5
  done
fi
args=(-batchmode -nographics -mute -ApplePersistenceIgnoreState YES -logFile "$log" -map "$map" -botrun "$personality" -seed "$seed")
[ -n "$id" ] && args+=(-out "$id")
[ -n "$why" ] && args+=(-why "$why")
# Through open: the game sits in its own process group, never the terminal's.
# MONO_ENV_OPTIONS reaches the app only through open's --env (13 Nov, sim's float test: --optimize=float32).
envs=()
[ -n "${MONO_ENV_OPTIONS:-}" ] && envs+=(--env "MONO_ENV_OPTIONS=$MONO_ENV_OPTIONS")
open -g -n ${envs[@]+"${envs[@]}"} "$APP" --args "${args[@]}"
pid=""
# Found by its own log file, so several recordings side by side never mix up their copies.
for _ in $(seq 1 60); do pid="$(pgrep -n -f "Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide.*$(basename "$log")")"; [ -n "$pid" ] && break; sleep 0.5; done
[ -z "$pid" ] && { echo "botrun: the game did not start"; exit 1; }
start=$SECONDS
while kill -0 "$pid" 2>/dev/null; do
  if [ $((SECONDS - start)) -ge 1800 ]; then kill "$pid"; echo "botrun: stopped after 1800 s"; exit 1; fi
  sleep 1
done
line="$(grep -h "^botrun:" "$log" | tail -1)"
[ -z "$line" ] && { echo "botrun: no result line, log $log"; grep -h "botrun failed\|Exception" "$log" | head -5; exit 1; }
echo "$line"
echo "botrun: $((SECONDS - start)) s, log $log"
