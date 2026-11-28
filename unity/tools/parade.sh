#!/usr/bin/env bash
# make parade (12 Nov): the headless check. Plays each scene in the built Mac app with no window and no graphics
# (-batchmode -nographics -parade <scene> -map <test map>), one after another, and reads each log's check lines.
# Nobody looks at a picture. Exit 1 when any check failed or a scene never finished.
# Usage: unity/tools/with-lock.sh bash unity/tools/parade.sh [scene ...]   (default: every scene)
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# The player's window settings back as they were when this run ends (window_keys.sh, 13 Nov).
winkeys="$(mktemp -t hollowtide-winkeys)"; bash "$ROOT/unity/tools/window_keys.sh" save "$winkeys"
trap 'bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"' EXIT
# PARADE_APP picks another build (the IL2CPP one); the Mono app by default.
APP="${PARADE_APP:-$ROOT/unity/build/mac/Hollowtide.app}"
OUT="$ROOT/unity/Logs/parade"
LIMIT=90
mkdir -p "$OUT"

# THE SCENE TABLE is not kept here any more (28 Nov, card parade-registry): each proof scene registers itself with ONE line in its own file,
# Parade.<Name>.cs, naming its map, window, front and limit; unity/tools/parade_registry.py says what each word means and prints the table
# below. A scene that needs more than its row (extra launch words, a folder copied first) has unity/tools/parade-scenes/<scene>.sh, read
# in the loop. A scene with no registration is refused.
SCENES="$(python3 -I "$ROOT/unity/tools/parade_registry.py" table)"
# scene_row <scene>: prints "map window front limit" of its line, nothing when it has none.
scene_row() {
  local name map win front limit rest
  while read -r name map win front limit rest; do
    [ -z "$name" ] && continue
    case "$1" in $name) [ "${map#*\*}" != "$map" ] && map="${map%%\**}${1#${name%\*}}${map#*\*}"; echo "$map $win $front $limit"; return ;; esac
  done <<< "$SCENES"
}

# The player's window size (12 Nov, the blurry launch): Unity keeps it in the app's preferences; a scripted run must leave it
# as it found it. Read before the parade and compared after.
window_keys() {
  for k in "Screenmanager Resolution Width" "Screenmanager Resolution Height" "Screenmanager Fullscreen mode" "Screenmanager Resolution Use Native"; do
    printf '%s=%s;' "$k" "$(defaults read com.hollowtide.game "$k" 2>/dev/null || echo none)"
  done
}
keys_before="$(window_keys)"

