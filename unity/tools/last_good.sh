#!/bin/bash
# The last app that passed its smoke test (16 Nov, design: a red build must never be the one he launches).
#
# A build folder (unity/build/mac-mono or unity/build/mac) holds Hollowtide.app and, once its smoke passed,
# smoke-passed.txt: the app's program file time and when it passed. A stamp whose time does not match the program
# is stale (the app was rebuilt since) and counts as not passed.
#
#   last_good.sh keep <build folder>    before a build: an app that passed is moved to unity/build/last-good (one copy,
#                                       the old one replaced); an app that did not pass is left for the build to replace
#   last_good.sh passed <build folder>  after a green smoke: writes the stamp
#   last_good.sh play <build folder>... opens the newest app that passed among these folders and last-good; none: says so
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
GOOD="$ROOT/unity/build/last-good"

exe_time() { stat -f %m "$1/Hollowtide.app/Contents/MacOS/Hollowtide" 2>/dev/null; }

passed() {   # 0 when the folder's app has a stamp matching its program
  local t; t="$(exe_time "$1")" || return 1
  [ -n "$t" ] && [ -f "$1/smoke-passed.txt" ] && [ "$(head -1 "$1/smoke-passed.txt")" = "$t" ]
}

case "${1:-}" in
  keep)
    dir="$2"
    if passed "$dir"; then
      if [ -d "$GOOD" ]; then find "$GOOD" -delete; fi   # one copy only: the older good app is gone for real, not to the Trash
      mkdir -p "$GOOD"
      mv "$dir/Hollowtide.app" "$GOOD/Hollowtide.app"
      mv "$dir/smoke-passed.txt" "$GOOD/smoke-passed.txt"
      echo "last good: kept the app that passed ($(tail -1 "$GOOD/smoke-passed.txt")) in $GOOD"
    else
      rm -f "$dir/smoke-passed.txt"
      echo "last good: the app in $dir did not pass its smoke, not kept (last good stays $( [ -f "$GOOD/smoke-passed.txt" ] && tail -1 "$GOOD/smoke-passed.txt" || echo none))"
    fi
    ;;
  passed)
    dir="$2"
    t="$(exe_time "$dir")" || { echo "last good: no app in $dir"; exit 1; }
    tier="${3:-full}"   # 18 Nov: "quick" (the default pass, Parade.QuickScene) or "full" (every scene)
    printf '%s\n%s passed its %s smoke %s, sources %s\n' "$t" "$(basename "$dir")" "$tier" "$(date '+%d %b %H:%M')" "$(cat "$dir/Hollowtide.app/Contents/built-from.txt" 2>/dev/null || echo "HEAD $(git -C "$ROOT" rev-parse --short HEAD) (no built-from.txt)")" > "$dir/smoke-passed.txt"
    echo "last good: $(tail -1 "$dir/smoke-passed.txt")"
    ;;
  play)
    shift
    best=""; bestT=0
    for dir in "$@" "$GOOD"; do
      passed "$dir" || continue
      t="$(exe_time "$dir")"
      if [ "$t" -gt "$bestT" ]; then best="$dir"; bestT="$t"; fi
    done
    if [ -z "$best" ]; then echo "no build that passed its smoke test: not opening a red build"; exit 2; fi
    echo "opening the newest build that passed: $(tail -1 "$best/smoke-passed.txt")"
    # PLAY_ARGS="-map maps/abbey" passes arguments to the game (make play-abbey)
    if [ -n "${PLAY_ARGS:-}" ]; then open -n "$best/Hollowtide.app" --args $PLAY_ARGS; else open -n "$best/Hollowtide.app"; fi
    ;;
  *) echo "usage: last_good.sh keep|passed|play <build folder>..."; exit 2 ;;
esac
