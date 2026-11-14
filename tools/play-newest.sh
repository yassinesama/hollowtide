#!/bin/bash
# Opens the newest of the game builds given as arguments and says which one.
# Usage: tools/play-newest.sh <app> [<app> ...]
newest=""
for app in "$@"; do
  exe="$app/Contents/MacOS/Hollowtide"
  [ -f "$exe" ] || continue
  if [ -z "$newest" ] || [ "$exe" -nt "$newest/Contents/MacOS/Hollowtide" ]; then
    newest="$app"
  fi
done
if [ -z "$newest" ]; then
  echo "no build of the game found"
  exit 2
fi
echo "opening the newest build: $newest"
open -n "$newest"
