#!/usr/bin/env bash
# The tests a commit must pass, by area, with a stamp so a passed set of files is never tested twice (28 Nov, FTT-448: five screen tests
# were red at HEAD and nobody saw it, because the gate ran tests only for the bots). One mechanism for every area: it was the bots' stamp
# (24 Nov, design: the script sessions' commits starved behind a gate that ran the tests itself and lost its place in the lock queue).
#
# A passing run leaves a stamp named by the hash of exactly what it tested (every file of the area's folders: path and contents), and
# the gate accepts a commit whose own files hash the same, running nothing and taking no lock.
#
# Areas (the first argument):
#   bots   tools/headless, sim, content          the bots' fault tests (light lock)                          when tools/headless/ changes
#   ui     the screens, the bridge, sim, content  the screen tests, make ui-check (light lock)                when unity/Assets/Hollowtide/UI/ changes
#   sim    sim, sim-tests, content                the rules tests but the slow ones, make sim-fast (the lock)  when sim/ or sim-tests/ changes
#   live   sim, sim-tests, content, headless      content_gate.sh (check.py, audit.py), then the rules tests on the commit's content  when content/ changes
#
# Usage:
#   tests_stamp.sh <area> tree-hash            hash of the working tree's files of the area (tracked and untracked, ignored ones left out)
#   tests_stamp.sh <area> commit-hash <tree>   hash of a git tree's files of the area (the gate: the tree of the index being committed)
#   tests_stamp.sh <area> has <hash>           exit 0 when a stamp exists for it
#   tests_stamp.sh <area> write <hash> <words> writes the stamp (the make target, after a pass, when the tree did not change meanwhile)
#   tests_stamp.sh <area> gate                 the commit gate's part (.githooks/pre-commit): see below
#   tests_stamp.sh <area> run <hash> <tree>    tests that exact tree in a copy of its own, then stamps it (started by gate)
#
# gate: the stamp of the index's hash passes at once. Without one, a run of exactly the committed files starts in the background, a
# lock run that keeps its ticket in the queue however long it waits; the gate waits up to GATE_WAIT seconds (5; BOTS_GATE_WAIT still
# read) for it. 28 Nov (the lead): git holds .git/index.lock for the whole hook, so a wait of 60 s refused every other session's git
# add, commit and reset meanwhile; now the gate lets go at once and the commit is made again when the run ends (or the area's make
# target, run first, has left the stamp and the commit passes in one go). A pass stamps and the commit goes on; a failure refuses with its lines (the red tests named); a run still waiting exits
# 75, "commit again", and the next commit of the same files finds the stamp, or the same run still in the queue (never a second one).
# STAMP_ROOT or BOTS_STAMP_ROOT (tests): the repository; STAMP_RUNNER or BOTS_STAMP_RUNNER (tests): the command a run starts instead.
set -uo pipefail
AREA="${1:-}"; shift || true
ROOT="${STAMP_ROOT:-${BOTS_STAMP_ROOT:-$(cd "$(dirname "$0")/../../.." && pwd)}}"
DOTNET="$HOME/.dotnet/dotnet"
case "$AREA" in
  # known-red/bots.txt (28 Nov, FTT-497): the bot runner reads the known red bot tests from <content>/../docs/tools/architecture/known-red.
  bots) DIRS=(tools/headless sim content docs/tools/architecture/known-red/bots.txt); LOCK=(--light); STAMPS="$ROOT/tmp/bots-test-stamps"
        TESTS="bash '$ROOT/unity/tools/build-step.sh' '$DOTNET' build -c Release 'SRC/tools/headless' -v q -nologo && '$DOTNET' run -c Release --no-build --project 'SRC/tools/headless' -- bot-tests" ;;
  # docs/CONTRACT.md: BarKeyTests reads it; without it the copy had 18 false reds (FTT-445, screens, 28 Nov).
  ui)   DIRS=(unity/Assets/Hollowtide/UI unity/Assets/Hollowtide/Bridge sim content docs/CONTRACT.md docs/tools/architecture/known-red/ui.txt); LOCK=(--light); STAMPS="$ROOT/tmp/ui-test-stamps"
        TESTS="'$DOTNET' test 'SRC/unity/Assets/Hollowtide/UI/Check~/Hollowtide.UI.Check.csproj' -nologo --results-directory 'SRC/results' --logger 'trx;LogFileName=results.trx'" ;;
  sim)  DIRS=(sim sim-tests content docs/tools/architecture/known-red/sim.txt); LOCK=(); STAMPS="$ROOT/tmp/sim-test-stamps"
        # The rules tests wait while his game is open, as make sim-fast does (tools/while_game_closed.sh): heavy beside his game.
        TESTS="bash '$ROOT/tools/while_game_closed.sh' '$DOTNET' test 'SRC/sim-tests' -c Release --filter 'speed!=slow' -nologo --results-directory 'SRC/results' --logger 'trx;LogFileName=results.trx'" ;;
  # 28 Nov (the lead: make sim-on-live-content was red with 6 tests for a while and nobody saw it): the rules tests on the commit's own
  # content, as live_content_test.sh runs them (HOLLOWTIDE_CONTENT, the safety net left out); economy.py comes with content/.
  # 28 Nov (the lead: content/check.py crashed for 15 h and nobody saw it): first the content's own checks on the commit's content,
  # check.py held to its known problems (known-red/content.txt) and audit.py (content_gate.sh, proven by content_gate_proof.sh), then
  # the rules tests. The guided games of make content-check stay in the push gate (heavy).
  # 28 Nov night (the lead: 33 false audit failures refused every content commit for an hour): audit.py reads the whole of
  # unity/Assets (the .meta index, Resources, models, Clips.cs, SkinnedMotion.cs, ArtTable.asset), so the copy holds the commit's own
  # unity/Assets (about 340 MB, seconds to copy). A link to the shared tree compared the commit's rules with another version's files.
  live) DIRS=(sim sim-tests content tools/headless unity/Assets docs/tools/architecture/known-red/live.txt docs/tools/architecture/known-red/content.txt); LOCK=(); STAMPS="$ROOT/tmp/live-test-stamps"
        TESTS="bash '$ROOT/docs/tools/architecture/content_gate.sh' 'SRC' && HOLLOWTIDE_CONTENT='SRC/content' bash '$ROOT/tools/while_game_closed.sh' '$DOTNET' test 'SRC/sim-tests' -c Release --filter 'Suite!=Regression' -nologo -v q --results-directory 'SRC/results' --logger 'trx;LogFileName=results.trx'" ;;
  *) sed -n '2,30p' "$0"; exit 2 ;;
