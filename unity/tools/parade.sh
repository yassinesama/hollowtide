#!/usr/bin/env bash
# make parade (12 Nov): the headless check. Plays each scene in the built Mac app with no window and no graphics
# (-batchmode -nographics -parade <scene> -map <test map>), one after another, and reads each log's check lines.
# Nobody looks at a picture. Exit 1 when any check failed or a scene never finished.
# Usage: unity/tools/with-lock.sh bash unity/tools/parade.sh [scene ...]   (default: every scene)
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="$ROOT/unity/build/mac/Hollowtide.app"
OUT="$ROOT/unity/Logs/parade"
LIMIT=90
mkdir -p "$OUT"

map_of() {
  case "$1" in
    hero) echo maps/valley ;;
    legs|bodies|feel|picks|idle|units|guided|play|replay|nightframe|film) echo maps/test-flat-arena ;;
    shots|cliffmelee) echo maps/test-cliff-ramp ;;
    fire) echo maps/test-walled-ring ;;
    lake) echo maps/test-frozen-lake ;;
    *) echo "" ;;
  esac
}

# The player's window size (12 Nov, the blurry launch): Unity keeps it in the app's preferences; a scripted run must leave it
# as it found it. Read before the parade and compared after.
window_keys() {
  for k in "Screenmanager Resolution Width" "Screenmanager Resolution Height" "Screenmanager Fullscreen mode" "Screenmanager Resolution Use Native"; do
    printf '%s=%s;' "$k" "$(defaults read com.hollowtide.game "$k" 2>/dev/null || echo none)"
  done
}
keys_before="$(window_keys)"

scenes="${*:-feel hero legs bodies units picks idle shots cliffmelee fire lake guided play replay}"
bad=0
start=$SECONDS
for scene in $scenes; do
  if ! bash "$ROOT/tools/one-game.sh"; then echo "parade held (a game is open)"; exit 2; fi
  map="$(map_of "$scene")"
  [ -z "$map" ] && { echo "parade: no scene $scene"; bad=1; continue; }
  log="$OUT/$scene.log"
  rm -f "$log"
  t0=$SECONDS
  # Through open: the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
  open -g -n "$APP" --args -batchmode -nographics -mute -ApplePersistenceIgnoreState YES -logFile "$log" -map "$map" -parade "$scene"
  pid=""
  for _ in $(seq 1 60); do
    pid="$(pgrep -n -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide')"
    [ -n "$pid" ] && break
    sleep 0.5
  done
  if [ -z "$pid" ]; then echo "parade $scene: the game did not start"; bad=1; continue; fi
  limit=$LIMIT; { [ "$scene" = hero ] || [ "$scene" = units ] || [ "$scene" = replay ] || [ "$scene" = nightframe ]; } && limit=150   # the hero walks to a wood and a quarry on the big valley map
  ends=$((SECONDS + limit))
  while kill -0 "$pid" 2>/dev/null; do
    if [ "$SECONDS" -ge "$ends" ]; then kill "$pid"; echo "parade $scene: stopped after ${limit}s"; bad=1; break; fi
    sleep 0.5
  done
  # A stopped copy takes a moment to close: wait for it, so the next scene never finds two games (third run, 12 Nov).
  for _ in $(seq 1 20); do kill -0 "$pid" 2>/dev/null || break; sleep 0.5; done
  kill -0 "$pid" 2>/dev/null && kill -9 "$pid"
  grep -h "^parade $scene " "$log" 2>/dev/null | cut -c1-220
  last="$(grep -h "^parade $scene: [0-9]* checks" "$log" 2>/dev/null | tail -1)"
  if [ -z "$last" ]; then echo "parade $scene: never finished, log $log"; bad=1
  elif ! echo "$last" | grep -q ", 0 failed"; then bad=1; fi
  echo "parade $scene: $((SECONDS - t0)) s"
done
keys_after="$(window_keys)"
if [ "$keys_before" = "$keys_after" ]; then echo "parade window keys: ok, the player's window size is unchanged"
else echo "parade window keys: FAIL, before $keys_before after $keys_after"; bad=1; fi
echo "parade: $((SECONDS - start)) s in all, $([ "$bad" = 0 ] && echo passed || echo FAILED), logs in $OUT"
exit "$bad"
