#!/bin/bash
# The final build (27 Nov, FTT-241, shift-audit): everything a final build needs, in order, under ONE lock and one grant.
#   bash unity/tools/with-lock.sh bash unity/tools/final_build.sh <commit> <scene> [<scene> ...]
# 1. Icons drawn from the commit's content. A picture the icon maker writes BLANK (it says so in unity/Logs/icons.log) is put back to the
#    last commit's picture, so a build never carries an empty icon (27 Nov: heavy_runner and raider come out blank on every icons run).
# 2. The Mac side build with its smoke and the scenes named (pass_side.sh, without ICONS: step 1 did them).
# 3. The web build of the same commit on the same content export (MainScene.Web into unity/build/web-main), then the folder that would go
#    online, made by web_deploy.py --no-upload (unity/build/web). Nothing is uploaded.
# Each step says when it starts and ends. Stops at the first step that fails.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
UNITY=/Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity
SIM="${1:?usage: final_build.sh <commit> <scene> ...}"; shift
say() { echo "$(date +%H:%M:%S) final: $*"; }

CH=$(git -C "$ROOT" log -1 --format=%h "$SIM" -- content)
export HOLLOWTIDE_CONTENT_DIR="$ROOT/unity/build/content-export/content-$CH"
if [ ! -d "$HOLLOWTIDE_CONTENT_DIR" ]; then mkdir -p "$HOLLOWTIDE_CONTENT_DIR"; git -C "$ROOT" archive "$CH" content | tar -x -C "$HOLLOWTIDE_CONTENT_DIR" --strip-components=1; fi
say "commit $SIM, content $CH from $HOLLOWTIDE_CONTENT_DIR"

# WEB_ONLY=1 (28 Nov): the Mac build of this commit is already proven and swapped; only the web build, on the same commit's rules
# and content (sim-sync first, so the web build never carries another commit's rules).
if [ "${WEB_ONLY:-0}" = 1 ]; then
  make -C "$ROOT" --no-print-directory sim-sync SIM_REF="$SIM" > /dev/null || { say "web: sim-sync failed"; exit 1; }
  say "web only: icons and the Mac build skipped"
else

say "icons: drawing"
make -C "$ROOT" --no-print-directory sim-sync SIM_REF="$SIM" > /dev/null || { say "icons: sim-sync failed"; exit 1; }
bash "$ROOT/unity/tools/icons.sh" "$UNITY" "$ROOT/unity" "$ROOT/unity/Logs" > /dev/null 2>&1 || { say "icons: the icon run failed, see unity/Logs/icons.log"; exit 1; }
say "icons: $(grep -h "pictures written" "$ROOT/unity/Logs/icons.log" | tail -1)"
for name in $(grep -ho "BLANK [A-Za-z0-9_]*\.png" "$ROOT/unity/Logs/icons.log" | sed 's/BLANK //' | sort -u); do
  for path in $(git -C "$ROOT" ls-files "unity/Assets/Hollowtide/UI/Resources/Icons/*/$name"); do
    git -C "$ROOT" checkout -- "$path" && say "icons: $name came out blank, kept the committed picture ($path)"
  done
done

say "mac: side build and scenes"
bash "$ROOT/unity/tools/pass_side.sh" "$SIM" "$@"; rc=$?
# 76: built beside his open game (ALLOW_BESIDE_GAME=1, his order 27 Nov "prepare the next build while I play"): the smoke and the scenes
# wait for his game to close (PARADE_APP=unity/build/mac-side/Hollowtide.app bash unity/tools/parade.sh <scenes>); the web build goes on.
if [ $rc = 76 ]; then say "mac: built beside his open game, not proven yet (smoke and scenes once he closes it)"
elif [ $rc != 0 ]; then say "mac: the side build or a scene failed, no web build"; exit 1
else say "mac: passed"; fi
# NO_WEB=1 (27 Nov, his order "bugs first, no web until I ask"): a proof build of the Mac only.
[ "${NO_WEB:-0}" = 1 ] && { say "web: skipped (NO_WEB=1)"; exit 0; }
fi

say "web: building"
"$UNITY" -batchmode -quit -projectPath "$ROOT/unity" -executeMethod Hollowtide.World.Editor.MainScene.Web -logFile "$ROOT/unity/Logs/build-main-web.log" || { say "web: the Unity web build failed, see unity/Logs/build-main-web.log"; exit 1; }
grep -q "error CS" "$ROOT/unity/Logs/build-main-web.log" && { say "web: compile errors in unity/Logs/build-main-web.log"; exit 1; }
say "web: built into unity/build/web-main"
python3 -I "$ROOT/game/tools/web_deploy.py" --no-upload || { say "web: web_deploy --no-upload failed"; exit 1; }
say "web: ready in unity/build/web (not uploaded)"
