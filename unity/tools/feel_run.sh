#!/usr/bin/env bash
# One feel run under one grant: Mac build with its smoke, then each -feelshots run in a window, muted,
# each stopped after 5 minutes if it does not quit by itself. Never runs beside the player's open game.
# Usage: unity/tools/with-lock.sh unity/tools/feel_run.sh <run file> [nobuild]
# nobuild runs on the app already built.
# Each line of the run file: <log path> <app arguments>
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="$ROOT/unity/build/mac/Hollowtide.app/Contents/MacOS/Hollowtide"

# A window waits for ever on a screen that is off (2026-11-05): wake it, and keep it on during each run.
caffeinate -u -t 5

if [ "${2:-}" != "nobuild" ]; then
echo "$(date +%H:%M:%S) build and smoke"
make -C "$ROOT" --no-print-directory mac-steps > "$ROOT/unity/Logs/build-set.log" 2>&1 || { echo "build or swap stopped, see $ROOT/unity/Logs/build-set.log"; tail -3 "$ROOT/unity/Logs/build-set.log" | cut -c1-200; exit 1; }
tail -1 "$ROOT/unity/Logs/build-set.log" | cut -c1-200
fi

while read -r log args; do
  [ -z "$log" ] && continue
  if pgrep -f "Hollowtide.ap[p]/Contents/MacOS" > /dev/null; then echo "the game is open, runs held"; exit 0; fi
  mkdir -p "$(dirname "$log")"
  echo "$(date +%H:%M:%S) run: $args"
  # shellcheck disable=SC2086
  caffeinate -d -i perl -e 'alarm 300; exec @ARGV' "$APP" -mute -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES -logFile "$log" $args > /dev/null 2>&1 < /dev/null
  code=$?
  echo "$(date +%H:%M:%S) exit $code, $(ls "$(dirname "$log")" | grep -c '\.png$') pictures in $(dirname "$log")"
done < "$1"
