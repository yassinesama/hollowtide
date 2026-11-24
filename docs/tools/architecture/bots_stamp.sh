#!/usr/bin/env bash
# The bots' test stamp (24 Nov, design: the script sessions' commits starved). The commit gate ran make bots-test through the build
# lock while git's index was held, gave up after a minute behind a trainer round of about five, and lost its place in the queue each
# time; every session's commit waited meanwhile. Now a passing test run leaves a stamp named by the hash of exactly what it tested
# (every file of tools/headless, sim and content: path and contents), and the gate accepts a commit whose own files hash the same,
# running nothing and taking no lock.
#
# Usage:
#   bots_stamp.sh tree-hash                 hash of the working tree (tracked and untracked files, ignored ones left out)
#   bots_stamp.sh commit-hash <tree>        hash of a git tree (the gate: the tree of the index being committed)
#   bots_stamp.sh has <hash>                exit 0 when a stamp exists for it
#   bots_stamp.sh write <hash> <words>      writes the stamp (make bots-test, after a pass, when the tree did not change meanwhile)
#   bots_stamp.sh gate                      the commit gate's part (.githooks/pre-commit): see below
#   bots_stamp.sh run <hash> <tree>         tests that exact tree in a copy of its own, then stamps it (started by gate)
#
# gate: the stamp of the index's hash passes at once. Without one, a run of exactly the committed files starts in the background, a
# light lock run that keeps its ticket in the queue however long it waits; the gate waits up to BOTS_GATE_WAIT seconds (60) for it.
# A pass stamps and the commit goes on; a failure refuses with its lines; a run still waiting refuses "commit again", and the next
# commit of the same files finds the stamp, or the same run still in the queue (never a second one).
# BOTS_STAMP_ROOT (tests): the repository; BOTS_STAMP_RUNNER (tests): the command a run starts instead of the bot tests.
set -uo pipefail
ROOT="${BOTS_STAMP_ROOT:-$(cd "$(dirname "$0")/../../.." && pwd)}"
STAMPS="$ROOT/tmp/bots-test-stamps"
DIRS=(tools/headless sim content)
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
    src="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/ht-bots-stamp-XXXXXX")" && pwd -P)"
    trap 'rm -f "$STAMPS/$h.pid"; find "$src" -delete 2>/dev/null' EXIT
    git -C "$ROOT" archive "$tree" "${DIRS[@]}" | tar -x -C "$src" || { echo "could not copy tree $tree"; echo failed > "$STAMPS/$h.failed"; exit 1; }
    echo "$(date +%H:%M:%S) bots stamp: testing tree $tree (hash $h) in $src"
    export NuGetAudit=false RestoreIgnoreFailedSources=true MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false
    dotnet="$HOME/.dotnet/dotnet"
    runner="${BOTS_STAMP_RUNNER:-bash '$ROOT/unity/tools/build-step.sh' '$dotnet' build -c Release '$src/tools/headless' -v q -nologo && '$dotnet' run -c Release --no-build --project '$src/tools/headless' -- bot-tests}"
    if bash "$ROOT/unity/tools/with-lock.sh" --no-grant --light bash -c "$runner"; then
      bash "$0" write "$h" "tree $tree, bot tests in a copy of the commit" || { echo failed > "$STAMPS/$h.failed"; exit 1; }
      rm -f "$STAMPS/$h.failed"
      echo "$(date +%H:%M:%S) bots stamp: passed, stamp $h written"
    else
      echo failed > "$STAMPS/$h.failed"
      echo "$(date +%H:%M:%S) bots stamp: FAILED"
      exit 1
    fi
    ;;
  gate)
    tree="$(git -C "$ROOT" write-tree)" || { echo "bots stamp: could not read the commit's tree"; exit 1; }
    h="$(commit_hash "$tree")"
    if [ -f "$STAMPS/$h" ]; then echo "bots stamp: these files passed already ($(cat "$STAMPS/$h")), no run"; exit 0; fi
    log="$STAMPS/$h.log"
    pid="$(cat "$STAMPS/$h.pid" 2>/dev/null)"
    if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; then
      echo "bots stamp: the run of these files is already in the queue (process $pid), waiting for it"
    else
      rm -f "$STAMPS/$h.failed"
      # Detached: git does not wait for it, it keeps its ticket in the lock queue after this commit gives up.
      ( exec < /dev/null > "$log" 2>&1; unset GIT_INDEX_FILE; exec bash "$0" run "$h" "$tree" ) &
      echo $! > "$STAMPS/$h.pid"   # at once, so a commit right after finds it (the run writes the same number)
      echo "bots stamp: a run of exactly these files started (log $log)"
    fi
    waited=0; limit="${BOTS_GATE_WAIT:-60}"
    while [ "$waited" -lt "$limit" ]; do
      [ -f "$STAMPS/$h" ] && { echo "bots stamp: passed"; exit 0; }
      [ -f "$STAMPS/$h.failed" ] && { echo "bots stamp: FAILED:"; grep -viE 'warning|^\s*$' "$log" | tail -15; exit 1; }
      sleep 2; waited=$((waited + 2))
    done
    echo "bots stamp: still waiting for its turn (it keeps its place in the queue); commit again when it ends: $log"
    exit 75
    ;;
  *) sed -n '2,20p' "$0"; exit 2 ;;
esac
