#!/bin/bash
# Stage one tower on the equilibrium map beside the enemies' road, send a wave, and grab a burst of
# frames into one contact sheet, to prove an effect on screen.
# Usage: effect_burst.sh <name> <tower kind> [ammo item] [enemy kind] [wait seconds]
# Example: effect_burst.sh fireball catapult fire_pot husk 50
set -e
name=$1; tower=$2; ammo=${3:-}; enemy=${4:-husk}; wait=${5:-50}
repo=$(cd "$(dirname "$0")/../.." && pwd)
out=${OUT_DIR:-/tmp}/burst-$name
mkdir -p "$out"
feed=""
if [ -n "$ammo" ]; then feed="&feed=$tower.$ammo"; fi
url="http://127.0.0.1:8767/index.html?map=equilibrium&speed=3&zoom=13&at=-22_-3&place=${tower}_${POS:--22_-6}&fill=1${feed}&spawn=${enemy}_30&reveal=1"
echo "$(date +%H:%M:%S) effect burst $name: $tower ${ammo:-first ammo}, $enemy x30, frames from ${wait}s"
CONSOLE="place|feed" python3 -I "$repo/game/tools/web_shot.py" "$url" "$out/f.png" "$wait" 16 0.4 | grep -E "console: (place|feed)" | sort -u || true
python3 -I "$repo/game/tools/contact_sheet.py" "$out/sheet.png" $(for i in $(seq 1 16); do echo "$out/f-$i.png"; done)
echo "$(date +%H:%M:%S) effect burst $name: sheet $out/sheet.png"