esac
mkdir -p "$STAMPS"

# One line per file, "path<TAB>blob id", sorted; the hash of those lines is the stamp's name.
listing_hash() { LC_ALL=C sort | shasum -a 256 | cut -c1-24; }

tree_hash() {
  local list
  list="$(git -C "$ROOT" -c core.quotepath=off ls-files -co --exclude-standard -- "${DIRS[@]}" | sort -u |
    while IFS= read -r p; do [ -f "$ROOT/$p" ] && [ ! -L "$ROOT/$p" ] && printf '%s\n' "$p"; done)"
  [ -n "$list" ] || { echo "none"; return; }
  paste <(printf '%s\n' "$list") <(printf '%s\n' "$list" | git -C "$ROOT" hash-object --stdin-paths) | listing_hash
}

commit_hash() {
  git -C "$ROOT" -c core.quotepath=off ls-tree -r --full-tree "$1" -- "${DIRS[@]}" |
    awk -F'\t' '{ split($1, a, " "); if (a[2] == "blob") print $2 "\t" a[3] }' | listing_hash
}

case "${1:-}" in
  tree-hash) tree_hash ;;
  commit-hash) commit_hash "$2" ;;
  has) [ -f "$STAMPS/$2" ] ;;
  write)
    h="$2"; shift 2
    echo "$(date '+%d %b %H:%M:%S') passed: $*" > "$STAMPS/$h"
    find "$STAMPS" -type f -mtime +2 -delete 2>/dev/null
    ;;
  run)
    h="$2"; tree="$3"
    echo $$ > "$STAMPS/$h.pid"
    # Its real path (pwd -P): the temp folders are reached through a link (/tmp, /var are /private/...), and dotnet's restore then
    # lost the links to the rules projects (24 Nov 00:49: 27 errors, Newtonsoft not found, in a copy that builds by its real path).
    src="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/ht-$AREA-stamp-XXXXXX")" && pwd -P)"
    trap 'rm -f "$STAMPS/$h.pid"; find "$src" -delete 2>/dev/null' EXIT
    git -C "$ROOT" archive "$tree" "${DIRS[@]}" | tar -x -C "$src" || { echo "could not copy tree $tree"; echo failed > "$STAMPS/$h.failed"; exit 1; }
    echo "$(date +%H:%M:%S) $AREA stamp: testing tree $tree (hash $h) in $src"
    export NuGetAudit=false RestoreIgnoreFailedSources=true MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false
    runner="${STAMP_RUNNER:-${BOTS_STAMP_RUNNER:-${TESTS//SRC/$src}}}"
    if bash "$ROOT/unity/tools/with-lock.sh" --no-grant ${LOCK[@]+"${LOCK[@]}"} bash -c "$runner"; then
      bash "$0" "$AREA" write "$h" "tree $tree, $AREA tests in a copy of the commit" || { echo failed > "$STAMPS/$h.failed"; exit 1; }
      rm -f "$STAMPS/$h.failed"
      echo "$(date +%H:%M:%S) $AREA stamp: passed, stamp $h written"
    elif [ -f "$src/results/results.trx" ] && git -C "$ROOT" show "$tree:docs/tools/architecture/known-red/$AREA.txt" > "$src/known-red.txt" 2>/dev/null &&
         python3 -I "$ROOT/docs/tools/architecture/known_red.py" check "$src/results/results.trx" "$src/known-red.txt"; then
      # FTT-448, no new red: every red test was already red at the last commit (on the area's known-red list); nothing turned red.
      bash "$0" "$AREA" write "$h" "tree $tree, $AREA tests in a copy of the commit, only known reds" || { echo failed > "$STAMPS/$h.failed"; exit 1; }
      rm -f "$STAMPS/$h.failed"
      echo "$(date +%H:%M:%S) $AREA stamp: passed (no new red), stamp $h written"
    else
      [ -f "$src/results/results.trx" ] && python3 -I "$ROOT/docs/tools/architecture/known_red.py" list "$src/results/results.trx" > "$STAMPS/$h.red"
      echo failed > "$STAMPS/$h.failed"
      echo "$(date +%H:%M:%S) $AREA stamp: FAILED"
      exit 1
    fi
    ;;
  gate)
    tree="$(git -C "$ROOT" write-tree)" || { echo "$AREA stamp: could not read the commit's tree"; exit 1; }
    h="$(commit_hash "$tree")"
    if [ -f "$STAMPS/$h" ]; then echo "$AREA stamp: these files passed already ($(cat "$STAMPS/$h")), no run"; exit 0; fi
    log="$STAMPS/$h.log"
    pid="$(cat "$STAMPS/$h.pid" 2>/dev/null)"
    if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; then
      echo "$AREA stamp: the run of these files is already in the queue (process $pid), waiting for it"
    else
      rm -f "$STAMPS/$h.failed"
      # Detached: git does not wait for it, it keeps its ticket in the lock queue after this commit gives up.
      ( exec < /dev/null > "$log" 2>&1; unset GIT_INDEX_FILE; exec bash "$0" "$AREA" run "$h" "$tree" ) &
      echo $! > "$STAMPS/$h.pid"   # at once, so a commit right after finds it (the run writes the same number)
      echo "$AREA stamp: a run of exactly these files started (log $log)"
    fi
    waited=0; limit="${GATE_WAIT:-${BOTS_GATE_WAIT:-5}}"
    while [ "$waited" -lt "$limit" ]; do
      [ -f "$STAMPS/$h" ] && { echo "$AREA stamp: passed"; exit 0; }
      if [ -f "$STAMPS/$h.failed" ]; then
        echo "$AREA stamp: FAILED. The red tests:"
        # The failing tests by name first (dotnet test prints "Failed <name>"), then the end of the log.
        grep -E '^\s*Failed |\[FAIL\]|FAIL ' "$log" | sort -u | head -10
        grep -viE 'warning|^\s*$' "$log" | tail -8
        exit 1
      fi
      sleep 2; waited=$((waited + 2))
    done
    echo "$AREA stamp: still waiting for its turn (it keeps its place in the queue); commit again when it ends: $log"
    exit 75
    ;;
  *) sed -n '2,30p' "$0"; exit 2 ;;
esac
