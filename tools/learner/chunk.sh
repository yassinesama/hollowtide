#!/bin/bash
# One chunk of the learner's work, run by `make learner-chunk ARGS="..."` under the build lock.
#   ARGS="train --minutes 4"     train a few minutes, resumed from tools/learner/out/state.json
#   ARGS="eval --seeds 1-12"     the best policy so far on the test seeds
#   ARGS="play --seed 1"         one game with every move it made
set -u
here="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$here/out"
dotnet="$HOME/.dotnet/dotnet"
echo "$(date +%H:%M:%S) learner chunk: ${*:-train}"
"$dotnet" build -c Release "$here/Hollowtide.Learner.csproj" -v q -nologo > "$here/out/build.log" 2>&1
s=$?
if [ $s -ne 0 ]; then grep -E 'error' "$here/out/build.log" | head -20; echo "build failed"; exit $s; fi
"$dotnet" "$here/bin/Release/net8.0/Hollowtide.Learner.dll" "$@"
