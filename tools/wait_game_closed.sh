#!/bin/bash
# Waits while his game (or any Hollowtide app) is open, then returns. Heavy runs that do not refuse outright, such as
# make sim-test, call it first so they never run beside his game.
# Usage: tools/wait_game_closed.sh [max seconds, default 3600]
# 26 Nov (FTT-089): make sim-test had no such wait. Matches the app's own program path (ps comm), as pass_side.sh does, so a
# shell whose command line only mentions the name does not count.
# 28 Nov (shift-audit): when his game was open, it must then stay closed for GAME_SETTLE seconds (60) before this returns, so a
# restart of his game is not taken for the end of his session. Our own proof app in unity/build/mac-side is never his game.
# 28 Nov evening (his order: runs go on while he plays): the switch in tools/beside_his_game.sh on, nothing waits for his game.
if bash "$(cd "$(dirname "$0")" && pwd)/beside_his_game.sh"; then exit 0; fi
max="${1:-3600}"
settle="${GAME_SETTLE:-60}"
games() { ps -Ao pid=,comm= | awk '$2 ~ /Hollowtide(UI)?\.app\/Contents\/MacOS\/Hollowtide(UI)?$/ && $2 !~ /\/unity\/build\/mac-side\//'; }
waited=0
while :; do
  while [ -n "$(games)" ]; do
    if [ "$waited" -ge "$max" ]; then echo "$(date +%H:%M:%S) his game is still open after $max s, giving up"; exit 1; fi
    [ $((waited % 300)) -eq 0 ] && echo "$(date +%H:%M:%S) his game is open, waiting for it to close"
    sleep 15; waited=$((waited + 15))
  done
  [ "$waited" -eq 0 ] && exit 0
  # It was open: it must stay closed for the settle time, else wait again.
  calm=0
  while [ "$calm" -lt "$settle" ] && [ -z "$(games)" ]; do sleep 5; calm=$((calm + 5)); waited=$((waited + 5)); done
  if [ "$calm" -ge "$settle" ]; then echo "$(date +%H:%M:%S) his game closed and stayed closed $settle s (waited $waited s)"; exit 0; fi
  echo "$(date +%H:%M:%S) his game opened again within $settle s, waiting again"
done
