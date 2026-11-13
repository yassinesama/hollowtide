#!/usr/bin/env bash
# Loads a game state saved by another runtime in the built app, with no window, prints its hash and the hash after 600 ticks
# (13 Nov, sim's cross-runtime save proof). BOTRUN_APP picks the build (the IL2CPP one: unity/build/mac-il2cpp/Hollowtide.app).
# Usage: unity/tools/with-lock.sh bash unity/tools/statecheck.sh <state file> <map>
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# The player's window settings back as they were when this run ends (window_keys.sh, 13 Nov).
winkeys="$(mktemp -t hollowtide-winkeys)"; bash "$ROOT/unity/tools/window_keys.sh" save "$winkeys"
trap 'bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"' EXIT
APP="${BOTRUN_APP:-$ROOT/unity/build/mac/Hollowtide.app}"
state="${1:?state file}"; map="${2:?map}"
log="$ROOT/unity/Logs/statecheck-$(basename "$(dirname "$(dirname "$(dirname "$APP")")")").log"
rm -f "$log"
if ! bash "$ROOT/tools/one-game.sh"; then echo "statecheck held (a game is open)"; exit 2; fi
open -g -n "$APP" --args -batchmode -nographics -mute -ApplePersistenceIgnoreState YES -logFile "$log" -map "$map" -statecheck "$state"
for _ in $(seq 1 60); do pid="$(pgrep -n -f "Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide.*$(basename "$log")")"; [ -n "$pid" ] && break; sleep 0.5; done
while kill -0 "${pid:-0}" 2>/dev/null; do sleep 1; done
grep -h "^statecheck" "$log" || { echo "statecheck: no result, log $log"; exit 1; }
