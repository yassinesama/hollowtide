#!/bin/bash
# One chunk of the concept learner's work, run by `make concept-learner-chunk ARGS="..."` under the build lock.
#   ARGS="train --minutes 4"   learn a few minutes, resumed from tools/concept-learner/out/state.json
#   ARGS="eval"                the best chooser and the lane bot on seeds 1 to 4, and the advice (out/advice.txt)
#   ARGS="films"               its best and worst test game into his Replays menu, as "Concept learner"
set -u
here="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$here/out"
dotnet="$HOME/.dotnet/dotnet"
echo "$(date +%H:%M:%S) concept learner chunk: ${*:-train}"
"$dotnet" build -c Release "$here/Hollowtide.ConceptLearner.csproj" -v q -nologo > "$here/out/build.log" 2>&1
s=$?
if [ $s -ne 0 ]; then grep -E 'error' "$here/out/build.log" | sort -u | head -20; echo "build failed"; exit $s; fi
echo "$(date +%H:%M:%S) built"
"$dotnet" "$here/bin/Release/net8.0/Hollowtide.ConceptLearner.dll" "$@"
