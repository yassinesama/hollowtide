#!/bin/bash
# Proves content_gate.sh (FTT-448 follow up) on a copy of a commit, nothing written in the working tree:
#   bash docs/tools/architecture/content_gate_proof.sh [commit, default HEAD]
# 1. the commit as it is, its known problems listed (expect passed)
# 2. the same with one known problem taken off the list, so it is new (expect refused, the problem named)
# 3. check.py crashing (expect refused: no verdict)
# Each step runs check.py, which builds tools/headless: the whole proof holds the build lock (no grant: no Unity).
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
tree="$(git -C "$ROOT" rev-parse "${1:-HEAD}^{tree}")" || exit 1
src="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/ht-content-proof-XXXXXX")" && pwd -P)"
trap 'find "$src" -delete 2>/dev/null' EXIT
git -C "$ROOT" archive "$tree" sim content tools/headless unity/Assets | tar -x -C "$src"   # the commit's own unity files, as the gate's copy
# The known list as it is in the working tree (the list being proven, before it is committed).
LIST="$src/docs/tools/architecture/known-red/content.txt"
mkdir -p "$(dirname "$LIST")"
cp "$ROOT/docs/tools/architecture/known-red/content.txt" "$LIST"
step() {   # step <name> <expected exit>
  local t0=$SECONDS
  bash "$ROOT/docs/tools/architecture/content_gate.sh" "$src" 2>&1 | grep -E "FAIL|content check:|passed" | head -4
  local st=${PIPESTATUS[0]}
  echo "   $1: exit $st in $((SECONDS - t0)) s (expected $2)"
  [ "$st" = "$2" ]
}
run() {
  echo "== 1. the commit, its known problems listed (expect passed):"
  step known 0 || return 1
  first="$(grep -v '^#' "$LIST" | head -1)"
  grep -vxF "$first" "$LIST" > "$LIST.new"; mv "$LIST.new" "$LIST"
  echo "== 2. one known problem taken off the list (expect refused, it is named):"
  step new 1 || return 1
  printf 'raise SystemExit("made-up crash")\n' > "$src/content/check.py"
  echo "== 3. check.py crashing (expect refused, no verdict):"
  step crash 1 || return 1
  echo "proof: all three as expected"
}
export -f run step
export ROOT src LIST
bash "$ROOT/unity/tools/with-lock.sh" --no-grant bash -c run
