#!/bin/bash
# The bar icons, from the content as it is now. Run by `make icons`, under one lock and one grant.
# Usage: icons.sh <unity binary> <unity project> <logs folder>
#
# 25 Nov (shift-audit): the icon pass reads Unity's own copy of content/ (Bridge/Resources/Content), which a batch run
# never refreshes (ContentCopy runs on the editor's delayCall or before a build). The first run that day drew from old
# content and made none of the four new tower step icons. So the copy is refreshed first, in its own Unity start.
set -euo pipefail
UNITY="$1"
PROJECT="$2"
LOGS="$3"

echo "$(date +%H:%M:%S) icons: refreshing Unity's copy of content/"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod Hollowtide.Bridge.Editor.ContentCopy.CopyFromMenu -logFile "$LOGS/icons-content.log"
grep "content source\|content copied\|content folder not found" "$LOGS/icons-content.log"

# 26 Nov (FTT-089): the icons find a model by name in ArtTable.asset, which only a build refilled. Two new plank models
# (ballista_mast_plank, volley_tower_plank) were imported but missing from it, so their icons were the plain tower's picture.
echo "$(date +%H:%M:%S) icons: refreshing the list of models (ArtTable)"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod Hollowtide.World.Editor.MainScene.FillArtTable -logFile "$LOGS/icons-arttable.log"
grep "art table:" "$LOGS/icons-arttable.log"

echo "$(date +%H:%M:%S) icons: drawing the icons"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod Hollowtide.World.Editor.IconRender.All -logFile "$LOGS/icons.log"
grep "icons:" "$LOGS/icons.log"
echo "$(date +%H:%M:%S) icons: done"
