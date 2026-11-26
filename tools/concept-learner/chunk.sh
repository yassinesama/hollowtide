#!/bin/bash
# One chunk of the concept learner's work, run by `make concept-learner-chunk ARGS="..."` under the build lock.
#   ARGS="train --minutes 4"   learn a few minutes, resumed from tools/concept-learner/out/state.json
#   ARGS="eval"                the best chooser on seeds 1 to 4: the night each falls on, why (out/why.txt), the advice (out/advice.txt)
#   ARGS="films"               its best and worst test game into his Replays menu, as "Concept learner"
set -u
here="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$here/out"
dotnet="$HOME/.dotnet/dotnet"
echo "$(date +%H:%M:%S) concept learner chunk: ${*:-train}"
repo="$(cd "$here/../.." && pwd)"
# PROOF_SRC: a proof run plays the code of one commit: a folder holding that commit's files (git archive: sim, tools/headless,
# tools/concept-learner, content), built there once, so neither a later commit nor another session's unsaved edit can ride along.
# The program finds its own folder from where it was built, so its stages, base plan, reward and content are that commit's too.
if [ -n "${PROOF_SRC:-}" ]; then
  # the folder's real path, with no link and no doubled slash in it: a copy made by mktemp under $TMPDIR is named
  # /var/folders/.../T//name (a link to /private/var, and $TMPDIR ends with a slash), and built by that name the learner's project
  # does not find the projects it references (every Hollowtide.* and Newtonsoft name "not found", 24 Nov: the push's balance rules
  # did not run on c68d9f46). A missing folder is said plainly.
  PROOF_SRC="$(cd "$PROOF_SRC" 2>/dev/null && pwd -P)" || { echo "build failed (the pinned commit): its folder is not there"; exit 1; }
  dll="$PROOF_SRC/tools/concept-learner/bin/Release/net8.0/Hollowtide.ConceptLearner.dll"
  # FTT-198 (26 Nov): a program found in the folder was played as it was, so a copy of a built pin with new files in it replayed the
  # old program (the FTT-181 and FTT-186 guards measured the same code twice). The program now carries the fingerprint of the code it
  # was built from (every file of sim, tools/headless and tools/concept-learner: path and contents, bin and obj left out, links not
  # followed); other files rebuild it from clean (bin and obj cleared first), and an old program that cannot be cleared refuses to play.
  fingerprint() { ( cd "$PROOF_SRC" && find sim tools/headless tools/concept-learner \( -name bin -o -name obj \) -prune -o -type f -print | LC_ALL=C sort | xargs shasum -a 256 | shasum -a 256 | cut -c1-16 ); }
  fp="$(fingerprint)"; stamp="$(dirname "$dll")/BUILT_FROM"
  if [ ! -f "$dll" ] || [ "$(cat "$stamp" 2>/dev/null)" != "$fp" ]; then
    [ -f "$dll" ] && echo "$(date +%H:%M:%S) the program in the folder was built from $(cat "$stamp" 2>/dev/null || echo 'unknown files'), the files are $fp: building again from clean"
    find "$PROOF_SRC/sim" "$PROOF_SRC/tools/headless" "$PROOF_SRC/tools/concept-learner" -type d \( -name bin -o -name obj \) -prune -exec rm -r {} + 2>/dev/null
    [ -f "$dll" ] && { echo "refused: the old program could not be cleared from the pinned folder ($dll)"; exit 1; }
    "$repo/unity/tools/build-step.sh" "$dotnet" build -c Release "$PROOF_SRC/tools/concept-learner/Hollowtide.ConceptLearner.csproj" -v q -nologo > "$here/out/build-proof.log" 2>&1
    s=$?
    if [ $s -ne 0 ]; then grep -E 'error' "$here/out/build-proof.log" | sort -u | head -20; echo "build failed (the pinned commit)"; exit $s; fi
    [ -f "$dll" ] || { echo "refused: the build left no program (the pinned commit)"; exit 1; }
    echo "$fp" > "$stamp"
    echo "$(date +%H:%M:%S) built the pinned commit"
  fi
  echo "$(date +%H:%M:%S) playing the program built from $fp"
  "$dotnet" "$dll" "$@"; exit $?
fi
# PROOF_BIN: a proof run plays a copy of the built program kept in that folder, so a commit landing during the run cannot change it
if [ -n "${PROOF_BIN:-}" ]; then "$dotnet" "$PROOF_BIN/Hollowtide.ConceptLearner.dll" "$@"; exit $?; fi
# build-step.sh holds a small mutex: in a paired lock turn the brute force learner builds tools/headless too, and two builds of one
# project trip on each other's files (MSB3030, 23 Nov), so the two learners build one after the other, then play side by side.
"$repo/unity/tools/build-step.sh" "$dotnet" build -c Release "$here/Hollowtide.ConceptLearner.csproj" -v q -nologo > "$here/out/build.log" 2>&1
s=$?
if [ $s -ne 0 ]; then grep -E 'error' "$here/out/build.log" | sort -u | head -20; echo "build failed"; exit $s; fi
echo "$(date +%H:%M:%S) built"
"$dotnet" "$here/bin/Release/net8.0/Hollowtide.ConceptLearner.dll" "$@"
