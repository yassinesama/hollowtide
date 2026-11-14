#!/usr/bin/env bash
# Keeps the player's own window settings safe from tool runs (13 Nov, Yassine: "the game started in a small window").
# Unity writes the window size of every run into the app's preferences (com.hollowtide.game, the "Screenmanager" keys) when
# it quits, after anything the game itself can do, so a tool run at 960 x 540 left his next launch starting at 960 x 540.
# A launching script saves the keys before it opens the app and puts them back when it ends.
# Usage: window_keys.sh save <file> | restore <file>   (restore waits for every tool run to exit, then reads the keys back)
set -u
DOMAIN=com.hollowtide.game
KEYS=("Screenmanager Resolution Width" "Screenmanager Resolution Height" "Screenmanager Fullscreen mode" "Screenmanager Resolution Use Native" "Screenmanager Window Position X" "Screenmanager Window Position Y" "hollowtide.windowed")
what="$1"; file="$2"

if [ "$what" = save ]; then
  : > "$file"
  for k in "${KEYS[@]}"; do
    if v="$(defaults read "$DOMAIN" "$k" 2>/dev/null)"; then printf '%s\t%s\n' "$k" "$v" >> "$file"; else printf '%s\t-\n' "$k" >> "$file"; fi
  done
  exit 0
fi

if [ "$what" = restore ]; then
  [ -f "$file" ] || exit 0
  # Unity writes the keys as the app goes down, after anything the game can do: restore only once every tool run (they all pass
  # -logFile; the player's own launch never does) has fully exited, up to 60 s. Still running then: say so and leave the file
  # for a later restore (13 Nov: mac_smoke's 960 x 540 window was left in his keys and his next launch booted in it).
  for _ in $(seq 1 120); do
    pgrep -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide.*-logFile' > /dev/null || break
    sleep 0.5
  done
  if pgrep -f 'Hollowtide[.]ap[p]/Contents/MacOS/Hollowtide.*-logFile' > /dev/null; then
    echo "window keys: FAIL, a tool run is still open after 60 s; the player's keys are not restored yet ($file)"
    exit 1
  fi
  while IFS=$'\t' read -r k v; do
    if [ "$v" = "-" ]; then defaults delete "$DOMAIN" "$k" > /dev/null 2>&1; else defaults write "$DOMAIN" "$k" -int "$v"; fi
  done < "$file"
  # Read back after the restore: each key as saved, or absent as it was.
  bad=""
  while IFS=$'\t' read -r k v; do
    now="$(defaults read "$DOMAIN" "$k" 2>/dev/null || echo -)"
    [ "$now" = "$v" ] || bad="$bad $k=$now (want $v);"
  done < "$file"
  if [ -n "$bad" ]; then echo "window keys: FAIL after restore:$bad"; exit 1; fi
  echo "window keys: ok, the player's window settings are back ($(defaults read "$DOMAIN" "Screenmanager Resolution Width" 2>/dev/null || echo none) x $(defaults read "$DOMAIN" "Screenmanager Resolution Height" 2>/dev/null || echo none), mode $(defaults read "$DOMAIN" "Screenmanager Fullscreen mode" 2>/dev/null || echo none))"
  rm -f "$file"
  exit 0
fi

echo "usage: window_keys.sh save|restore <file>" >&2
exit 2
