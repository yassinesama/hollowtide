#!/usr/bin/env bash
# shift-world's side pass: builds into build/mac-side (HT_BUILD_DIR), smokes and parades that app, never touches build/mac-mono.
# The Unity build runs under /usr/bin/time -l and prints its peak memory.
# Usage: with-lock.sh bash unity/tools/pass_side.sh <sim commit> [parade scenes...]
#   HOLLOWTIDE_CONTENT_DIR=<an export of a content commit> builds from that instead of the working tree.
# 19 Nov 12:04 (the Mac froze with this script's shader step running beside his game, as on 18 Nov 23:29): it refuses to start while
# his game (build/mac-mono) or any other Hollowtide app is running. Was in a scratch folder lost on each reset; kept here now.
set -u
# 28 Nov (FTT-451): the root was typed here, so a release build run in a private copy compiled the shared tree. PASS_ROOT names the
# copy to build (release_build.sh), else the repository this file sits in.
ROOT="${PASS_ROOT:-$(cd "$(dirname "$0")/../.." && pwd)}"
SIM="$1"; shift
SIDE="$ROOT/unity/build/${SIDE_DIR:-mac-side}"
APP="$SIDE/Hollowtide.app"
# 19 Nov 16:45: the guard matched by command line and stopped on a shell whose command only mentioned the name. It reads each process's
# own executable path now (ps comm), so only a running Hollowtide app counts.
games() { ps -Ao pid=,comm= | awk '$2 ~ /Hollowtide\.app\/Contents\/MacOS\/Hollowtide$/'; }
# 19 Nov evening (Yassine: "you can run the build and all while I play"): ALLOW_BESIDE_GAME=1, passed on purpose, lets the BUILD run
# beside his open game. The smoke and the scenes still wait for his game to be closed (they launch a second copy of the app, which
# shares his window settings and save folder), so such a run ends "built, not proven" (exit 76) and nothing is swapped.
# 28 Nov evening (his order: "Unblock by letting doing things in parallel to my game"): the switch in tools/beside_his_game.sh on,
# the build, the smoke and the scenes all run beside his open game (muted, behind, a data folder of their own: parade.sh). Only a
# swap into his game still waits for it to close (swap_side.sh never reads the switch).
# 29 Nov (the Mac froze and restarted with a proof run beside his open game; the lead's rule): Unity never runs beside his game again.
# The switch and ALLOW_BESIDE_GAME no longer reach this script; with-lock.sh waits for his game to close before a Unity run starts.
BESIDE=""; ALLOW_BESIDE_GAME=""
if [ -z "${ALLOW_BESIDE_GAME:-}" ] && [ -n "$(games)" ]; then
  echo "pass side: a Hollowtide game is running (his or a test): no build beside it"; games; exit 75
fi
# 21 Nov (world saved nine files 2 s after this run took the lock; the build may have held half a change): the run marks its start,
# and after Unity's build it fails loudly if a code or look file under unity/Assets is newer than that mark. Left out: what the run
# itself writes (the synced rules in Bridge/Sim, the content copy in Resources/Content, the build stamp).
# The mark lives beside the side folder, not in it: Unity empties the side folder when it builds (21 Nov 19:58, the first mark was
# wiped, find compared against nothing and three files saved mid build went unseen). A missing mark fails the run.
# Also left out: Assets/Resources/PerformanceTestRunInfo.json and PerformanceTestRunSettings.json, which Unity's performance test
# package writes there during every build (21 Nov 21:52, the guard failed a build on them; no session had saved anything).
# And any folder whose name ends in ~ (Unity never imports those: the screens' test projects UI/Compile~ and UI/Check~ write obj and bin
# files on every make ui-check; 23 Nov 16:56 the guard failed a build on eleven of them).
SAVED_MARK="$ROOT/unity/build/.run-start-${SIDE_DIR:-mac-side}"; touch "$SAVED_MARK"
saved_during_run() {
  [ -f "$SAVED_MARK" ] || { echo "the run's start mark $SAVED_MARK is gone, cannot tell what was saved during the build"; return; }
  find "$ROOT/unity/Assets" -type f \( -name "*.cs" -o -name "*.json" -o -name "*.shader" -o -name "*.asmdef" \) -newer "$SAVED_MARK" \
    -not -path "*~/*" -not -path "*/Bridge/Sim/*" -not -path "*/Resources/Content/*" -not -name "BuildStamp.txt" -not -name "PerformanceTestRun*.json" | sed "s|$ROOT/||"
}
make -C "$ROOT" --no-print-directory sim-sync SIM_REF="$SIM" || exit 1
# 19 Nov (design: content's half-saved abbey.json went into a build and every abbey scene ran on maps/first): the build takes the
# last COMMITTED content, exported, never the working tree, unless HOLLOWTIDE_CONTENT_DIR names one.
if [ -z "${HOLLOWTIDE_CONTENT_DIR:-}" ]; then
  CH=$(git -C "$ROOT" log -1 --format=%h -- content)
  # 19 Nov 15:42: not under unity/Temp, which Unity empties when it starts (the copy then found nothing and kept an old abbey).
  export HOLLOWTIDE_CONTENT_DIR="$ROOT/unity/build/content-export/content-$CH"
  if [ ! -d "$HOLLOWTIDE_CONTENT_DIR" ]; then mkdir -p "$HOLLOWTIDE_CONTENT_DIR"; git -C "$ROOT" archive "$CH" content | tar -x -C "$HOLLOWTIDE_CONTENT_DIR" --strip-components=1; fi
  echo "content: committed $CH, exported to $HOLLOWTIDE_CONTENT_DIR"
