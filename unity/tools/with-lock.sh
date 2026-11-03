#!/usr/bin/env bash
# Runs a command while holding the Unity build lock (CONTRACT.md section 7b2), so two sessions never
# run Unity on the same project or write the same app at once. The lock is a directory: making it
# either works (we hold it) or fails (someone else does, so wait). It is removed when the command
# ends, even on failure. A lock older than 30 minutes is treated as left over and taken.
#
# Usage: unity/tools/with-lock.sh <command> [arguments...]
set -uo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
LOCK="$HERE/.build-lock"

say() { echo "$(date +%H:%M:%S) build lock: $*"; }

waited=0
until mkdir "$LOCK" 2>/dev/null; do
  owner_pid="$(awk '{print $2}' "$LOCK/owner" 2>/dev/null)"
  if [ -n "$owner_pid" ] && ! kill -0 "$owner_pid" 2>/dev/null; then
    say "the run holding the lock is gone (process $owner_pid), taking it over"
    find "$LOCK" -delete
    continue
  fi
  if [ -d "$LOCK" ] && [ -n "$(find "$LOCK" -maxdepth 0 -mmin +30 2>/dev/null)" ]; then
    say "lock older than 30 minutes, taking it over ($(cat "$LOCK/owner" 2>/dev/null))"
    find "$LOCK" -delete
    continue
  fi
  if [ $((waited % 30)) -eq 0 ]; then say "waiting, held by $(cat "$LOCK/owner" 2>/dev/null)"; fi
  sleep 5
  waited=$((waited + 5))
done
echo "$(whoami) $$ $(date +%H:%M:%S) $*" > "$LOCK/owner"
trap 'find "$LOCK" -delete 2>/dev/null' EXIT
trap 'exit 143' TERM INT HUP
say "taken for: $*"
"$@"
status=$?
say "released (exit $status)"
exit $status
