#!/usr/bin/env bash
# How long the built app takes from launch to its first sim run (13 Nov, the IL2CPP switch): opened hidden with no window and no
# graphics, timed until the log says "sim started", then closed. The menu run behind the start screen counts as the first run.
# Usage: unity/tools/with-lock.sh bash unity/tools/launch_time.sh [app]
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# The player's window settings back as they were when this run ends (window_keys.sh, 13 Nov).
winkeys="$(mktemp -t hollowtide-winkeys)"; bash "$ROOT/unity/tools/window_keys.sh" save "$winkeys"
trap 'bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"' EXIT
APP="${1:-$ROOT/unity/build/mac/Hollowtide.app}"
log="$ROOT/unity/Logs/launch-time.log"; rm -f "$log"
if ! bash "$ROOT/tools/one-game.sh"; then echo "launch time held (a game is open)"; exit 2; fi
t0=$(python3 -c 'import time; print(time.time())')
open -g -n "$APP" --args -batchmode -nographics -mute -ApplePersistenceIgnoreState YES -logFile "$log"
until grep -q "sim started" "$log" 2>/dev/null; do sleep 0.05; done
t1=$(python3 -c 'import time; print(time.time())')
pid="$(pgrep -n -f "Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide.*launch-time.log")"
kill "$pid" 2>/dev/null
# Wait until the copy has really gone, so the next run never finds two games.
for _ in $(seq 1 40); do kill -0 "$pid" 2>/dev/null || break; sleep 0.25; done
kill -0 "$pid" 2>/dev/null && kill -9 "$pid"
python3 -c "print(f'launch to first sim run: {$t1 - $t0:.2f} s ($(basename "$(dirname "$(dirname "$APP")")"))')"
