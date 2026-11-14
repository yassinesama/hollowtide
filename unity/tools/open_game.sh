#!/usr/bin/env bash
# Starts the Mac app for a tool run and waits for it to end. Always through open, so the game sits in
# its own process group: the panic of 2026-11-06 hit a game run directly from the terminal, in the
# terminal's group. The app keeps the screen on itself (KeepAwake.cs), no helper runs beside it.
# Usage: unity/tools/open_game.sh <most seconds> [app arguments]
# Exit 0 when the game quit by itself, 124 when it was stopped at the limit, 2 when it never started,
# 3 when a copy was already running. open cannot pass the game's own exit code on.
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
# The player's window settings back as they were when this run ends (window_keys.sh, 13 Nov).
winkeys="$(mktemp -t hollowtide-winkeys)"; bash "$ROOT/unity/tools/window_keys.sh" save "$winkeys"
trap 'bash "$ROOT/unity/tools/window_keys.sh" restore "$winkeys"' EXIT
# Which app: the full build by default; HOLLOWTIDE_APP=$ROOT/unity/build/mac-mono/Hollowtide.app runs the quick build (13 Nov evening).
# Both are Hollowtide.app, so the process checks below and one-game.sh see either copy.
APP="${HOLLOWTIDE_APP:-$ROOT/unity/build/mac/Hollowtide.app}"
[ -x "$APP/Contents/MacOS/Hollowtide" ] || { echo "open_game: no app at $APP" >&2; exit 2; }
limit="$1"; shift

bash "$ROOT/tools/one-game.sh" || exit 3
# The screen stays on from inside the app (KeepAwake.cs, 13 Nov): no caffeinate here, a helper in the terminal's group ending as the game quits locked the kernel.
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
# The focus goes back to what was in front for the first 20 s, inside this loop: no background helper that ends with the game
# (13 Nov, the kernel lockups: a process in the terminal's group ending as the game quits).
ends=$((SECONDS + ${limit%.*})); focus_until=$((SECONDS + 20))
while kill -0 "$pid" 2>/dev/null; do
  if [ "$SECONDS" -ge "$ends" ]; then
    kill "$pid"
    exit 124
  fi
  if [ -n "$front" ] && [ "$SECONDS" -lt "$focus_until" ]; then
    now="$(osascript -e 'tell application "System Events" to get the unix id of first process whose frontmost is true' 2>/dev/null)"
    [ "$now" = "$pid" ] && osascript -e "tell application id \"$front\" to activate" >/dev/null 2>&1
  fi
  sleep 0.5
done
