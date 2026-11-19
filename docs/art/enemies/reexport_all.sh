#!/bin/bash
# Wait for unity/.build-lock to clear, then re-export feel's three enemies against content's current creature_palette.png.
# Each export also refuses on its own if the lock comes back.
# When all three succeed, the palette's sha1 is written to Art/Feel/enemies/palette.sha1, so content's audit can tell when the palette changed after the last export.
REPO=/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide
HERE=$REPO/docs/art/enemies
BLENDER=/Applications/Blender.app/Contents/MacOS/Blender
PALETTE=$REPO/unity/Assets/Hollowtide/Art/Models/creatures/creature_palette.png
STAMP=$REPO/unity/Assets/Hollowtide/Art/Feel/enemies/palette.sha1
while [ -e "$REPO/unity/.build-lock" ]; do sleep 20; done
echo "$(date +%T) lock clear, exporting"
BEFORE=$(shasum -a 1 "$PALETTE" | cut -d' ' -f1)
FAILED=0
for script in build_ram_carrier.py build_skeleton_catapult_v2.py build_exploder.py; do
  while [ -e "$REPO/unity/.build-lock" ]; do sleep 20; done
  ENEMY_EXPORT=1 ENEMY_PALETTE_REPORT=1 "$BLENDER" -b --python-exit-code 1 -P "$HERE/$script" 2>&1 | grep -E "PALETTE|exported|rror|lock"
  code=${PIPESTATUS[0]}
  echo "$(date +%T) $script exit $code"
  [ "$code" -eq 0 ] || FAILED=1
done
AFTER=$(shasum -a 1 "$PALETTE" | cut -d' ' -f1)
if [ "$FAILED" -ne 0 ]; then
  echo "an export failed: palette.sha1 left as it was"
  exit 1
fi
if [ "$BEFORE" != "$AFTER" ]; then
  echo "the palette changed during the exports: palette.sha1 left as it was, run again"
  exit 1
fi
while [ -e "$REPO/unity/.build-lock" ]; do sleep 20; done
echo "$AFTER" > "$STAMP"
echo "$(date +%T) wrote palette.sha1 $AFTER"
