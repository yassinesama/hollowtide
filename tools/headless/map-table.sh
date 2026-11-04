#!/bin/bash
# Plays the bot on several maps, rings and seeds and prints one line per map and ring: how each seed ended.
# Usage: tools/headless/map-table.sh [maps (default gen-1..gen-5 and first)] [seeds (default "1 2 3")] [rings (default "0 3")]
# Example: tools/headless/map-table.sh "gen-1 gen-2" "1 2 3 4" "0"
# CONTENT=/some/content/folder uses that content instead of the repo's (to measure the sim against committed content).
# Each cell is W6 (won on day 6) or L4 (lost on day 4), from the honest run (the bot plays until it wins or the fire goes out).
set -u
here="$(cd "$(dirname "$0")" && pwd)"
dotnet="${DOTNET:-/Users/yassineboujida/.dotnet/dotnet}"
maps="${1:-gen-1 gen-2 gen-3 gen-4 gen-5 first}"
seeds="${2:-1 2 3}"
rings="${3:-0 3}"
"$dotnet" build -c Release "$here" -nologo -v q > /dev/null || { echo "build failed"; exit 1; }
for ring in $rings; do
  for map in $maps; do
    line="ring $ring  $(printf '%-6s' "$map"):"
    wins=0
    for seed in $seeds; do
      out="$("$dotnet" run -c Release --no-build --project "$here" -- run --map "$map.json" --ring "$ring" --seed "$seed" ${CONTENT:+--content "$CONTENT"} 2>&1 | grep -m1 -E 'RUN (WON|LOST)|FAILED')"
      day="$(echo "$out" | sed -n 's/.*day \([0-9]*\) RUN.*/\1/p')"
      if echo "$out" | grep -q "RUN WON"; then cell="W$day"; wins=$((wins + 1)); elif echo "$out" | grep -q "RUN LOST"; then cell="L$day"; else cell="??"; fi
      line="$line $cell"
    done
    echo "$line   ($wins won)"
  done
done
