#!/bin/bash
# Runs proof scenes several times on one built app and keeps every run's log, to tell a scene that flips from one that is red every
# time (28 Nov, FTT-413: one red against one green was not enough to blame a commit).
#   bash unity/tools/with-lock.sh bash unity/tools/parade_repeat.sh <app> <times> <keep folder> <scene> [scene ...]
# Each run's log is copied to <keep folder>/<scene>-<n>.log and its verdict line printed.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="$1"; TIMES="$2"; KEEP="$3"; shift 3
# parade.sh finds the started game by a path ending in Hollowtide.app (28 Nov: a copy named otherwise "did not start" every time).
case "$APP" in */Hollowtide.app) ;; *) echo "parade_repeat: the app must be named Hollowtide.app (put a copy in its own folder)"; exit 2 ;; esac
mkdir -p "$KEEP"
for n in $(seq 1 "$TIMES"); do
  for scene in "$@"; do
    PARADE_APP="$APP" bash "$ROOT/unity/tools/parade.sh" "$scene" > "$KEEP/$scene-$n.out" 2>&1
    cp "$ROOT/unity/Logs/parade/$scene.log" "$KEEP/$scene-$n.log" 2>/dev/null
    echo "$(date +%H:%M:%S) run $n of $scene: $(grep -E "FAIL|stopped|never finished" "$KEEP/$scene-$n.out" | head -3 | tr '\n' ' ')$(grep -q -E "FAIL|stopped|never finished" "$KEEP/$scene-$n.out" || echo green)"
  done
done
