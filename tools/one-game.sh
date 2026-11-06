#!/bin/bash
# Refuses to open a second copy of the game. Two copies alive at once (6 Nov 2026, 10:48, a proof run and
# make play four seconds apart) jammed the Mac's screen server and the Mac panicked; mac-freeze-hunt read the panic.
# Usage: tools/one-game.sh && open -n <app>   (the Makefile play targets call it first)
alive=$(pgrep -f "Hollowtide(UI)?[.]app/Contents/MacOS" 2>/dev/null)
if [ -n "$alive" ]; then
  echo "a copy of the game is already running (pid $alive). Quit it first; two copies at once crashed the Mac on 6 Nov."
  exit 1
fi
exit 0