fi
"$HOME/.dotnet/dotnet" build "$ROOT/unity/tools/compile-check/Game/Game.csproj" -v q -nologo 2>&1 | grep -E " error |Error\(s\)" | sort -u
[ "${PIPESTATUS[0]}" -eq 0 ] || { echo "compile check failed: no build"; exit 1; }
echo "compile check: ok"
# 26 Nov (FTT-203): the icons go through the one icon script (content copy, then IconRender.All, which refills the art table first),
# so a new model's icon comes out in the same build instead of one build late.
if [ "${ICONS:-0}" = 1 ]; then
  bash "$ROOT/unity/tools/icons.sh" /Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity "$ROOT/unity" "$ROOT/unity/Logs" > /dev/null 2>&1
  echo "icons: $(grep -h "icons: .* pictures written" "$ROOT/unity/Logs/icons.log" | tail -1)"; grep -h "error CS" "$ROOT/unity/Logs/icons.log" | sort -u | head -5
fi
# 19 Nov (design: he may reopen his game at any moment): the build runs watched; his game (build/mac-mono) opening stops it at once.
his_game() { games | grep -q "build/mac-mono/Hollowtide.app/Contents/MacOS/Hollowtide$"; }
[ -n "$BESIDE" ] && his_game() { return 1; }   # the switch on: his open game stops nothing here
# 21 Nov 18:31 (the hero build on 171a5078: Unity stopped on compile errors in a screen file saved after the compile check, and this
# script then smoked and paraded the OLD app from 18:27 and said "passed"): the last app is moved aside to Hollowtide.previous.app
# before Unity starts, and the run fails unless Unity's log is free of compiler errors and a NEW app stands where it built.
PREV="$SIDE/Hollowtide.previous.app"
if [ -d "$APP" ]; then
  if [ -d "$PREV" ]; then find "$PREV" -delete; fi
  mv "$APP" "$PREV"
fi
START="$SIDE/.build-start"; mkdir -p "$SIDE"; touch "$START"
# SIDE_METHOD (24 Nov, shift-audit): the build to make, MacMono by default; MacExact is the IL2CPP player, for the same-game check against headless .NET.
HT_BUILD_DIR="build/${SIDE_DIR:-mac-side}" /usr/bin/time -l /Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath "$ROOT/unity" -executeMethod "Hollowtide.World.Editor.MainScene.${SIDE_METHOD:-MacMono}" -logFile "$ROOT/unity/Logs/build-mac-side.log" > /dev/null 2> "$ROOT/unity/Logs/build-mac-side.time.txt" &
build_pid=$!
while kill -0 $build_pid 2> /dev/null; do
  if [ -z "${ALLOW_BESIDE_GAME:-}" ] && his_game; then echo "pass side: his game opened during the build: build stopped"; pkill -f "executeMethod Hollowtide.World.Editor.MainScene.${SIDE_METHOD:-MacMono}"; kill $build_pid 2> /dev/null; wait $build_pid 2> /dev/null; exit 75; fi
  sleep 3
done
wait $build_pid
if grep -q "content folder not found" "$ROOT/unity/Logs/build-mac-side.log"; then echo "content copy failed (the folder was gone): no build"; exit 1; fi
grep -h "content copied" "$ROOT/unity/Logs/build-mac-side.log" | head -1
echo "unity build peak memory: $(awk '/maximum resident set size/ {print int($1 / 1048576)}' "$ROOT/unity/Logs/build-mac-side.time.txt") MB"
late=$(saved_during_run)
if [ -n "$late" ]; then
  echo "pass side: FAILED, files under unity/Assets were saved while this run was building, so the app may hold half a change:"
  echo "$late" | head -20; echo "pass side: rerun once their owner has committed"; exit 1
