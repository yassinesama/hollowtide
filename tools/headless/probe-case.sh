#!/bin/bash
# Probe one of Yassine's belt drags on his layout (14 Nov, HisBuilds): replay his log with no waves up to the tick before the drag, Check the
# drag (one log line in a file), and print the belt tiles and buildings around a spot after the last command there.
# Usage: probe-case.sh <log> <probe-file> <up-to-tick> <x,y,r around> [rules-at-tick,level]
log="$1"; probe="$2"; upto="$3"; around="$4"; rules="$5"
dll="$(dirname "$0")/bin/Debug/net8.0/Hollowtide.Headless.dll"
out="$(mktemp)"
REPLAY_PEACE=1 REPLAY_FIREON=1 REPLAY_UPTO="$upto" REPLAY_PROBE="$probe" REPLAY_RULESAT="$rules" REPLAY_TRACE="$around,$((upto - 3000)),$upto" \
  /Users/yassineboujida/.dotnet/dotnet "$dll" replay "$log" > "$out"
grep -E "PROBE|^  points|^  tile|ended|refused of" "$out"
last=$(grep -n "^---" "$out" | tail -1 | cut -d: -f1)
[ -n "$last" ] && sed -n "${last},\$p" "$out" | grep -E "^---|^    "
rm -f "$out"
