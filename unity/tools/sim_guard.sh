#!/bin/bash
# Says which sim commit the Unity copy holds, and refuses a build on the wrong one (16 Nov: two builds were reported "on f3424f9"
# while unity/Assets/Hollowtide/Bridge/Sim still held 21360bf, because make sim-sync is its own step and was not run).
#
#   sim_guard.sh            prints the commit in SYNCED_FROM and whether the copy matches that commit's files
#   sim_guard.sh <commit>   the same, and exits 1 when SYNCED_FROM is not <commit> or the copy differs from it
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
COPY="$ROOT/unity/Assets/Hollowtide/Bridge/Sim"
held="$(cat "$COPY/SYNCED_FROM" 2>/dev/null || echo none)"
want="${1:-}"
if [ -n "$want" ]; then want="$(git -C "$ROOT" rev-parse --short "$want" 2>/dev/null || echo "$want")"; fi

# The copy against the commit it claims: the same .cs files, byte for byte (a hand edit in the copy is caught too); SimBuild.cs is the build stamp, written at build time.
tmp="$ROOT/unity/Temp/sim-guard"
mkdir -p "$tmp"
find "$tmp" -mindepth 1 -delete
same="unknown"
if [ "$held" != none ] && git -C "$ROOT" archive "$held" sim/Core sim/Game $(git -C "$ROOT" ls-tree -d --name-only "$held" sim/View) 2>/dev/null | tar -x -C "$tmp" --strip-components=1; then
  if diff -rq -x '*.meta' -x bin -x obj -x .build -x .gitignore -x '*.csproj' -x SYNCED_FROM -x SimBuild.cs "$tmp" "$COPY" > /dev/null; then same="yes"; else same="no"; fi
fi
echo "sim in the build: $held (copy matches that commit: $same)"
if [ -n "$want" ]; then
  if [ "$held" != "$want" ]; then echo "sim guard: REFUSED, the copy holds $held, not $want (run make sim-sync SIM_REF=$want first)"; exit 1; fi
  if [ "$same" != yes ]; then echo "sim guard: REFUSED, the copy differs from $held's files (run make sim-sync SIM_REF=$want again)"; exit 1; fi
fi
exit 0
