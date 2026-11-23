#!/bin/bash
# Waits for the training loop to end (out/stop was touched), then starts it again on the wave idea given, with a fresh record.
# Usage: bash tools/concept-learner/next-wave.sh "<wave>" <log name>
here="$(cd "$(dirname "$0")" && pwd)"
while pgrep -f "concept-learner/chunks.sh 4" > /dev/null; do sleep 10; done
[ -f "$here/out/record.json" ] && mv "$here/out/record.json" "$here/out/record-before-$2.json"
EXTRA="--wave $1" bash "$here/chunks.sh" 4 > "$here/out/$2.log" 2>&1
