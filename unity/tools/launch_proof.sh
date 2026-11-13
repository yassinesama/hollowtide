#!/usr/bin/env bash
# The start freeze proof (12 Nov): launches the Mac app N times in a row, each opened behind the other windows (open -g, never
# focused, small window), the case that froze before FrameCap stopped waiting for screen refreshes in a window nobody sees.
# Each run measures 10 s of frames (perflog) and takes one picture, then quits by itself. A run that never gets its picture
# within the limit is a freeze: it is stopped and counted. Muted, never takes the focus, never runs beside the player's game.
# Usage: unity/tools/with-lock.sh bash unity/tools/launch_proof.sh <out folder> [runs, default 10]
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# The player's window settings back as they were when this run ends (window_keys.sh, 13 Nov).
winkeys="$(mktemp -t hollowtide-winkeys)"; bash "$ROOT/unity/tools/window_keys.sh" save "$winkeys"
trap 'bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"' EXIT
APP="$ROOT/unity/build/mac/Hollowtide.app"
out="$1"; runs="${2:-10}"; limit=60
mkdir -p "$out"
# The screen stays on from inside the app (KeepAwake.cs, 13 Nov): no caffeinate here, a helper in the terminal's group ending as the game quits locked the kernel.
echo "$(date +%H:%M:%S) launch proof: $runs launches behind other windows, app built $(stat -f %Sm "$APP/Contents/MacOS/Hollowtide")"
froze=0
for i in $(seq 1 "$runs"); do
  if ! bash "$ROOT/tools/one-game.sh"; then echo "runs held (a game is open)"; exit 0; fi
  log="$out/launch-$i.log"; pic="$out/launch-$i.png"
  open -g -n "$APP" --args -mute -screen-width 640 -screen-height 360 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES \
    -logFile "$log" -switch map=maps/valley -switch speed=1 -switch perflog=2 -worldshot "$pic" 14
  pid=""
  for _ in $(seq 1 60); do
    pid="$(pgrep -n -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide')"
    [ -n "$pid" ] && break
    sleep 0.5
  done
  if [ -z "$pid" ]; then echo "$(date +%H:%M:%S) run $i: the game did not start"; froze=$((froze + 1)); continue; fi
  ends=$((SECONDS + limit)); stopped=0
  while kill -0 "$pid" 2>/dev/null; do
    if [ "$SECONDS" -ge "$ends" ]; then kill "$pid"; stopped=1; break; fi
    sleep 0.5
  done
  cap="$(grep -m1 'frame cap:' "$log" 2>/dev/null | cut -c1-80)"
  perf="$(grep -m1 '^perf:' "$log" 2>/dev/null | cut -d, -f1-2)"
  if [ "$stopped" = 1 ] || [ ! -f "$pic" ]; then
    froze=$((froze + 1)); echo "$(date +%H:%M:%S) run $i: FROZE (no picture after ${limit}s); $cap; ${perf:-no perf line}"
  else
    echo "$(date +%H:%M:%S) run $i: ok; $cap; $perf"
  fi
done
echo "$(date +%H:%M:%S) launch proof: $((runs - froze)) of $runs ran, $froze froze"
[ "$froze" = 0 ]
