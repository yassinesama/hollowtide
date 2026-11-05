#!/usr/bin/env bash
# One batch under one grant: Mac build with its smoke, a shot set, then the icons. Stops at the first failure.
# Usage: unity/tools/with-lock.sh unity/tools/build_set.sh <shot list> <out folder>
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
UNITY=/Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity

echo "$(date +%H:%M:%S) build and smoke"
make -C "$ROOT" --no-print-directory mac-steps > "$ROOT/unity/Logs/build-set.log" 2>&1 || { echo "build or smoke failed, see $ROOT/unity/Logs/build-set.log"; tail -3 "$ROOT/unity/Logs/build-set.log" | cut -c1-200; exit 1; }
tail -2 "$ROOT/unity/Logs/build-set.log" | cut -c1-160

echo "$(date +%H:%M:%S) shots"
python3 -I "$ROOT/unity/tools/shot_set.py" "$1" "$2" || echo "some shots failed, going on to the icons"

echo "$(date +%H:%M:%S) icons"
"$UNITY" -batchmode -quit -projectPath "$ROOT/unity" -executeMethod Hollowtide.World.Editor.IconRender.All -logFile "$ROOT/unity/Logs/icons.log" > /dev/null 2>&1 || { echo "icons failed, see $ROOT/unity/Logs/icons.log"; exit 1; }
grep "icons:" "$ROOT/unity/Logs/icons.log" | cut -c1-160
echo "$(date +%H:%M:%S) batch done"
