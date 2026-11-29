#!/bin/bash
# The build for his game (28 Nov night, the lead's order): one locked run, rank 0 (HIS_GAME=1 in the command), that makes the release
# build of one commit with the scenes named, then plays the guided games (every tutorial chapter, the push gate's run). It swaps
# nothing: the swap into his game is a separate step, only when all of this is green and his game is closed (swap_side.sh).
#   bash unity/tools/with-lock.sh env HIS_GAME=1 bash unity/tools/final_proof.sh <commit> <scene ...>
# Exit 0 only when the build, every scene and the guided games are green.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
commit="$1"; shift
say() { echo "$(date +%H:%M:%S) final: $*"; }
say "release build of $commit with $# scenes"
bash "$ROOT/unity/tools/release_build.sh" "$commit" "$@"; build=$?
say "release build and scenes exit $build"
# Off while the commit holds docs/tools/architecture/guided-off.txt (FTT-506, his call 29 Nov), its reason printed.
if off="$(git -C "$ROOT" show "$commit:docs/tools/architecture/guided-off.txt" 2>/dev/null)"; then
  say "guided games off: $(echo "$off" | head -1)"
  [ "$build" -eq 0 ] && { say "ALL GREEN: ready for the swap"; exit 0; }
  say "NOT GREEN: no swap (build and scenes $build)"; exit 1
fi
# The guided games read the rules and content of the shared tree: they run on a copy of exactly the commit.
src="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/ht-final-guided-XXXXXX")" && pwd -P)"
git -C "$ROOT" archive "$commit" | tar -x -C "$src"
say "guided games on $commit"
# make ui-newcomer-guided's own command, without its "quiet" step: this run already holds the lock, and his game may be open.
"$HOME/.dotnet/dotnet" run -c Release --project "$src/unity/Assets/Hollowtide/UI/Newcomer~/Newcomer.csproj" -- --guided --seed 7 2>&1 | grep -E "^guided:|error|FAIL|failed" | tail -12; guided=${PIPESTATUS[0]}
say "guided games exit $guided"
find "$src" -delete 2>/dev/null
[ "$build" -eq 0 ] && [ "$guided" -eq 0 ] && { say "ALL GREEN: ready for the swap"; exit 0; }
say "NOT GREEN: no swap (build and scenes $build, guided games $guided)"
exit 1
