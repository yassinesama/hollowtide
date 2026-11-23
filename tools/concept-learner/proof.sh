#!/bin/bash
# A standard run from fresh weights with its curve (his "nice, complete graphs with how it went, and then the result").
# The program and the content are copied once at the start, so the whole run plays one code and one content whatever lands meanwhile.
# Usage: bash tools/concept-learner/proof.sh <name> <night> [last round, default 200]     the curve: tools/concept-learner/proofs/night<N>-<name>.json
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
name="${1:?a short name}"; night="${2:-1}"; last="${3:-200}"
bin="$here/out/proof-bin/$name"; content="$here/out/proof-content/$name"; state="proof-$name"
# FROM: a state file to start from (kept weights; default: fresh). FILE: the curve's file name without .json (default night<N>-<name>). STAGE: the stage of this run (default stages.json).
file="${FILE:-night$night-$name}"
rm -rf "$bin" "$content" "$here/out/$state.json" "$here/proofs/$file.json"; mkdir -p "$bin" "$content"
fresh=yes; [ -n "${FROM:-}" ] && { cp "$FROM" "$here/out/$state.json"; fresh=no; }
make -C "$root" concept-learner-chunk ARGS="rules --brain no" > /dev/null 2>&1   # builds the program once
cp -R "$here/bin/Release/net8.0/." "$bin/"
cp -R "$root/content/." "$content/"
code="$(git -C "$root" log -1 --format=%h -- tools/headless tools/concept-learner sim)"; ccommit="$(git -C "$root" log -1 --format=%h -- content)"
# HIDDEN: hidden units (12, or two layers as 24,12), POP: versions a round (48), DRAW: which set of random draws (0; the repeats of a comparison use 1, 2); all go in the recipe. CAMP_CAP: the emulated cap, 0 since the cap is a real rule (rules 109, maxByLevel on the row)
common="--state $state --content $content --camp-cap ${CAMP_CAP:-0} --nights $night --hidden ${HIDDEN:-12} --pop ${POP:-48} --draw ${DRAW:-0} --file $file --fresh $fresh${STAGE:+ --stage $STAGE}"
point() { PROOF_BIN="$bin" make -C "$root" concept-learner-chunk ARGS="proof-point --name $name --night $night $common --code $code --content-commit $ccommit" 2>&1 | grep -E "proof point|nights:|rror|xception"; }
round=0; point
for target in 5 10 20 40 80 120 160 200 240 280 320; do
  [ "$target" -gt "$last" ] && break
  while [ "$round" -lt "$target" ]; do
    step=$((target - round)); [ "$step" -gt 10 ] && step=10
    PROOF_BIN="$bin" make -C "$root" concept-learner-chunk ARGS="train --generations $step --seeds 3 --variants yes --hero three $common" 2>&1 | grep -E "rror|xception|failed"
    round=$((round + step))
  done
  point
  # stopped by the saturation rule (the test score gains under 2 percent of its range over the next two points) unless FULL=yes
  if [ "${FULL:-no}" != "yes" ] && python3 -c "import json,sys; sys.exit(0 if json.load(open('$here/proofs/$file.json')).get('saturatedAt') is not None else 1)" 2>/dev/null; then echo "saturated: stopping at round $round"; break; fi
done
echo "curve: $here/proofs/$file.json"
