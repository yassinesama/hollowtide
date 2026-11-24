#!/bin/bash
# A standard run from fresh weights with its curve (his "nice, complete graphs with how it went, and then the result").
# The program and the content are one commit's own files, taken once at the start (git archive), so the whole run plays one code and
# one content whatever lands meanwhile and whatever sits unsaved in the working folder.
# Usage: bash tools/concept-learner/proof.sh <name> <night> [last round, default 200]     the curve: tools/concept-learner/proofs/night<N>-<name>.json
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
name="${1:?a short name}"; night="${2:-1}"; last="${3:-200}"
state="proof-$name"
# FROM: a state file to start from (kept weights; default: fresh). FILE: the curve's file name without .json (default night<N>-<name>). STAGE: the stage of this run (default stages.json).
# COMMIT: the commit the run plays (default: HEAD now). The pin is that commit's own files (git archive), never the working folder:
# the run's stamp is exactly what it played, and another session's unsaved edit cannot ride along (23 Nov, after an uncommitted cast.json).
file="${FILE:-night$night-$name}"
commit="$(git -C "$root" rev-parse "${COMMIT:-HEAD}")"
src="$here/out/proof-src/$name"; content="$src/content"
[ -d "$src" ] && find "$src" -delete
rm -f "$here/out/$state.json"; [ "${KEEP:-no}" = "yes" ] || rm -f "$here/proofs/$file.json"; mkdir -p "$src"
git -C "$root" archive "$commit" sim tools/headless tools/concept-learner content | tar -x -C "$src" || { echo "could not take the commit's files"; exit 1; }
# the pinned program writes its weights and its curve in the real folders
find "$src/tools/concept-learner/proofs" -delete 2>/dev/null
ln -s "$here/out" "$src/tools/concept-learner/out"; ln -s "$here/proofs" "$src/tools/concept-learner/proofs"
fresh=yes; [ -n "${FROM:-}" ] && { cp "$FROM" "$here/out/$state.json"; fresh=no; }
export PROOF_SRC="$src"
make -C "$root" concept-learner-chunk ARGS="trace --kind none" 2>&1 | grep -E "built|failed|rror"   # builds the pinned commit once
[ -f "$src/tools/concept-learner/bin/Release/net8.0/Hollowtide.ConceptLearner.dll" ] || { echo "the pinned commit did not build: see $here/out/build-proof.log"; exit 1; }
code="$(git -C "$root" rev-parse --short "$commit")"; ccommit="$(git -C "$root" log -1 --format=%h "$commit" -- content)"
echo "$code $ccommit" > "$src/PINNED"
echo "pinned: commit $code, content $ccommit, in $src"
# FLOOR: a shrinking floor file (floor.json, a trial; FLOOR_FROM: the round the stage began at). SEEDS: the test games of the points (default 1-4).
# RACE: yes (default): all copies play the first seed, the better half the others; RACE=no: every copy on every seed (the old way).
# KEEP=yes: the curve file is kept and this run adds its points to it (a run that goes on from another on a newer commit; the curve's "pins" list says from which round each commit played). SKIP_START=yes: no test point at the start (the same weights were just tested on the same commit).
# WIDE: a list of seeds that give different games (seed-classes prints one), played beside the test seeds at each point (towers alone and full game).
# MOVE: how far the centre goes toward the top quarter each round (0.7; 0.3 in the "small steps" recipe with FLOOR=floor.json).
# TURN: rounds per turn of the build lock (1). PROFILE=yes: each round prints where its time went (network, facts, games).
# HIDDEN: hidden units (12, or two layers as 24,12), POP: versions a round (48), DRAW: which set of random draws (0; the repeats of a comparison use 1, 2); all go in the recipe. CAMP_CAP: the emulated cap, 0 since the cap is a real rule (rules 109, maxByLevel on the row)
# a masks file named by MASKS is a recipe file of this folder: it is read from the working tree, not from the pin's copy, so a recipe
# set after a long comparison's pin was taken still reaches it (24 Nov: the reduced inputs shape closed to the hero's facts)
# and frozen at the run's first use (one copy per run name, the draws of a shape share it: out/masks-frozen-<run>-<file>), so a later
# edit of the working file cannot change a run in flight (design, 24 Nov)
if [ -n "${MASKS:-}" ] && [ -f "$here/$MASKS" ]; then
  frozen="$here/out/masks-frozen-${1%-d[0-9]}-$(basename "$MASKS")"
  [ -f "$frozen" ] || cp "$here/$MASKS" "$frozen"
  MASKS="$frozen"
