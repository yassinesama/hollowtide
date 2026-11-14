#!/bin/bash
# Refuses to open a copy of the game while another is open. Two copies alive at once (6 Nov 2026, 10:48, a proof run and make play
# four seconds apart) were first blamed for a screen server lockup; the report (14 Nov reading) shows one copy and the display off, so
# that rule was never proven. It stays the default.
# PARALLEL=2 (or 3: mac_smoke's side by side mode, opt in): test copies (started with -logFile) may run together, but never while his
# own game is open (a copy without -logFile), and his game is never opened on top of tests without saying so.
# Usage: tools/one-game.sh && open -n <app>   (the Makefile play targets call it first)
pids=$(pgrep -f "Hollowtide(UI)?[.]app/Contents/MacOS" 2>/dev/null)
[ -z "$pids" ] && exit 0
if [ "${PARALLEL:-1}" -ge 2 ] 2>/dev/null; then
  for p in $pids; do
    if ! ps -o command= -p "$p" | grep -q -- "-logFile"; then
      echo "his game is open (pid $p): no test copies while he plays."
      exit 1
    fi
  done
  exit 0
fi
echo "a copy of the game is already running (pid $pids). Quit it first; one copy at a time is the default (PARALLEL=2 for side by side tests)."
exit 1
