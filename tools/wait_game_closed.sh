#!/bin/bash
# Waits while his game (or any Hollowtide app) is open, then returns. Heavy runs that do not refuse outright, such as
# make sim-test, call it first so they never run beside his game.
# Usage: tools/wait_game_closed.sh [max seconds, default 3600]
# 26 Nov (FTT-089): make sim-test had no such wait. Matches the app's own program path (ps comm), as pass_side.sh does, so a
# shell whose command line only mentions the name does not count.
max="${1:-3600}"
games() { ps -Ao pid=,comm= | awk '$2 ~ /Hollowtide(UI)?\.app\/Contents\/MacOS\/Hollowtide(UI)?$/'; }
waited=0
while [ -n "$(games)" ]; do
  if [ "$waited" -ge "$max" ]; then echo "$(date +%H:%M:%S) his game is still open after $max s, giving up"; exit 1; fi
  [ $((waited % 300)) -eq 0 ] && echo "$(date +%H:%M:%S) his game is open, waiting for it to close"
  sleep 15; waited=$((waited + 15))
done
[ "$waited" -gt 0 ] && echo "$(date +%H:%M:%S) his game closed after $waited s"
exit 0
