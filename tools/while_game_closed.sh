#!/bin/bash
# Runs a heavy command only while his game stays closed: waits for it to be closed first, then checks every 5 s during the run,
# and stops the whole command (and everything it started) the moment his game opens. His game always wins.
# Usage: tools/while_game_closed.sh <command> [arguments...]
# Exit: the command's own exit code, or 75 when his game opened and the command was stopped (run it again later).
# 26 Nov (FTT-089, Codex review): make sim-test checked once before starting, so a game opened a minute later ran beside the tests.
# 28 Nov (shift-audit): our own proof app in unity/build/mac-side is never his game. A proof run wrapped in this stopped itself twice,
# 2 s in, on the app it had just started. (A proof run checks for his game itself: put only wait_game_closed.sh in front of it.)
here="$(cd "$(dirname "$0")" && pwd)"
# GAME_WAIT_MAX: how long to wait for his game to close before giving up (default an hour; the push passes its own quiet limit).
# 28 Nov evening (his order: runs go on while he plays): the switch in tools/beside_his_game.sh on, the command runs unwatched.
if bash "$here/beside_his_game.sh"; then exec "$@"; fi
bash "$here/wait_game_closed.sh" "${GAME_WAIT_MAX:-3600}" || exit 1
games() { ps -Ao pid=,comm= | awk '$2 ~ /Hollowtide(UI)?\.app\/Contents\/MacOS\/Hollowtide(UI)?$/ && $2 !~ /\/unity\/build\/mac-side\//'; }
set -m                      # the command gets its own process group, so one kill stops it and its children (dotnet's test host)
"$@" &
pid=$!
while kill -0 "$pid" 2>/dev/null; do
  if [ -n "$(games)" ]; then
    # Said on both outputs so a log, a bot chunk's report and the terminal all show it. The learners save their state through a
    # temporary file and a move, and resume from it, so a stopped chunk loses only its own unsaved minutes, never the saved state.
    echo "$(date +%H:%M:%S) STOPPED, his game opened: this run never goes beside his game. Run it again when he is done: $*" | tee /dev/stderr
    kill -TERM -- "-$pid" 2>/dev/null
    sleep 5
    kill -KILL -- "-$pid" 2>/dev/null
    wait "$pid" 2>/dev/null
    exit 75
  fi
  sleep 5
done
wait "$pid"
