#!/bin/bash
# Several training chunks in a row, each queuing on the build lock on its own (so a build or a test run gets its turn between them),
# then an eval. Usage: bash tools/concept-learner/chunks.sh <chunks> [minutes each]. touch tools/concept-learner/out/stop ends it after the chunk under way.
set -u
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../.." && pwd)"
n="${1:?how many chunks}"; minutes="${2:-4}"
rm -f "$here/out/stop"
for i in $(seq 1 "$n"); do
  [ -f "$here/out/stop" ] && { echo "$(date +%H:%M:%S) stop file: ending"; break; }
  echo "$(date +%H:%M:%S) chunk $i of $n"
  make -C "$root" concept-learner-chunk ARGS="train --minutes $minutes" 2>&1 | grep -E "generation|chunk|failed|error"
  sleep 20
done
make -C "$root" concept-learner-chunk ARGS="eval" 2>&1 | grep -v "build lock"
