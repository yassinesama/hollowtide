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
  # a FILM pin (name film-...) plays the GAME of the commit asked for (its rules, bots' scripts and content) with the LEARNER of the
  # commit named in out/film-commit: the film and record code moved on after a long run's pin was taken (records only, emptied
  # folders, rows replaced by id), and a run's brain must still be recorded on the very game it trained on (design, 24 Nov).
  learner="$commit"
  if [ "${name#film-}" != "$name" ] && [ -f "$here/out/film-commit" ]; then
    newer="$(git -C "$root" rev-parse "$(cat "$here/out/film-commit")" 2>/dev/null)"
    [ -n "$newer" ] && { learner="$newer"; echo "film pin: the game of $(git -C "$root" rev-parse --short "$commit"), the learner of $(git -C "$root" rev-parse --short "$newer")"; }
  fi
  [ -d "$src" ] && find "$src" -delete
  mkdir -p "$src"
  # out/film-game (a commit, or the word HEAD) for a film pin: the RULES and the CONTENT are that commit's (the game of the next web
  # build, design 24 Nov: "only one record per brain, on the web game"); the bots' scripts stay the run's own (the commit asked for).
  game="$commit"
  if [ "${name#film-}" != "$name" ] && [ -f "$here/out/film-game" ]; then
    game="$(git -C "$root" rev-parse "$(cat "$here/out/film-game")")" || exit 1
    echo "film pin: rules and content of $(git -C "$root" rev-parse --short "$game"), bots' scripts of $(git -C "$root" rev-parse --short "$commit")"
  fi
  git -C "$root" archive "$game" sim content | tar -x -C "$src" || { echo "could not take the game's files"; exit 1; }
  git -C "$root" archive "$commit" tools/headless | tar -x -C "$src" || { echo "could not take the commit's files"; exit 1; }
  git -C "$root" archive "$learner" tools/concept-learner | tar -x -C "$src" || { echo "could not take the learner's files"; exit 1; }
  find "$src/tools/concept-learner/proofs" -delete 2>/dev/null
  ln -s "$here/out" "$src/tools/concept-learner/out"; ln -s "$here/proofs" "$src/tools/concept-learner/proofs"
  echo "$(git -C "$root" rev-parse --short "$commit") $(git -C "$root" log -1 --format=%h "$game" -- content)" > "$src/PINNED"
  # the last commit of the rules and of the content as of the pinned commit, for the films and records it writes (Report.Stamp)
  # third and fourth: what the rules and the content ARE, whatever the commit is called (shift-audit, 24 Nov: the app accepts a record
  # when the rules' bytes are the same). rules_tree = the first 12 hex of sha1 of "git ls-tree -r <commit> sim/Core sim/Game" with the
  # line of sim/Game/SimBuild.cs left out (that file carries the stamps and changes with no rule changed); content_tree = the first
  # 12 hex of the tree of content.
  rules_tree="$(git -C "$root" ls-tree -r "$game" sim/Core sim/Game | grep -v "sim/Game/SimBuild.cs$" | shasum -a 1 | cut -c1-12)"
  content_tree="$(git -C "$root" rev-parse "$game:content" | cut -c1-12)"
  echo "$(git -C "$root" log -1 --format=%h "$game" -- sim) $(git -C "$root" log -1 --format=%h "$game" -- content) $rules_tree $content_tree" > "$src/STAMPS"
  echo "pinned $name: commit $(cat "$src/PINNED")"
fi
PROOF_SRC="$src" make -C "$root" concept-learner-chunk ARGS="$* --content $src/content"
