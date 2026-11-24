#!/bin/bash
# One chunk played on a commit's own files, never the working folder (another session's unsaved edit cannot ride along).
# Usage: bash tools/concept-learner/pinned.sh <pin name> <args of the chunk...>      COMMIT=<id> (default HEAD) when the pin is first made
# The pin is made once per name (git archive of sim, tools/headless, tools/concept-learner, content into out/proof-src/<name>) and
# reused after; delete the folder or pick a new name to take a newer commit. The content played is the pin's own (--content is added).
set -u
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
name="${1:?a pin name}"; shift
src="$here/out/proof-src/$name"
if [ ! -f "$src/PINNED" ]; then
  commit="$(git -C "$root" rev-parse "${COMMIT:-HEAD}")"
  [ -d "$src" ] && find "$src" -delete
  mkdir -p "$src"
  git -C "$root" archive "$commit" sim tools/headless tools/concept-learner content | tar -x -C "$src" || { echo "could not take the commit's files"; exit 1; }
  find "$src/tools/concept-learner/proofs" -delete 2>/dev/null
  ln -s "$here/out" "$src/tools/concept-learner/out"; ln -s "$here/proofs" "$src/tools/concept-learner/proofs"
  echo "$(git -C "$root" rev-parse --short "$commit") $(git -C "$root" log -1 --format=%h "$commit" -- content)" > "$src/PINNED"
  echo "pinned $name: commit $(cat "$src/PINNED")"
fi
PROOF_SRC="$src" make -C "$root" concept-learner-chunk ARGS="$* --content $src/content"
