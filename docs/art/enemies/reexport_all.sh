#!/bin/bash
# Wait for unity/.build-lock to clear, then re-export feel's three enemies against content's current creature_palette.png.
# Each export also refuses on its own if the lock comes back.
REPO=/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide
HERE=$REPO/docs/art/enemies
BLENDER=/Applications/Blender.app/Contents/MacOS/Blender
while [ -e "$REPO/unity/.build-lock" ]; do sleep 20; done
echo "$(date +%T) lock clear, exporting"
for script in build_ram_carrier.py build_skeleton_catapult_v2.py build_exploder.py; do
  while [ -e "$REPO/unity/.build-lock" ]; do sleep 20; done
  ENEMY_EXPORT=1 ENEMY_PALETTE_REPORT=1 "$BLENDER" -b --python-exit-code 1 -P "$HERE/$script" 2>&1 | grep -E "PALETTE|exported|rror|lock"
  echo "$(date +%T) $script exit ${PIPESTATUS[0]}"
done
