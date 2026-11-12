#!/usr/bin/env bash
# Is the Mac app alive? Launches it muted in a window, takes a stack sample after a wait, then stops
# it. Never runs beside the player's open game.
# Usage: unity/tools/with-lock.sh unity/tools/app_sample.sh <out folder> <name> <seconds> [app args]
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="$ROOT/unity/build/mac/Hollowtide.app"
out="$1"; name="$2"; wait="$3"; shift 3

if ! bash "$ROOT/tools/one-game.sh"; then echo "sample held"; exit 0; fi
mkdir -p "$out"
caffeinate -u -t 5
# Through open: the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
open -g -n "$APP" --args -mute -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES -logFile "$out/$name.log" "$@"
pid=""
for _ in $(seq 1 60); do
  pid="$(pgrep -n -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide')"
  [ -n "$pid" ] && break
  sleep 0.5
done
[ -z "$pid" ] && { echo "$name: the game did not start"; exit 1; }
caffeinate -d -i -w "$pid" &
sleep "$wait"
if kill -0 "$pid" 2>/dev/null; then
  /usr/bin/sample "$pid" 5 -file "$out/$name-sample.txt" > /dev/null 2>&1
  echo "$(date +%H:%M:%S) $name: alive after ${wait}s, sample in $out/$name-sample.txt, log $(wc -l < "$out/$name.log") lines"
  kill "$pid"
else
  echo "$(date +%H:%M:%S) $name: gone before ${wait}s"
fi