fi
if grep -q "Scripts have compiler errors" "$ROOT/unity/Logs/build-mac-side.log"; then
  echo "unity build failed: scripts have compiler errors (the working tree changed after the compile check?), no app:"
  grep -h "error CS" "$ROOT/unity/Logs/build-mac-side.log" | sort -u | head -10; exit 1
fi
[ -f "$APP/Contents/MacOS/Hollowtide" ] || { echo "no app built, see unity/Logs/build-mac-side.log"; exit 1; }
[ "$APP/Contents/MacOS/Hollowtide" -nt "$START" ] || { echo "the app is older than this run: not built by it, see unity/Logs/build-mac-side.log"; exit 1; }
# 23 Nov (the 21:11 swap was labelled with the HEAD of the moment, a rules commit that landed during the build): the app carries what it
# was built from, read by last_good.sh for its "sources" label.
echo "rules $(cat "$ROOT/unity/Assets/Hollowtide/Bridge/Sim/SYNCED_FROM" 2>/dev/null), content ${CH:-given}" > "$APP/Contents/built-from.txt"
echo "built: $APP"
if his_game; then echo "pass side: his game is open: built, not proven (no smoke, no scenes until it is closed)"; [ -n "${ALLOW_BESIDE_GAME:-}" ] && exit 76; exit 75; fi
python3 -I "$ROOT/unity/tools/mac_smoke.py" --quick "$APP"; smoke=$?
echo "smoke exit $smoke"
# 21 Nov (his ask on the hero card: "The crossbow is entering the floor ... Like the bat passing inside the mountains?"): every side
# build also runs the sinking scene (nothing drawn goes into the ground or the rock), after the scenes asked for. SINKING=0 leaves it out.
# (Plain words, not an array: bash 3.2 with set -u calls an empty array unbound, which stopped a run with no scenes named.)
scenes="$*"
# 28 Nov (FTT-443, his yes, FTT-429 way H): sinking only checks what is DRAWN against the ground, so a build whose change since the last
# build that ran it touched no model, look or drawing code (Art/, World/: that holds Looks.json and ArtTable.asset) skips it and says
# why. The one decision lives here (release_build.sh calls this script). The stamp holds the commit of the last green run of the scene,
# beside the side folder like the run-start mark; no stamp, an unknown commit, or SINKING_FORCE=1 means it runs.
# Changes counted: the commit difference, tracked edits in the working tree, and new untracked files under those folders.
SINKING_STAMP="$ROOT/unity/build/.sinking-last-${SIDE_DIR:-mac-side}"
SINKING_PATHS="unity/Assets/Hollowtide/Art unity/Assets/Hollowtide/World :(exclude)unity/Assets/Hollowtide/World/Resources/World/BuildStamp.txt"  # the stamp is rewritten by every build
sinking_skip_reason() {
  [ -z "${SINKING_FORCE:-}" ] || return 1
  local last; last=$(cat "$SINKING_STAMP" 2> /dev/null)
  [ -n "$last" ] && git -C "$ROOT" cat-file -e "$last^{commit}" 2> /dev/null || return 1
  local changed
  changed=$( { git -C "$ROOT" diff --name-only "$last" -- $SINKING_PATHS; git -C "$ROOT" ls-files -o --exclude-standard -- $SINKING_PATHS; } | head -3)
  [ -z "$changed" ] || return 1
  echo "no model, look or drawing code changed since the last build that ran sinking ($last)"
}
HEAD_NOW=$(git -C "$ROOT" rev-parse HEAD 2> /dev/null)
if [ "${SINKING:-1}" = 1 ] && [[ " $scenes " != *" sinking "* ]]; then
  if why=$(sinking_skip_reason); then echo "pass side: sinking skipped: $why"; else scenes="$scenes sinking"; fi
fi
# 22 Nov: a red scene fails the run. Until then each scene's exit was dropped, so a run with filmsmooth 6 of 10 FAIL and
# film 1 FAIL ended "passed" with exit 0, a build ready for a swap in the eyes of anyone reading only the last line.
red=""
for scene in $scenes; do
  if his_game; then echo "pass side: his game opened: the scenes from $scene on are skipped"; exit 75; fi
  PARADE_APP="$APP" bash "$ROOT/unity/tools/parade.sh" "$scene" || red="$red $scene"
done
[ $smoke -eq 0 ] || { echo "smoke was red"; exit 1; }
[ -z "$red" ] || { echo "pass side: FAILED, red scenes:$red (their lines are in unity/Logs/parade)"; exit 1; }
if [[ " $scenes " == *" sinking "* ]] && [ -n "$HEAD_NOW" ]; then echo "$HEAD_NOW" > "$SINKING_STAMP"; fi
echo "pass side: passed, smoke and every scene green ($scenes )"
exit 0
