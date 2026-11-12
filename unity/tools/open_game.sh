#!/usr/bin/env bash
# Starts the Mac app for a tool run and waits for it to end. Always through open, so the game sits in
# its own process group: the panic of 2026-11-06 hit a game run directly from the terminal, in the
# terminal's group. caffeinate runs beside it, a separate process, and keeps the screen on.
# Usage: unity/tools/open_game.sh <most seconds> [app arguments]
# Exit 0 when the game quit by itself, 124 when it was stopped at the limit, 2 when it never started,
# 3 when a copy was already running. open cannot pass the game's own exit code on.
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="$ROOT/unity/build/mac/Hollowtide.app"
limit="$1"; shift

bash "$ROOT/tools/one-game.sh" || exit 3
caffeinate -u -t 5
# Never takes the focus (Yassine, 11 Nov night: "each time it starts the game it takes the focus"): open -g keeps the
# window behind, and if Unity still brings itself to the front, the app that was in front gets it straight back.
# Rendering goes on behind (Player settings: runInBackground and visibleInBackground are on).
front="$(osascript -e 'tell application "System Events" to get the bundle identifier of first process whose frontmost is true' 2>/dev/null)"
# 12 Nov: opened in front for a moment, then the focus goes straight back (below). A window opened behind (-g) was never
# focused, so the app kept vsync on for a window macOS did not show and froze at start (feel's hang sample, 12 Nov).
# Once it has had the focus and lost it, the app runs unfocused with vsync off. FrameCap fixes this inside the app in the
# next build; then -g can come back.
open -n "$APP" --args "$@"
pid=""
for _ in $(seq 1 60); do
  pid="$(pgrep -n -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide')"
  [ -n "$pid" ] && break
  sleep 0.5
done
[ -z "$pid" ] && { echo "the game did not start"; exit 2; }
echo "$pid"
caffeinate -d -i -w "$pid" &
if [ -n "$front" ]; then
  ( for _ in $(seq 1 40); do
      kill -0 "$pid" 2>/dev/null || break
      now="$(osascript -e 'tell application "System Events" to get the unix id of first process whose frontmost is true' 2>/dev/null)"
      [ "$now" = "$pid" ] && osascript -e "tell application id \"$front\" to activate" >/dev/null 2>&1
      sleep 0.5
    done ) &
fi
ends=$((SECONDS + ${limit%.*}))
while kill -0 "$pid" 2>/dev/null; do
  if [ "$SECONDS" -ge "$ends" ]; then
    kill "$pid"
    exit 124
  fi
  sleep 0.5
done
