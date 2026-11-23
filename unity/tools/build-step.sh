#!/usr/bin/env bash
# One build at a time inside a shared lock turn (23 Nov, concept-learner: at 10:55 both learners built tools/headless Release at the
# same moment and one failed with MSB3030, "could not copy .../apphost"; two builds of one project trip on each other's files).
# Runs its command while holding a small mutex folder, so the two learners build one after the other, then play side by side.
# Usage: bash unity/tools/build-step.sh <command> [arguments...]   (for example: "$dotnet" build -c Release <project>)
# BUILD_LOCK_DIR (tests only): the folder holding the mutex instead of unity/. unity/tools/lock_order_check.sh proves it.
set -uo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
STEP="${BUILD_LOCK_DIR:-$HERE}/.build-step"
said=0
until mkdir "$STEP" 2>/dev/null; do
  p="$(cat "$STEP/pid" 2>/dev/null)"
  if [ -n "$p" ] && ! kill -0 "$p" 2>/dev/null; then find "$STEP" -delete 2>/dev/null; continue; fi
  if [ -z "$p" ] && [ -n "$(find "$STEP" -maxdepth 0 -mmin +1 2>/dev/null)" ]; then find "$STEP" -delete 2>/dev/null; continue; fi
  [ "$said" -eq 0 ] && echo "$(date +%H:%M:%S) build step: waiting for the other learner's build ($(cat "$STEP/what" 2>/dev/null))" >&2
  said=1
  sleep 1
done
echo $$ > "$STEP/pid"
echo "$*" | cut -c1-120 > "$STEP/what"
trap 'find "$STEP" -delete 2>/dev/null' EXIT
"$@"
