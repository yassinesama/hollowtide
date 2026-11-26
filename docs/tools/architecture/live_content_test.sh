#!/usr/bin/env bash
# The content gate (make sim-on-live-content): the rules tests on the LIVE content folder, against the rules code of the last COMMIT.
# 23 Nov (map's run showed two reds that were core's uncommitted rules 114 in the shared tree): the test project and the rules code are
# taken from a commit (git archive, default HEAD) into a temp folder and built there, so another session's half done code can neither
# fail nor pass the content. The content stays the working tree's: that is what the gate checks before map commits it.
# Usage: live_content_test.sh [<commit>] [dotnet test arguments...]   (called by make sim-on-live-content, under the build lock)
set -uo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
commit="${1:-HEAD}"; [ $# -gt 0 ] && shift
# Inside the lock turn, wait for what runs outside the lock (his game, a stray dotnet) to end, as the push does (up to 10 minutes).
waited=0
until bash "$root/tools/quiet.sh" > /dev/null 2>&1; do
  [ "$waited" -ge 600 ] && { echo "live content: still not quiet after 600 s:"; bash "$root/tools/quiet.sh"; exit 1; }
  [ $((waited % 60)) -eq 0 ] && echo "$(date +%H:%M:%S) live content: waiting for quiet"
  sleep 10; waited=$((waited + 10))
done
src="$(mktemp -d "${TMPDIR:-/tmp}/ht-live-content-XXXXXX")"
trap 'find "$src" -delete 2>/dev/null' EXIT
# 26 Nov (FTT-089): content/economy.py comes from the same commit. EconomyDriftTests runs it from the copy's root (RepoRoot/content), and
# with only sim and sim-tests copied all five of them failed on "file not found", which says nothing about the content.
git -C "$root" archive "$commit" sim sim-tests content/economy.py | tar -x -C "$src" || { echo "live content: could not take $commit's rules code"; exit 1; }
echo "live content: the rules and tests of $(git -C "$root" rev-parse --short "$commit"), the content of the working tree"
HOLLOWTIDE_CONTENT="$root/content" caffeinate -i "$HOME/.dotnet/dotnet" test "$src/sim-tests" -c Release --nologo -v q \
  -p:NuGetAudit=false -p:RestoreIgnoreFailedSources=true "$@"
