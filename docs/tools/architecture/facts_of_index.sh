#!/bin/bash
# The world facts of what a commit will hold, written into the golden file and staged with it (27 Nov, shift-audit).
#   bash docs/tools/architecture/facts_of_index.sh                 facts of the whole index (a plain "git commit")
#   bash docs/tools/architecture/facts_of_index.sh <path> ...      facts of the last commit plus these working-tree paths
#                                                                  (a "git commit -- <paths>", which the gate checks on a
#                                                                  temporary index of HEAD plus those paths only)
# world_facts.py reads the working tree, which in this shared checkout holds other sessions' unfinished files. So the state
# the commit will hold is copied to a scratch folder, world_facts.py --write runs there, and that golden file replaces the
# repo's and is staged. Commit the golden file with your paths.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
TMP="$(mktemp -d)"
trap 'find "$TMP" -delete 2>/dev/null' EXIT
if [ $# -eq 0 ]; then
  git -C "$ROOT" checkout-index -a --prefix="$TMP/" || { echo "facts: could not copy the index"; exit 1; }
  echo "facts: of the whole index"
else
  git -C "$ROOT" archive HEAD | tar -x -C "$TMP" || { echo "facts: could not copy the last commit"; exit 1; }
  for p in "$@"; do
    [ -e "$ROOT/$p" ] || { echo "facts: no such path $p"; exit 1; }
    mkdir -p "$TMP/$(dirname "$p")"
    cp -R "$ROOT/$p" "$TMP/$(dirname "$p")/"
  done
  echo "facts: of the last commit plus $*"
fi
python3 -I "$TMP/docs/tools/architecture/world_facts.py" --write || { echo "facts: world_facts.py failed on the copy"; exit 1; }
cp "$TMP/docs/tools/architecture/golden/world-facts.txt" "$ROOT/docs/tools/architecture/golden/world-facts.txt"
git -C "$ROOT" add -- docs/tools/architecture/golden/world-facts.txt
git -C "$ROOT" diff --cached --stat -- docs/tools/architecture/golden/world-facts.txt
