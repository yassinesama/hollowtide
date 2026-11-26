#!/usr/bin/env bash
# The bot guard (FTT-198, 26 Nov): the reference brain on the wide seeds to night 12, a base commit against a change, each played on its
# own pinned files. Replaces the guard.sh copies the bot sessions kept in their scratchpads. `make bots-guard BASE=... AFTER=...`
#
# Usage: guard.sh <base commit> <after> [tag]
#   after = a commit: both are pinned from git (tools/concept-learner/pinned.sh).
#   after = a folder (a side copy of the repo): the base pin is copied and the files named in FILES (paths from the repo root) are taken
#           from that folder; tag names the copy.
# STAGE (4) is the stage of both sides, STAGE_AFTER the after side's when it differs. SEEDS, NIGHTS (12) as the baseline (STATE-bots).
# A before log already made for the same base and stage is reused (FRESH=1 plays it again).
#
# Why it can be trusted: chunk.sh builds each pin's program from clean when its files differ from the ones it was built from, and says
# "playing the program built from <fingerprint>". The guard reads that line from both logs and refuses when the two sides differ in
# code but played the same program (the FTT-181 and FTT-186 guards measured the same code twice).
set -u
root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$root/tools/concept-learner/out"
base="${1:?a base commit}"; after="${2:?a commit or a folder}"; tag="${3:-}"
stage="${STAGE:-4}"; stage_after="${STAGE_AFTER:-$stage}"
seeds="${SEEDS:-1,3,4,8,9,14,15,17,101-140}"; nights="${NIGHTS:-12}"
args() { echo seed-classes --seeds "$seeds" --nights "$nights" --state baseline-ref --stage "$1" --camp-cap 0 --hidden 12; }
short() { git -C "$root" rev-parse --short "$1"; }
b="$(short "$base")" || { echo "guard: no commit $base"; exit 1; }

before="guard-$b-s$stage"
if [ "${FRESH:-0}" = 1 ] || ! grep -q "^seed classes" "$out/$before.log" 2>/dev/null; then
  echo "$(date +%H:%M:%S) guard: before, $b at stage $stage"
  COMMIT="$b" bash "$root/tools/concept-learner/pinned.sh" "$before" $(args "$stage") > "$out/$before.log" 2>&1 || { tail -5 "$out/$before.log"; echo "guard: the before run failed"; exit 1; }
fi

if [ -d "$after" ]; then
  [ -n "$tag" ] || { echo "guard: a folder needs a tag"; exit 1; }
  [ -n "${FILES:-}" ] || { echo "guard: a folder needs FILES, the changed files"; exit 1; }
  name="guard-$tag-on-$b-s$stage_after"; src="$out/proof-src/$name"
  [ -d "$src" ] && find "$src" -delete
  cp -RP "$out/proof-src/$before" "$src"
  differs=no
  for f in $FILES; do
    cmp -s "$after/$f" "$src/$f" || differs=yes
    cp "$after/$f" "$src/$f" || { echo "guard: no $after/$f"; exit 1; }
  done
  echo "$b+$tag $(cut -d' ' -f2 "$out/proof-src/$before/PINNED")" > "$src/PINNED"
  echo "$(date +%H:%M:%S) guard: after, $b with $FILES from $after at stage $stage_after"
  bash "$root/tools/concept-learner/pinned.sh" "$name" $(args "$stage_after") > "$out/$name.log" 2>&1 || { tail -5 "$out/$name.log"; echo "guard: the after run failed"; exit 1; }
else
  a="$(short "$after")" || { echo "guard: no commit or folder $after"; exit 1; }
  name="guard-$a-s$stage_after"
  echo "$(date +%H:%M:%S) guard: after, $a at stage $stage_after"
  COMMIT="$a" bash "$root/tools/concept-learner/pinned.sh" "$name" $(args "$stage_after") > "$out/$name.log" 2>&1 || { tail -5 "$out/$name.log"; echo "guard: the after run failed"; exit 1; }
  differs=no; git -C "$root" diff --quiet "$b" "$a" -- sim tools/headless tools/concept-learner || differs=yes
fi

fp() { grep -o "playing the program built from [0-9a-f]*" "$1" | tail -1 | awk '{print $NF}'; }
fb="$(fp "$out/$before.log")"; fa="$(fp "$out/$name.log")"
[ -n "$fb" ] && [ -n "$fa" ] || { echo "guard: refused, a log does not say which program it played ($before: ${fb:-none}, $name: ${fa:-none})"; exit 1; }
echo "guard: before played $fb, after played $fa"
if [ "$differs" = yes ] && [ "$fb" = "$fa" ]; then echo "guard: refused, the code differs but both sides played the same program"; exit 1; fi
python3 -I "$root/tools/headless/guard_held.py" "$out/$before.log" "$out/$name.log"
