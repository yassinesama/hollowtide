#!/usr/bin/env bash
# The page in the iOS Simulator's real Safari (24 Nov: black screen on his iPhone). Opens the address in the booted simulator, takes a
# picture every 10 s for <seconds>, and keeps Safari's web content log lines (console messages, crashes, memory kills).
# Usage: sim_safari_watch.sh <url> <out folder> [seconds, 90]   (an iPhone simulator must be booted: xcrun simctl boot <device>)
set -u
url="$1"; out="$2"; secs="${3:-90}"
mkdir -p "$out"
xcrun simctl spawn booted log stream --level debug --style compact \
  --predicate 'process CONTAINS "WebContent" OR process CONTAINS "MobileSafari" OR eventMessage CONTAINS[c] "jetsam" OR eventMessage CONTAINS[c] "WebGL"' \
  > "$out/log.txt" 2>&1 &
logger=$!
xcrun simctl openurl booted "$url"
for ((s = 0; s <= secs; s += 10)); do
  xcrun simctl io booted screenshot "$out/at-$(printf '%03d' "$s").png" > /dev/null 2>&1
  sleep 10
done
kill "$logger" 2> /dev/null
echo "pictures and log in $out ($(wc -l < "$out/log.txt") log lines)"
grep -iE "error|exception|crash|jetsam|terminat|memory|webgl|unity" "$out/log.txt" | grep -v "^Filtering" | tail -30 | cut -c1-250