fi
common="--state $state --content $content --camp-cap ${CAMP_CAP:-0} --nights $night --hidden ${HIDDEN:-12}${MASKS:+ --masks $MASKS} --pop ${POP:-48} --draw ${DRAW:-0} --file $file --fresh $fresh${STAGE:+ --stage $STAGE} --race ${RACE:-yes}${FLOOR:+ --floor $FLOOR}${FLOOR_FROM:+ --floor-from $FLOOR_FROM}${MOVE:+ --move $MOVE}"
point() { make -C "$root" concept-learner-chunk ARGS="proof-point --name $name --night $night $common --code $code --content-commit $ccommit${SEEDS:+ --seeds $SEEDS}${WIDE:+ --wide $WIDE}" 2>&1 | grep -E "brief:|proof point|nights:|terms |rror|xception"; }
# a shapes run commits its curve after EVERY point, the start point too, with the brains index (24 Nov: an untracked curve in
# proofs/ refused another session's push). By explicit path; a commit that does not go through is said, never forced.
keep_curve() {
  [ "${BRAINS:-no}" = yes ] || return 0
  ( cd "$root" && until [ ! -f .git/index.lock ]; do sleep 3; done
    git add "tools/concept-learner/proofs/$file.json" tools/concept-learner/proofs/brains.csv 2>/dev/null
    git commit -q -m "concept learner: the curve of $name after a point" -- "tools/concept-learner/proofs/$file.json" tools/concept-learner/proofs/brains.csv > "$here/out/curve-commit.log" 2>&1 || echo "the curve of $name was not committed: see out/curve-commit.log" )
}
round=0; [ "${SKIP_START:-no}" = "yes" ] || { point; keep_curve; }
for target in ${POINTS:-5 10 20 40 80 120 160 200 240 280 320}; do
  [ "$target" -gt "$last" ] && break
  while [ "$round" -lt "$target" ]; do
    # one round per turn of the build lock (TURN), so builds and guards of the other sessions pass between rounds in arrival order
    step=$((target - round)); [ "$step" -gt "${TURN:-1}" ] && step="${TURN:-1}"
    make -C "$root" concept-learner-chunk ARGS="train --generations $step --seeds 3 --variants yes --hero three $common${PROFILE:+ --profile yes}" 2>&1 | grep -E "rror|xception|failed|generation [0-9]+:|where the round|shrinking floor"
    round=$((round + step))
    # BRAINS=yes (the shapes comparison): every round's centre is kept with a row of facts (brains.py), his order of 24 Nov
    [ "${BRAINS:-no}" = yes ] && python3 "$here/brains.py" record "$here/out/$state.json" "$name" "$night"
  done
  point
  [ "${BRAINS:-no}" = yes ] && python3 "$here/brains.py" index "$night"
  keep_curve
  # stopped by the saturation rule (the test score gains under 2 percent of its range over the next two points) unless FULL=yes
  if [ "${FULL:-no}" != "yes" ] && python3 -c "import json,sys; sys.exit(0 if json.load(open('$here/proofs/$file.json')).get('saturatedAt') is not None else 1)" 2>/dev/null; then echo "saturated: stopping at round $round"; break; fi
done
echo "curve: $here/proofs/$file.json"
