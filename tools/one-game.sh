#!/bin/bash
# Says which copies of the game are open, then lets a new one start. Parallel copies are the default since 16 Nov 2026 (Yassine:
# "Just make it default to allow parallel"): a hidden test run must never stop him from opening his own game. The old one copy rule
# came from a 6 Nov screen lockup that was later read as one copy with the display off, so it was never proven.
# PARALLEL=1 brings the strict rule back for one call: refuse while any copy is open.
# Usage: tools/one-game.sh && open -n <app>   (the Makefile play targets call it first)
pids=$(pgrep -f "Hollowtide(UI)?[.]app/Contents/MacOS" 2>/dev/null)
[ -z "$pids" ] && exit 0
if [ "${PARALLEL:-2}" = "1" ]; then
  echo "a copy of the game is already running (pid $pids) and PARALLEL=1 asks for one copy at a time. Quit it first."
  exit 1
fi
for p in $pids; do
  if ps -o command= -p "$p" | grep -q -- "-logFile"; then
    echo "note: a hidden test copy is running (pid $p); opening beside it."
  else
    echo "note: another copy of your game is open (pid $p); opening a second one."
  fi
done
exit 0
