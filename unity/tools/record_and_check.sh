#!/usr/bin/env bash
# Records bot games for the replay viewer and checks each one replays exactly (13 Nov). For each "personality seed map id":
# botrun.sh records it in the app, then the parade's "replay" scene plays it with only that game in view (the others are set
# aside in replays-aside/ for the check and put back after).
# Usage: unity/tools/with-lock.sh bash unity/tools/record_and_check.sh "yassine 9 maps/valley yassine-valley-9" ...
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
DATA="$HOME/Library/Application Support/hollowtide/Hollowtide"
bad=0
for game in "$@"; do
  set -- $game
  personality="$1"; seed="$2"; map="$3"; id="$4"
  echo "== $id"
  if ! bash "$ROOT/unity/tools/botrun.sh" "$personality" "$seed" "$map" "$id"; then bad=1; continue; fi
  mkdir -p "$DATA/replays-aside"
  for d in "$DATA/replays"/*/; do n="$(basename "$d")"; [ "$n" != "$id" ] && mv "$d" "$DATA/replays-aside/$n"; done
  bash "$ROOT/unity/tools/parade.sh" replay | grep -E "^parade replay|^parade: " || bad=1
  for d in "$DATA/replays-aside"/*/; do [ -d "$d" ] && mv "$d" "$DATA/replays/$(basename "$d")"; done
done
exit "$bad"
