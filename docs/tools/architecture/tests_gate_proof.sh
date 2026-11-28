#!/bin/bash
# The commit gate refuses a red test of the area a commit touches, and names it (FTT-448). Nothing is staged in the shared index and
# nothing is written in the working tree: a private copy of the index gets HEAD plus a made-up screen test file, held only as a git object.
#   bash docs/tools/architecture/tests_gate_proof.sh
# 1. a screen test that fails (expect refused, the test named)   1b. the same red test on the known-red list (expect passed)
# 2. the same test passing (expect passed)
# Each step times the gate: the first try runs the tests, a second try of the same files finds the stamp.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
IDX="$(mktemp)"
trap 'rm -f "$IDX"' EXIT
export GIT_INDEX_FILE="$IDX" GATE_WAIT="${GATE_WAIT:-900}" HOOK_FROM_HEAD=1
# Each step starts from the HEAD of that moment: other sessions commit during a run, and an index read once at the start then looked
# like a commit of their files too (28 Nov: step 2 refused as "ui world", two owners).
stage() { git -C "$ROOT" read-tree HEAD && git -C "$ROOT" update-index --add --cacheinfo 100644,"$(blob "$1")",$TEST; }
TEST="unity/Assets/Hollowtide/UI/Check~/GateProofTests.cs"
blob() {   # a screen test that asserts $1 == 2
  printf 'using Xunit;\n\nnamespace Hollowtide.UI.Check\n{\n    public class GateProofTests\n    {\n        [Fact]\n        public void The_gate_proof_test() { Assert.Equal(2, %s); }\n    }\n}\n' "$1" |
    git -C "$ROOT" hash-object -w --stdin
}
gate() {
  local t0=$SECONDS
  (cd "$ROOT" && bash .githooks/pre-commit); local st=$?
  echo "   gate exit $st in $((SECONDS - t0)) s"
  return $st
}

stage 1
echo "== 1. a red screen test (expect refused, GateProofTests named):"
gate; red=$?
stage 1
LIST="docs/tools/architecture/known-red/ui.txt"
known=$( { git -C "$ROOT" show "HEAD:$LIST"; echo "Hollowtide.UI.Check.GateProofTests.The_gate_proof_test"; } | git -C "$ROOT" hash-object -w --stdin)
git -C "$ROOT" update-index --cacheinfo 100644,"$known",$LIST
echo "== 1b. the same red test, on the known-red list (expect passed, no new red):"
# The made-up screen test and the list sit in two owners' areas (ui, design); a real commit never mixes them, so only for this step
# the owner gate is set aside: the step proves the tests gate, nothing else.
HOLLOWTIDE_OWNER_OVERRIDE=1 gate; knownred=$?
stage 2
echo "== 2. the test fixed (expect passed):"
gate; green=$?
stage 2
echo "== 2b. the same files again (expect passed at once from the stamp):"
gate; again=$?
echo "proof: red exit $red, known red exit $knownred, green exit $green, stamped exit $again"
[ "$red" != 0 ] && [ "$knownred" = 0 ] && [ "$green" = 0 ] && [ "$again" = 0 ]
