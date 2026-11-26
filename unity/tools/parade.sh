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

map_of() {
  case "$1" in
    hero|dusk) echo maps/valley ;;
    legs|bodies|feel|picks|idle|units|guided|gatestep|towerstep|menuquiet|pausequiet|play|replay|nightframe|film|filmclick|filmshape|filmvideo|record|screen|music|hitsound|snow|restart|perf) echo maps/test-flat-arena ;;
    shots|cliffmelee|arrowcliff|hallcorners) echo maps/test-cliff-ramp ;;
    cliffwall|cliffpick|watchbuilds|perfreplay|perfresume|closeshots|perfswitches|perfquick|lookshots|saveplay|savenight6|groupshake|duskglow) echo maps/valley ;;
    fire) echo maps/test-walled-ring ;;
    beltlab|beltdrag|leaks) echo maps/test-belt-lab ;;
    edges) echo maps/valley ;;
    abbeyfirst) echo maps/abbey ;;
    meteor) echo maps/test-flat-arena ;;   # 26 Nov (FTT-093): fixed spots picked from this map (the abbey has no open grass far from its base)
    unloaderlook) echo maps/test-flat-arena ;;   # 26 Nov (FTT-119): one unloader and its steps on open ground
    cast) echo maps/test-flat-arena ;;
    replayloop) echo maps/abbey ;;
    baselooks) echo maps/test-flat-arena ;;
    abbeydecor) echo maps/abbey ;;
    forms) echo maps/abbey ;;
    rampcheck) echo maps/abbey ;;
    rampall) echo maps/abbey ;;
    menubackdrop) echo maps/abbey ;;
    abbeyground) echo maps/abbey ;;
    enemykinds) echo maps/abbey ;;
    sinking) echo maps/abbey ;;
    ghostground) echo maps/abbey ;;
    beltramp) echo maps/abbey ;;
    range) echo maps/abbey ;;
    groundmatch) echo maps/abbey ;;
    lookaround) echo maps/abbey ;;
    litternight) echo maps/test-flat-arena ;;
    daywave) echo maps/abbey ;;
    magestep) echo maps/guided-wood ;;
    selectmarks) echo maps/test-flat-arena ;;
    barshots) echo maps/abbey ;;
    firewall) echo maps/test-flat-arena ;;
    gates) echo maps/test-flat-arena ;;
    towerlevels) echo maps/test-flat-arena ;;
    uiscreens) echo maps/abbey ;;
    leaderboard) echo maps/abbey ;;   # 21 Nov (screens): only an abbey run counts on the board
    baselevels) echo maps/abbey ;;
    looks) echo maps/abbey ;;
    seasons) echo maps/abbey ;;
    riftwake) echo maps/abbey ;;
    oxcharge) echo maps/abbey ;;
    oxopen) echo maps/test-flat-arena ;;
    dome) echo maps/test-flat-arena ;;
    enemyselect) echo maps/test-flat-arena ;;
    rockcells) echo maps/abbey ;;
    gap) echo maps/test-flat-arena ;;
    holeopen) echo maps/abbey ;;
    abbeyse) echo maps/abbey ;;
    drakewood) echo maps/test-flat-arena ;;
    pile) echo maps/test-flat-arena ;;
    pileiron) echo maps/test-flat-arena ;;
    ram) echo maps/test-flat-arena ;;
    exploder) echo maps/test-flat-arena ;;
    giant) echo maps/test-flat-arena ;;
    catapultthrow) echo maps/test-flat-arena ;;
    catapultstall) echo maps/test-flat-arena ;;
    airalert) echo maps/test-flat-arena ;;
    ghostslope) echo maps/abbey ;;
    bossalert) echo maps/test-flat-arena ;;
    siegepush) echo maps/test-flat-arena ;;
    refinersides) echo maps/test-flat-arena ;;
    dragon) echo maps/test-flat-arena ;;
    bloodmoon) echo maps/abbey ;;
    pilespread) echo maps/test-flat-arena ;;
    catapult) echo maps/test-flat-arena ;;
    fullmoon) echo maps/abbey ;;
    resumecover) echo maps/abbey ;;
    gatelevels) echo maps/test-flat-arena ;;
    hisgate) echo maps/abbey ;;
    southgate) echo maps/abbey ;;
    wavepanel) echo maps/abbey ;;
    emberdrake) echo maps/abbey ;;
    easyrift) echo maps/abbey ;;
    walkbuild) echo maps/abbey ;;
    edges-*) echo "maps/${1#edges-}" ;;
    lake) echo maps/test-frozen-lake ;;
    buildcap) echo maps/first ;;   # 23 Nov: needs woods for four lumber camps; the flat arena has none
    bluearrow) echo maps/abbey ;;   # 23 Nov: sends blue archers (first does not) and has gatherable pines
    rockheights) echo maps/abbey ;;   # 26 Nov (FTT-089): needs rock peaks; on the flat arena it found 0 and went red
    spots) echo "${PARADE_MAP:-maps/abbey}" ;;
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

