#!/bin/bash
# The world facts of what is STAGED, written into the golden file and staged with it (27 Nov, shift-audit).
#   bash docs/tools/architecture/facts_of_index.sh
# world_facts.py reads the working tree, which in this shared checkout holds other sessions' unfinished files; the commit gate
# compares the facts of the index. So: the index is copied to a scratch folder, world_facts.py --write runs there, and that
# golden file replaces the repo's and is staged. Use it when several commits that each change facts must land one by one.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
TMP="$(mktemp -d)"
trap 'find "$TMP" -delete 2>/dev/null' EXIT
git -C "$ROOT" checkout-index -a --prefix="$TMP/" || { echo "facts: could not copy the index"; exit 1; }
python3 -I "$TMP/docs/tools/architecture/world_facts.py" --write || { echo "facts: world_facts.py failed on the index copy"; exit 1; }
cp "$TMP/docs/tools/architecture/golden/world-facts.txt" "$ROOT/docs/tools/architecture/golden/world-facts.txt"
git -C "$ROOT" add -- docs/tools/architecture/golden/world-facts.txt
git -C "$ROOT" diff --cached --stat -- docs/tools/architecture/golden/world-facts.txt
