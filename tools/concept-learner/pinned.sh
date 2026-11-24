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
  # a FILM pin (name film-...) may play a newer commit of the learner, named in out/film-commit, when the game is the same: the rules,
  # the bots' scripts and the content do not differ between the two commits (24 Nov: films also write their record, a change of
  # the learner's film code only, which a long run's pin does not hold). Any difference in the game: the commit asked for is kept.
  if [ "${name#film-}" != "$name" ] && [ -f "$here/out/film-commit" ]; then
    newer="$(git -C "$root" rev-parse "$(cat "$here/out/film-commit")" 2>/dev/null)"
    if [ -n "$newer" ] && git -C "$root" diff --quiet "$commit" "$newer" -- sim tools/headless content; then echo "film pin: the learner of $(git -C "$root" rev-parse --short "$newer") on the same game as $(git -C "$root" rev-parse --short "$commit")"; commit="$newer"; else echo "film pin: out/film-commit is not the same game as the run's commit, the run's commit is kept"; fi
  fi
  [ -d "$src" ] && find "$src" -delete
  mkdir -p "$src"
  git -C "$root" archive "$commit" sim tools/headless tools/concept-learner content | tar -x -C "$src" || { echo "could not take the commit's files"; exit 1; }
  find "$src/tools/concept-learner/proofs" -delete 2>/dev/null
  ln -s "$here/out" "$src/tools/concept-learner/out"; ln -s "$here/proofs" "$src/tools/concept-learner/proofs"
  echo "$(git -C "$root" rev-parse --short "$commit") $(git -C "$root" log -1 --format=%h "$commit" -- content)" > "$src/PINNED"
  # the last commit of the rules and of the content as of the pinned commit, for the films and records it writes (Report.Stamp)
  echo "$(git -C "$root" log -1 --format=%h "$commit" -- sim) $(git -C "$root" log -1 --format=%h "$commit" -- content)" > "$src/STAMPS"
  echo "pinned $name: commit $(cat "$src/PINNED")"
fi
PROOF_SRC="$src" make -C "$root" concept-learner-chunk ARGS="$* --content $src/content"
