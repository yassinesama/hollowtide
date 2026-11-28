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

# THE SCENE TABLE (26 Nov, card parade-one-list: a new scene had gone into three hand lists three times). One line per scene:
#   name    the scene in Parade.cs (a pattern: edges-* is every edges-<map>)
#   map     the map it plays (a * takes what the name's * matched)
#   window  -      no window and no graphics, unless its function in Parade.cs takes pictures (then the proof window)
#           small  a 960 x 540 window, no frame cap (it reads macOS's sizes or draws pictures itself); HEADLESS=1 takes it away
#           proof  the standard proof window, PARADE_W x PARADE_H at PARADE_FPS, even with HEADLESS=1 (its pictures are its proof)
#           video  1280 x 720 at 60 frames, the video's own size (filmvideo)
#   front  front: if Unity takes the front, the app that was in front gets it back (scenes with a real window)
#   limit  seconds before the run is stopped (- is LIMIT, 90); a scene may also write "// parade limit: <s>" in its function
# A scene of Parade.cs with no line here runs on the flat test arena in the proof window. A name Parade.cs does not have is refused.
SCENES='
hero            maps/valley            proof  -      300
dusk            maps/valley            small  front  -
legs            maps/test-flat-arena   -      -      -
bodies          maps/test-flat-arena   -      -      -
feel            maps/test-flat-arena   -      -      -
picks           maps/test-flat-arena   -      -      -
idle            maps/test-flat-arena   -      -      -
units           maps/test-flat-arena   -      -      300
guided          maps/test-flat-arena   -      -      -
gatestep        maps/test-flat-arena   -      -      -
towerstep       maps/test-flat-arena   -      -      -
menuquiet       maps/test-flat-arena   proof  -      -
pausequiet      maps/test-flat-arena   -      -      -
play            maps/test-flat-arena   -      -      -
replay          maps/test-flat-arena   -      -      300
nightframe      maps/test-flat-arena   -      -      300
film            maps/test-flat-arena   -      -      -
filmclick       maps/test-flat-arena   -      -      -
filmshape       maps/test-flat-arena   -      -      -
beltwatch       maps/abbey             proof  -      400
elevator        maps/abbey             proof  -      400
filmvideo       maps/test-flat-arena   video  -      -
record          maps/test-flat-arena   -      -      300
screen          maps/test-flat-arena   small  front  -
music           maps/test-flat-arena   -      -      -
hitsound        maps/test-flat-arena   -      -      -
snow            maps/test-flat-arena   small  front  -
restart         maps/test-flat-arena   -      -      -
perf            maps/test-flat-arena   -      -      -
shots           maps/test-cliff-ramp   -      -      -
cliffmelee      maps/test-cliff-ramp   -      -      -
arrowcliff      maps/test-cliff-ramp   -      -      -
selectcliff     maps/test-cliff-ramp   -      -      -
hallcorners     maps/test-cliff-ramp   -      -      -
cliffwall       maps/valley            small  front  -
cliffpick       maps/valley            small  front  -
watchbuilds     maps/valley            small  -      -
perfreplay      maps/valley            small  -      1500
perfresume      maps/valley            -      -      -
closeshots      maps/valley            proof  front  300
perfswitches    maps/valley            proof  front  300
perfquick       maps/valley            proof  front  300
lookshots       maps/valley            proof  front  300
saveplay        maps/valley            proof  front  300
savenight6      maps/valley            proof  front  480
groupshake      maps/valley            proof  front  300
duskglow        maps/valley            proof  front  300
fire            maps/test-walled-ring  -      -      -
beltlab         maps/test-belt-lab     small  front  300
beltdrag        maps/test-belt-lab     small  front  300
leaks           maps/test-belt-lab     small  -      480
edges           maps/valley            small  front  -
abbeyfirst      maps/abbey             proof  front  480
newmonsters     maps/test-flat-arena   proof  -      150   # 26 Nov (FTT-214): the wraith, hoard rat and war drummer, four sides walking and winding up
coilglow        maps/test-flat-arena   proof  -      120   # 26 Nov (coil-glow-drummer-scale): the lightning tower charged, four sides
arrowfire       maps/test-flat-arena   proof  -      240   # 26 Nov (FTT-214): the fire arrow from three towers, in the air and on the wraith
arrowstun       maps/test-flat-arena   proof  -      240   # 26 Nov (FTT-214): the stun arrow from three towers, in the air and on the war drummer
meteor          maps/test-flat-arena   -      -      -   # 26 Nov (FTT-093): fixed spots picked from this map (the abbey has no open grass far from its base)
unloaderlook    maps/test-flat-arena   -      -      -   # 26 Nov (FTT-119): one unloader and its steps on open ground
belttierlook    maps/test-flat-arena   -      -      -   # 26 Nov (FTT-222): a belt run per step (wood, plank, stone, iron), four sides each
beltselect      maps/test-flat-arena   -      -      -   # 26 Nov (FTT-221): a belt run clicked, selected with its card open, four sides
cast            maps/test-flat-arena   proof  front  1200
replayloop      maps/abbey             proof  front  720
baselooks       maps/test-flat-arena   proof  front  300
abbeydecor      maps/abbey             proof  front  200
rockslabs       maps/abbey             proof  front  120   # 26 Nov (FTT-291): low rocks on the rock cells no peak covers
yellowring      maps/abbey             proof  front  120   # 26 Nov (FTT-295): the aura ring shows only when asked for, always thin
wallgap         maps/test-flat-arena   proof  -      150   # 26 Nov (FTT-292): red marks on the holes of a wall line, none once built over
beltruin        maps/test-flat-arena   proof  -      150   # 26 Nov (FTT-316): destroyed belt pieces drawn as ruins in their shapes, then rebuilt
sawmillcut      maps/test-flat-arena   proof  -      240   # 26 Nov (FTT-301): the arm of the sawmill dips once per plank the rules make
fletcherline   maps/test-flat-arena   proof  -      300   # 26 Nov (FTT-319): the press of the fletcher acts once per arrow, the sign shows the tip
machinebelt     maps/test-flat-arena   proof  -      200   # 26 Nov (FTT-320): belt ends tilt up to the bed of a machine and down from its out end
forms           maps/abbey             proof  front  200
rampcheck       maps/abbey             proof  front  300
gallery         maps/test-gallery      proof  front  -     # 28 Nov (FTT-455): the gallery at his starting camera, then after 8 s of play
rampall         maps/abbey             -      -      -
menubackdrop    maps/abbey             proof  -      -
abbeyground     maps/abbey             proof  -      150
enemykinds      maps/abbey             proof  -      180
sinking         maps/abbey             -      -      -
ghostground     maps/abbey             proof  -      420
beltramp        maps/abbey             proof  -      -
range           maps/abbey             proof  -      -
groundmatch     maps/abbey             proof  -      -
lookaround      maps/abbey             proof  -      -
litternight     maps/test-flat-arena   proof  -      150
daywave         maps/abbey             proof  front  600
magestep        maps/guided-wood       proof  front  200
selectmarks     maps/test-flat-arena   proof  front  300
barshots        maps/abbey             proof  front  360
firewall        maps/test-flat-arena   proof  front  -
gates           maps/test-flat-arena   proof  front  -
towerlevels     maps/test-flat-arena   proof  front  -
uiscreens       maps/abbey             proof  front  240
leaderboard     maps/abbey             proof  -      300   # 21 Nov (screens): only an abbey run counts on the board
baselevels      maps/abbey             proof  -      -
looks           maps/abbey             proof  -      -
seasons         maps/abbey             proof  -      -
riftwake        maps/abbey             proof  -      -
oxcharge        maps/abbey             proof  -      -
oxopen          maps/test-flat-arena   proof  -      -
dome            maps/test-flat-arena   proof  -      -
bigdome         maps/test-flat-arena   proof  -      -
lumbermachine   maps/abbey             proof  -      300   # 27 Nov (FTT-339): the lumber camp crane pulls once for each wood the rules gather, the axe bites, no worker walks
lumberspeed     maps/abbey             proof  -      300   # 27 Nov (FTT-368): the lumber camp and its belt at game speed x3, no wood hidden more than 3 m from the exit
minemachine     maps/abbey             proof  -      300   # 27 Nov (FTT-339): the mine pick nods once for each ore the rules gather, no worker walks
fishingdip      maps/abbey             proof  -      330   # 27 Nov (FTT-315): ten fish from a fishing machine on the abbey pond, the rod dips once for each
herofishing     maps/abbey             proof  -      200   # 27 Nov (FTT-315): the hero gathers fish at the pond and carries them
liverows        maps/abbey             proof  -      300   # 27 Nov (FTT-355): a new game takes a live numbers file, a save keeps its own, a file for other rules is refused
garrisonday     maps/test-flat-arena   proof  -      330   # 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night
garrisondusk    maps/test-flat-arena   proof  -      330   # 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night
garrisonnight   maps/test-flat-arena   proof  -      330   # 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night
enemyselect     maps/test-flat-arena   proof  -      -
rockcells       maps/abbey             proof  -      -
gap             maps/test-flat-arena   proof  -      -
holeopen        maps/abbey             proof  front  300
abbeyse         maps/abbey             proof  -      -
drakewood       maps/test-flat-arena   proof  -      -
pile            maps/test-flat-arena   proof  -      -
pileiron        maps/test-flat-arena   proof  -      -
ram             maps/test-flat-arena   proof  -      -
exploder        maps/test-flat-arena   proof  -      -
giant           maps/test-flat-arena   proof  -      -
catapultthrow   maps/test-flat-arena   proof  -      200
catapultstall   maps/test-flat-arena   proof  -      120
airalert        maps/test-flat-arena   proof  -      -
ghostslope      maps/abbey             proof  -      -
bossalert       maps/test-flat-arena   proof  -      -
siegepush       maps/test-flat-arena   proof  -      130
refinersides    maps/test-flat-arena   proof  -      -
dragon          maps/test-flat-arena   proof  -      -
bloodmoon       maps/abbey             proof  -      -
pilespread      maps/test-flat-arena   proof  -      -
catapult        maps/test-flat-arena   proof  -      -
fullmoon        maps/abbey             proof  -      -
resumecover     maps/abbey             proof  -      -
gatelevels      maps/test-flat-arena   proof  -      -
hisgate         maps/abbey             proof  -      300
southgate       maps/abbey             proof  -      -
wavepanel       maps/abbey             proof  -      -
emberdrake      maps/abbey             proof  -      -
easyrift        maps/abbey             proof  -      -
walkbuild       maps/abbey             proof  front  360
edges-*         maps/*                 small  front  -   # maps/<what follows edges->
lake            maps/test-frozen-lake  -      -      -
buildcap        maps/first             -      -      -   # 23 Nov: needs woods for four lumber camps; the flat arena has none
bluearrow       maps/abbey             -      -      -   # 23 Nov: sends blue archers (first does not) and has gatherable pines
rockheights     maps/abbey             -      -      -   # 26 Nov (FTT-089): needs rock peaks; on the flat arena it found 0 and went red
spots           maps/abbey             -      -      -   # PARADE_MAP picks another map
'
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
for scene in $scenes; do
  if ! bash "$ROOT/tools/one-game.sh"; then echo "parade held (a game is open)"; exit 2; fi
  read -r map win front_back limit <<< "$(scene_row "$scene")"
  [ "$scene" = spots ] && [ -n "${PARADE_MAP:-}" ] && map="$PARADE_MAP"
  # 20 Nov: a scene the proof script has but the table does not name runs on the flat test arena in the proof window (a new scene
  # needed a listing here, which its author could not know). A name the proof script does not have is still refused.
  if [ -z "$map" ] && grep -q "\"$scene\" =>" "$ROOT/unity/Assets/Hollowtide/World/Game/Parade.cs"; then map=maps/test-flat-arena; win=proof; front_back=-; limit=-; fi
  [ -z "$map" ] && { echo "parade: no scene $scene"; bad=1; continue; }
  # The replay scene needs a game recorded on this very build (older recordings are greyed): a short one first, 2400 ticks.
  if [ "$scene" = replay ]; then BOTRUN_APP="$APP" BOTRUN_STOPAT=2400 bash "$ROOT/unity/tools/botrun.sh" yassine 1 maps/valley parade-replay-valley-1 | grep "^botrun: parade" | cut -c1-120; fi
  log="$OUT/$scene.log"
  rm -f "$log"
  t0=$SECONDS
  # Through open: the game sits in its own process group, never the terminal's (the panic of 2026-11-06).
  # A "small" scene needs a real window (edges draws pictures, screen reads macOS's sizes): 960 x 540, behind the others, never fullscreen.
  look=(-batchmode -nographics); [ "$win" = small ] && look=(-screen-width 960 -screen-height 540 -screen-fullscreen 0)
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
  [ "$win" = proof ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$win" = video ] && look=(-screen-width 1280 -screen-height 720 -screen-fullscreen 0 -fps 60)
  # closeshots (14 Nov): close pictures of a save, so a bigger window; PARADE_SAVE is the save copy it loads (never his own slot).
  extra=(); { [ "$scene" = closeshots ] || [ "$scene" = hisgate ] || [ "$scene" = resumecover ] || [ "$scene" = lookshots ] || [ "$scene" = groupshake ]; } && { extra=(-savefile "${PARADE_SAVE:-}" -shotdir "${PARADE_SHOTDIR:-$ROOT/unity/Logs/$scene}"); }
  # perfswitches and perfquick (15 Nov): short measuring runs of a save in a window (the make targets run them fullscreen for real numbers).
  { [ "$scene" = perfswitches ] || [ "$scene" = perfquick ] || [ "$scene" = saveplay ] || [ "$scene" = savenight6 ] || [ "$scene" = duskglow ]; } && { extra=(-savefile "${PARADE_SAVE:-}"); }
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
    extra=(-repomaps "$copy/content/maps")
  fi
  if [ "$scene" = replayloop ]; then
    copy="$ROOT/unity/Logs/replayloop/repo"
    [ -d "$copy" ] && find "$copy" -delete
    mkdir -p "$copy/content/maps" "$copy/live"
    cp "$ROOT"/content/maps/*.json "$copy/content/maps/"
    extra=(-repomaps "$copy/content/maps")
  fi
  [ "$scene" = abbeyfirst ] && { extra=(-repomaps); }
  # magestep (16 Nov): ui's bench run of the guided wood game, MAGE_RUN, replayed on screen (-replay sets its own map, seed and game).
  [ "$scene" = magestep ] && { extra=(-replay "${MAGE_RUN:-$ROOT/unity/build/newcomer/guided-run-guided-wood-seed7.jsonl}"); }
  [ "$scene" = selectmarks ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = barshots ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = walkbuild ] && look=(-screen-width ${PARADE_W:-960} -screen-height ${PARADE_H:-540} -screen-fullscreen 0 -fps ${PARADE_FPS:-30})
  [ "$scene" = daywave ] && { extra=(-repomaps); }   # 16 Nov: the map's "day" rows as his start reads them   # his maps from the repo, as his own start reads them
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
  [ "$scene" = filmvideo ] && { extra+=(-filmvideo "${PARADE_FILMVIDEO:-}"); }
  # spots (22 Nov, map's grey-floor and level1-slope): PARADE_SPOTS is "name@x,y,distance;..." pictured from four sides on PARADE_MAP (abbey).
  [ "$scene" = spots ] && extra+=(-spots "${PARADE_SPOTS:-}")
  # liverows (27 Nov, FTT-355): its three live numbers files are made fresh under tmp/liverows (good a, good b, one for other rules); the game starts on file a.
  [ "$scene" = liverows ] && { python3 -I "$ROOT/tools/headless/liverows_proof_files.py" "$ROOT/tmp/liverows" >/dev/null && extra+=(-liverows "$ROOT/tmp/liverows/liverows-a.json"); }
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
