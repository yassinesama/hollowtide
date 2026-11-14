#!/usr/bin/env bash
# One feel run under one grant: Mac build with its smoke, then each -feelshots run in a window, muted,
# each stopped after 5 minutes if it does not quit by itself. Never runs beside the player's open game.
# Usage: unity/tools/with-lock.sh unity/tools/feel_run.sh <run file> [nobuild]
# nobuild runs on the app already built.
# HOLLOWTIDE_APP=<repo>/unity/build/mac-mono/Hollowtide.app runs the quick (Mono) build; the build step is then make quick-steps.
# Each line of the run file: <log path> <app arguments>
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"

# A window waits for ever on a screen that is off (2026-11-05): wake it, and keep it on during each run.
# The screen stays on from inside the app (KeepAwake.cs, 13 Nov): no caffeinate here, a helper in the terminal's group ending as the game quits locked the kernel.

if [ "${2:-}" != "nobuild" ]; then
echo "$(date +%H:%M:%S) build and smoke"
case "${HOLLOWTIDE_APP:-}" in *mac-mono*) steps=quick-steps ;; *) steps=mac-steps ;; esac
make -C "$ROOT" --no-print-directory "$steps" > "$ROOT/unity/Logs/build-set.log" 2>&1 || { echo "build or swap stopped, see $ROOT/unity/Logs/build-set.log"; tail -3 "$ROOT/unity/Logs/build-set.log" | cut -c1-200; exit 1; }
tail -1 "$ROOT/unity/Logs/build-set.log" | cut -c1-200
fi

echo "$(date +%H:%M:%S) app: ${HOLLOWTIDE_APP:-$ROOT/unity/build/mac/Hollowtide.app}"
while read -r log args; do
  [ -z "$log" ] && continue
  if ! bash "$ROOT/tools/one-game.sh"; then echo "runs held"; exit 0; fi
  mkdir -p "$(dirname "$log")"
  echo "$(date +%H:%M:%S) run: $args"
  # shellcheck disable=SC2086
  "$ROOT/unity/tools/open_game.sh" 300 -mute -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES -logFile "$log" $args > /dev/null 2>&1 < /dev/null
  code=$?
  # 12 Nov: each picture checks its subject is on screen first (LookChecks.CheckSubject); a miss is said here, not found later.
  off="$(grep -c 'subject .* off screen' "$log" 2>/dev/null)"
  echo "$(date +%H:%M:%S) exit $code, $(ls "$(dirname "$log")" | grep -c '\.png$') pictures in $(dirname "$log")$([ "${off:-0}" != 0 ] && echo ", SUBJECT OFF SCREEN in $off")"
done < "$1"