front="$(osascript -e 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true' 2>/dev/null)"
scenes="${*:-feel hero legs bodies units picks idle shots cliffmelee fire lake guided play replay}"
bad=0
start=$SECONDS
# 28 Nov evening (his order: runs go on while he plays): with the switch on (tools/beside_his_game.sh) a proof copy may start while
# his game is open, so it always gets a data folder of its own: it never writes his saves, replays or run logs.
if [ -z "${PARADE_DATADIR:-}" ] && bash "$ROOT/tools/beside_his_game.sh" 2> /dev/null; then PARADE_DATADIR="$ROOT/unity/Logs/parade-data"; fi
for scene in $scenes; do
  if [ "${PARADE_DRY:-0}" != 1 ] && ! bash "$ROOT/tools/one-game.sh"; then echo "parade held (a game is open)"; exit 2; fi
  read -r map win front_back limit <<< "$(scene_row "$scene")"
  [ -z "$map" ] && { echo "parade: no scene $scene"; bad=1; continue; }
  log="$OUT/$scene.log"
  [ "${PARADE_DRY:-0}" = 1 ] || rm -f "$log"
  t0=$SECONDS
  # Through open: the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
  # A "small" scene needs a real window (edges draws pictures, screen reads macOS's sizes): 960 x 540, behind the others, never fullscreen.
  look=(-batchmode -nographics); [ "$win" = small ] && look=(-screen-width 960 -screen-height 540 -screen-fullscreen 0)
  # 20 Nov: a scene whose function in Parade.cs takes pictures (Photo, PhotoAround, CaptureScreenshot) gets the standard proof window
  # whatever the lists above say; with no graphics every picture fails (wallheights and rampall did).
  fn=$(python3 -I "$ROOT/unity/tools/parade_registry.py" function "$scene")
  # 21 Nov: also through the coroutines it starts or waits on (sinking took its pictures in its watcher and ran with no graphics).
  if [ -n "$fn" ] && python3 -I "$ROOT/unity/tools/takes_pictures.py" "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs" "$fn"; then
    case " ${look[*]} " in *" -nographics "*) look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}) ;; esac
  fi
  # HEADLESS=1 (he is away: no game window on his screen): every scene without a window; the picture checks are skipped inside.
  [ "${HEADLESS:-0}" = 1 ] && look=(-batchmode -nographics)
  # FULLTEST=1 (nobody at the Mac): the screen scene also goes fullscreen and back out (it covers the whole screen for seconds).
  [ "$win" = proof ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$win" = video ] && look=(-screen-width 1280 -screen-height 720 -screen-fullscreen 0 -fps 60)
  # A scene with more than its row has unity/tools/parade-scenes/<scene>.sh: it may set extra and change look or map (the extra words start empty).
  extra=(); [ -f "$ROOT/unity/tools/parade-scenes/$scene.sh" ] && . "$ROOT/unity/tools/parade-scenes/$scene.sh"
  # PARADE_SWITCH (14 Nov): one more -switch for this run, so a picture can be taken with a pass off (crowdvat=0, ssao=0).
  [ -n "${PARADE_SWITCH:-}" ] && extra+=(-switch "$PARADE_SWITCH")
  # filmshot (22 Nov, card enemy-stuck): PARADE_FILMSHOT is "<film id>:<t tick | n night | all>:<kind words>"; PARADE_DATADIR gives the run
  # a data folder of its own (its films/ read instead of his Replays, its saves and logs kept there too).
  [ -n "${PARADE_FILMSHOT:-}" ] && extra+=(-filmshot "$PARADE_FILMSHOT")
  [ -n "${PARADE_DATADIR:-}" ] && extra+=(-datadir "$PARADE_DATADIR")
  # PARADE_DRY=1 (28 Nov, card parade-registry): print what each scene would be launched with and start nothing (needs no free lock, no game).
  if [ "${PARADE_DRY:-0}" = 1 ]; then echo "parade dry $scene: map=$map window=$win front=$front_back limit=$limit function=$fn launch=${look[*]} ${extra[*]:-}"; continue; fi
  # 23 Nov 21:15 (arrowcliff "never finished" after 1 s while its own log showed 5 checks passed): the game is the copy that was NOT
  # running before this open, never simply the newest Hollowtide process, which could be the smoke's copy still closing.
  before=" $(pgrep -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide' | tr '\n' ' ') "
  open -g -n "$APP" --args "${look[@]}" -mute -ApplePersistenceIgnoreState YES -logFile "$log" -map "$map" -parade "$scene" ${extra[@]+"${extra[@]}"}
  pid=""
  for _ in $(seq 1 60); do
    pid=""
    for p in $(pgrep -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide'); do case "$before" in *" $p "*) ;; *) pid="$p" ;; esac; done
    [ -n "$pid" ] && break
    sleep 0.5
  done
  if [ -z "$pid" ]; then echo "parade $scene: the game did not start"; bad=1; continue; fi
  [ "$limit" = - ] && limit=$LIMIT
  # 20 Nov: a scene may declare its own limit with a comment in its function in Parade.cs: "// parade limit: <seconds>" (rampall
  # places every building kind and needs more than 90 s; a list here was the only way, and its author could not know it).
  # 27 Nov (FTT-392): the scene functions live in Parade.<Name>.cs, so every Parade*.cs is read.
  if [ -n "${fn:-}" ]; then own=$(awk -v f="IEnumerator $fn(" 'FNR == 1 { on = 0 } index($0, f) { on = 1; next } on && /^        IEnumerator / { exit } on && match($0, /parade limit: [0-9]+/) { print substr($0, RSTART + 14, RLENGTH - 14); exit }' "$ROOT"/unity/Assets/Hollowtide/World/Game/Parade*.cs); [ -n "$own" ] && limit=$own; fi
  ends=$((SECONDS + limit))
  while kill -0 "$pid" 2>/dev/null; do
    if [ "$SECONDS" -ge "$ends" ]; then kill "$pid"; echo "parade $scene: stopped after ${limit}s"; bad=1; break; fi
    # A scene with a real window (front in the table): if Unity brings itself to the front, the app that was in front gets it straight back.
    if [ "$front_back" = front ] && [ -n "$front" ]; then
      now="$(osascript -e 'tell application "System Events" to get the unix id of first process whose frontmost is true' 2>/dev/null)"
      [ "$now" = "$pid" ] && osascript -e "tell application id \"$front\" to activate" >/dev/null 2>&1
    fi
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
# Put the player's keys back first (window_keys.sh; the EXIT trap then has nothing left to do), then compare.
bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"
keys_after="$(window_keys)"
if [ "$keys_before" = "$keys_after" ]; then echo "parade window keys: ok, the player's window size is unchanged"
else echo "parade window keys: FAIL, before $keys_before after $keys_after"; bad=1; fi
echo "parade: $((SECONDS - start)) s in all, $([ "$bad" = 0 ] && echo passed || echo FAILED), logs in $OUT"
exit "$bad"