front="$(osascript -e 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true' 2>/dev/null)"
scenes="${*:-feel hero legs bodies units picks idle shots cliffmelee fire lake guided play replay}"
bad=0
start=$SECONDS
for scene in $scenes; do
  if ! bash "$ROOT/tools/one-game.sh"; then echo "parade held (a game is open)"; exit 2; fi
  map="$(map_of "$scene")"
  # 20 Nov: a scene the proof script has but this list does not name runs on the flat test arena (a new scene needed a second
  # listing here, which its author could not know). A name the proof script does not have is still refused.
  newscene=0
  if [ -z "$map" ] && grep -q "\"$scene\" =>" "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs"; then map=maps/test-flat-arena; newscene=1; fi
  [ -z "$map" ] && { echo "parade: no scene $scene"; bad=1; continue; }
  # The replay scene needs a game recorded on this very build (older recordings are greyed): a short one first, 2400 ticks.
  if [ "$scene" = replay ]; then BOTRUN_APP="$APP" BOTRUN_STOPAT=2400 bash "$ROOT/unity/tools/botrun.sh" yassine 1 maps/valley parade-replay-valley-1 | grep "^botrun: parade" | cut -c1-120; fi
  log="$OUT/$scene.log"
  rm -f "$log"
  t0=$SECONDS
  # Through open: the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
  # The screen and edges scenes need a real window (edges draws pictures) (the guard reads macOS's sizes): 960 x 540, behind the others, never fullscreen.
  look=(-batchmode -nographics); case "$scene" in screen|edges*|snow|cliffwall|cliffpick|dusk|beltlab|beltdrag|watchbuilds|perfreplay|leaks) look=(-screen-width 960 -screen-height 540 -screen-fullscreen 0) ;; esac
  # 20 Nov: a scene whose function in Parade.cs takes pictures (Photo, PhotoAround, CaptureScreenshot) gets the standard proof window
  # whatever the lists above say; with no graphics every picture fails (wallheights and rampall did).
  fn=$(grep -o "\"$scene\" => [A-Za-z0-9_]*" "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs" | head -1 | sed 's/.*=> //')
  # 21 Nov: also through the coroutines it starts or waits on (sinking took its pictures in its watcher and ran with no graphics).
  if [ -n "$fn" ] && python3 -I "$ROOT/unity/tools/takes_pictures.py" "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs" "$fn"; then
    case " ${look[*]} " in *" -nographics "*) look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}) ;; esac
  fi
  # HEADLESS=1 (he is away: no game window on his screen): every scene without a window; the picture checks are skipped inside.
  [ "${HEADLESS:-0}" = 1 ] && look=(-batchmode -nographics)
  # FULLTEST=1 (nobody at the Mac): the screen scene also goes fullscreen and back out (it covers the whole screen for seconds).
  [ "$scene" = screen ] && [ "${FULLTEST:-0}" = 1 ] && look+=(-fulltest)
  # closeshots (14 Nov): close pictures of a save, so a bigger window; PARADE_SAVE is the save copy it loads (never his own slot).
  extra=(); { [ "$scene" = closeshots ] || [ "$scene" = hisgate ] || [ "$scene" = resumecover ] || [ "$scene" = lookshots ] || [ "$scene" = groupshake ]; } && { look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-savefile "${PARADE_SAVE:-}" -shotdir "${PARADE_SHOTDIR:-$ROOT/unity/Logs/$scene}"); }
  # perfswitches and perfquick (15 Nov): short measuring runs of a save in a window (the make targets run them fullscreen for real numbers).
  { [ "$scene" = perfswitches ] || [ "$scene" = perfquick ] || [ "$scene" = saveplay ] || [ "$scene" = savenight6 ] || [ "$scene" = duskglow ]; } && { look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-savefile "${PARADE_SAVE:-}"); }
  [ "$scene" = cast ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = forms ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = rampcheck ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = baselooks ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  # replayloop (16 Nov): a copy of content/maps and a live/ beside it under unity/Logs, so the check writes its changed wave there, never in the repo.
  # abbeydecor (16 Nov): the same kind of copy, its abbey.json replaced by ABBEY_DECOR (unity/tools/abbey_decor.py's output).
  if [ "$scene" = abbeydecor ]; then
    copy="$ROOT/unity/Logs/abbeydecor/repo"
    [ -d "$copy" ] && find "$copy" -delete
    mkdir -p "$copy/content/maps"
    cp "$ROOT"/content/maps/*.json "$copy/content/maps/"
    [ -n "${ABBEY_DECOR:-}" ] && cp "$ABBEY_DECOR" "$copy/content/maps/abbey.json"
    look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-repomaps "$copy/content/maps")
  fi
  if [ "$scene" = replayloop ]; then
    copy="$ROOT/unity/Logs/replayloop/repo"
    [ -d "$copy" ] && find "$copy" -delete
    mkdir -p "$copy/content/maps" "$copy/live"
    cp "$ROOT"/content/maps/*.json "$copy/content/maps/"
    look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-repomaps "$copy/content/maps")
  fi
  [ "$scene" = abbeyfirst ] && { look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-repomaps); }
  # magestep (16 Nov): ui's bench run of the guided wood game, MAGE_RUN, replayed on screen (-replay sets its own map, seed and game).
  [ "$scene" = magestep ] && { look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-replay "${MAGE_RUN:-$ROOT/unity/build/newcomer/guided-run-guided-wood-seed7.jsonl}"); }
  [ "$scene" = selectmarks ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = barshots ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  { [ "$scene" = gates ] || [ "$scene" = firewall ] || [ "$scene" = towerlevels ] || [ "$scene" = uiscreens ] || [ "$scene" = baselevels ] || [ "$scene" = looks ] || [ "$scene" = seasons ] || [ "$scene" = riftwake ] || [ "$scene" = oxcharge ] || [ "$scene" = oxopen ] || [ "$scene" = dome ] || [ "$scene" = enemyselect ] || [ "$scene" = rockcells ] || [ "$scene" = gap ] || [ "$scene" = drakewood ] || [ "$scene" = holeopen ] || [ "$scene" = abbeyse ] || [ "$scene" = pile ] || [ "$scene" = pileiron ] || [ "$scene" = ram ] || [ "$scene" = exploder ] || [ "$scene" = giant ] || [ "$scene" = catapultthrow ] || [ "$scene" = catapultstall ] || [ "$scene" = pilespread ] || [ "$scene" = airalert ] || [ "$scene" = ghostslope ] || [ "$scene" = bossalert ] || [ "$scene" = menubackdrop ] || [ "$scene" = abbeyground ] || [ "$scene" = enemykinds ] || [ "$scene" = ghostground ] || [ "$scene" = beltramp ] || [ "$scene" = range ] || [ "$scene" = groundmatch ] || [ "$scene" = lookaround ] || [ "$scene" = menuquiet ] || [ "$scene" = litternight ] || [ "$scene" = siegepush ] || [ "$scene" = dragon ] || [ "$scene" = refinersides ] || [ "$scene" = refinersides ] || [ "$scene" = dragon ] || [ "$scene" = bloodmoon ] || [ "$scene" = catapult ] || [ "$scene" = fullmoon ] || [ "$scene" = gatelevels ] || [ "$scene" = southgate ] || [ "$scene" = wavepanel ] || [ "$scene" = emberdrake ] || [ "$scene" = easyrift ] || [ "$scene" = baselevels ] || [ "$scene" = looks ] || [ "$scene" = seasons ] || [ "$scene" = easyrift ] || [ "$scene" = leaderboard ] || [ "$scene" = hero ]; } && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})   # 18 Nov: at the default 640 x 480 their pictures came out black
  [ "$scene" = walkbuild ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = daywave ] && { look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30}); extra=(-repomaps); }   # 16 Nov: the map's "day" rows as his start reads them   # his maps from the repo, as his own start reads them
  # A scene this file does not list also gets the standard proof window (20 Nov: wallheights ran at his own window size, where a
  # doubled picture is too big to render).
  [ "$newscene" = 1 ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  # PARADE_SWITCH (14 Nov): one more -switch for this run, so a picture can be taken with a pass off (crowdvat=0, ssao=0).
  [ -n "${PARADE_SWITCH:-}" ] && extra+=(-switch "$PARADE_SWITCH")
  # filmshot (22 Nov, card enemy-stuck): PARADE_FILMSHOT is "<film id>:<t tick | n night | all>:<kind words>"; PARADE_DATADIR gives the run
  # a data folder of its own (its films/ read instead of his Replays, its saves and logs kept there too).
  [ -n "${PARADE_FILMSHOT:-}" ] && extra+=(-filmshot "$PARADE_FILMSHOT")
  [ -n "${PARADE_DATADIR:-}" ] && extra+=(-datadir "$PARADE_DATADIR")
  # replay and record (24 Nov, shift-audit): PARADE_REPLAY=<id> plays that recorded game (replays/) or record (records/) instead of the first or shortest.
  { [ "$scene" = replay ] || [ "$scene" = record ]; } && [ -n "${PARADE_REPLAY:-}" ] && extra+=(-replaypick "$PARADE_REPLAY")
  # filmvideo (24 Nov, design: a film to watch on his phone): PARADE_FILMVIDEO is "<film id>:<out.mp4>" (both may be left out); the
  # window is 1280 x 720, the video's own size.
  [ "$scene" = filmvideo ] && { look=(-screen-width 1280 -screen-height 720 -screen-fullscreen 0 -fps 60); extra+=(-filmvideo "${PARADE_FILMVIDEO:-}"); }
  # spots (22 Nov, map's grey-floor and level1-slope): PARADE_SPOTS is "name@x,y,distance;..." pictured from four sides on PARADE_MAP (abbey).
  [ "$scene" = spots ] && extra+=(-spots "${PARADE_SPOTS:-}")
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
  limit=$LIMIT; { [ "$scene" = hero ] || [ "$scene" = units ] || [ "$scene" = replay ] || [ "$scene" = nightframe ] || [ "$scene" = record ] || [ "$scene" = beltlab ] || [ "$scene" = beltdrag ] || [ "$scene" = leaks ] || [ "$scene" = closeshots ] || [ "$scene" = hisgate ] || [ "$scene" = holeopen ] || [ "$scene" = perfswitches ] || [ "$scene" = perfquick ] || [ "$scene" = lookshots ] || [ "$scene" = saveplay ] || [ "$scene" = groupshake ] || [ "$scene" = duskglow ] || [ "$scene" = leaderboard ]; } && limit=300; [ "$scene" = abbeyfirst ] && limit=480; [ "$scene" = cast ] && limit=1200; [ "$scene" = replayloop ] && limit=720; [ "$scene" = baselooks ] && limit=300; [ "$scene" = abbeydecor ] && limit=200; [ "$scene" = forms ] && limit=200; [ "$scene" = rampcheck ] && limit=300; [ "$scene" = daywave ] && limit=600; [ "$scene" = magestep ] && limit=200; [ "$scene" = catapultthrow ] && limit=200; [ "$scene" = catapultstall ] && limit=120; [ "$scene" = siegepush ] && limit=130; [ "$scene" = litternight ] && limit=150; [ "$scene" = abbeyground ] && limit=150; [ "$scene" = enemykinds ] && limit=180; [ "$scene" = ghostground ] && limit=420; [ "$scene" = selectmarks ] && limit=300; [ "$scene" = barshots ] && limit=360; [ "$scene" = uiscreens ] && limit=240; [ "$scene" = walkbuild ] && limit=360; { [ "$scene" = leaks ] || [ "$scene" = savenight6 ]; } && limit=480; [ "$scene" = perfreplay ] && limit=1500   # the hero walks to a wood and a quarry on the big valley map
  # 20 Nov: a scene may declare its own limit with a comment in its function in Parade.cs: "// parade limit: <seconds>" (rampall
  # places every building kind and needs more than 90 s; a list here was the only way, and its author could not know it).
  if [ -n "${fn:-}" ]; then own=$(awk -v f="IEnumerator $fn(" 'index($0, f) { on = 1; next } on && /^        IEnumerator / { exit } on && match($0, /parade limit: [0-9]+/) { print substr($0, RSTART + 14, RLENGTH - 14); exit }' "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs"); [ -n "$own" ] && limit=$own; fi
  ends=$((SECONDS + limit))
  while kill -0 "$pid" 2>/dev/null; do
    if [ "$SECONDS" -ge "$ends" ]; then kill "$pid"; echo "parade $scene: stopped after ${limit}s"; bad=1; break; fi
    # The screen scene has a real window: if Unity brings itself to the front, the app that was in front gets it straight back.
    if { [ "$scene" = screen ] || [ "$scene" = snow ] || [ "$scene" = cliffwall ] || [ "$scene" = cliffpick ] || [ "$scene" = dusk ] || [ "$scene" = beltlab ] || [ "$scene" = beltdrag ] || [ "$scene" = closeshots ] || [ "$scene" = holeopen ] || [ "$scene" = perfswitches ] || [ "$scene" = perfquick ] || [ "$scene" = lookshots ] || [ "$scene" = saveplay ] || [ "$scene" = savenight6 ] || [ "$scene" = groupshake ] || [ "$scene" = duskglow ] || [ "$scene" = abbeyfirst ] || [ "$scene" = cast ] || [ "$scene" = replayloop ] || [ "$scene" = baselooks ] || [ "$scene" = abbeydecor ] || [ "$scene" = forms ] || [ "$scene" = rampcheck ] || [ "$scene" = daywave ] || [ "$scene" = magestep ] || [ "$scene" = selectmarks ] || [ "$scene" = barshots ] || [ "$scene" = firewall ] || [ "$scene" = gates ] || [ "$scene" = towerlevels ] || [ "$scene" = uiscreens ] || [ "$scene" = walkbuild ] || [ "${scene#edges}" != "$scene" ]; } && [ -n "$front" ]; then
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
