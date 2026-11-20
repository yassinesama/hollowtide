#!/bin/bash
# Which rules tests a content change breaks: runs the rules tests (not the safety net) on the live content and on the content of a
# commit (default HEAD), waiting until no Unity run or test run is going, and prints the tests failing only on the live content.
# Usage: bash content/sim_fail_diff.sh [<commit>]
set -euo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
REF="${1:-HEAD}"
DOTNET="$HOME/.dotnet/dotnet"
WORK="$(mktemp -d)"
mkdir -p "$WORK/ref"
git -C "$REPO" archive "$REF" content | tar -x -C "$WORK/ref"
stamp() { echo "$(date +%H:%M:%S) $*"; }
wait_quiet() {
  until make -s -C "$REPO" quiet >/dev/null 2>&1; do sleep 20; done
}
run() {
  wait_quiet
  stamp "rules tests on $1"
  HOLLOWTIDE_CONTENT="$2" caffeinate -i "$DOTNET" test "$REPO/sim-tests" -c Release --nologo --no-build --filter "Suite!=Regression" 2>&1 \
    | grep -E "^\s*Failed [A-Za-z]|Passed!|Failed!" | sed -E 's/^[[:space:]]+//' > "$WORK/$1.txt" || true
  grep -E "Passed!|Failed!" "$WORK/$1.txt" | cut -c1-120 || true
  grep -E "^Failed [A-Za-z]" "$WORK/$1.txt" | sed -E 's/ \[.*//' | sort -u > "$WORK/$1.names" || true
}
stamp "content of $REF in $WORK/ref"
run live "$REPO/content"
run ref "$WORK/ref/content"
stamp "failing only on the live content:"
comm -23 "$WORK/live.names" "$WORK/ref.names" || true
stamp "failing on both (not this change):"
comm -12 "$WORK/live.names" "$WORK/ref.names" | wc -l
