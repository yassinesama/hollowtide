#!/bin/bash
# Puts the side build (unity/build/mac-side, proven by pass_side.sh) into the folder he plays from (unity/build/mac-mono).
# 19 Nov, shift-audit: the swap was done by hand; written down so it is done the same way each time.
#
#   bash unity/tools/swap_side.sh
#
# Rules it keeps (18 Nov, after a swap under a running game): his game must be closed, checked twice ten seconds apart;
# the app that was there and had passed its smoke goes to unity/build/last-good first (one copy); the new app gets a
# quick smoke stamp, so `make play-quick` opens it. Only a build shift-game-design agreed to is swapped.
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SIDE="$ROOT/unity/build/mac-side"
MONO="$ROOT/unity/build/mac-mono"
games() { pgrep -fl "Hollowtide[.]app/Contents/MacOS" | grep -v pgrep; }

[ -d "$SIDE/Hollowtide.app" ] || { echo "swap: no app in $SIDE"; exit 1; }
for check in 1 2; do
  if [ -n "$(games)" ]; then echo "swap: a Hollowtide game is running, nothing swapped"; games | cut -c1-120; exit 75; fi
  [ "$check" -eq 1 ] && sleep 10
done
mkdir -p "$MONO"
bash "$ROOT/unity/tools/last_good.sh" keep "$MONO"
if [ -d "$MONO/Hollowtide.app" ]; then find "$MONO/Hollowtide.app" -delete; fi          # an app that had not passed: replaced
for extra in "$MONO"/Hollowtide_BurstDebugInformation_DoNotShip; do [ -d "$extra" ] && find "$extra" -delete; done
if [ -n "$(games)" ]; then echo "swap: his game opened during the swap, stopped before copying"; exit 75; fi
cp -R "$SIDE/Hollowtide.app" "$MONO/Hollowtide.app" || { echo "swap: copy failed"; exit 1; }
[ -d "$SIDE/Hollowtide_BurstDebugInformation_DoNotShip" ] && cp -R "$SIDE/Hollowtide_BurstDebugInformation_DoNotShip" "$MONO/"
# cp gives the program a new time only if it copies it afresh; the stamp is written from the file as it now stands.
bash "$ROOT/unity/tools/last_good.sh" passed "$MONO" quick
echo "swap: done, $(tail -1 "$MONO/smoke-passed.txt")"
