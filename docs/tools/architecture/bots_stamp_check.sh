#!/usr/bin/env bash
# Proves the bots' test stamp (docs/tools/architecture/bots_stamp.sh) on a throwaway repository with its own lock, never the real one.
# 1. The hash: the working tree and the commit of the same files hash the same; a changed file, a new untracked file differ; an ignored
#    file does not count.
# 2. The gate: without a stamp it starts ONE run of the committed files and says "commit again" when the run waits; a second commit of
#    the same files finds that run, never starts another; when the run passed, the next commit goes through with no run.
# 3. A failing run refuses the commit with its lines.
# 4. The run keeps its place: the lock is held, the gate gives up, a run that arrives later goes after the gate's run.
# make lock-check runs it after lock_order_check.sh.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REAL="$(cd "$HERE/../../.." && pwd)"
d="$(mktemp -d -t ht-bots-stamp)"
trap 'find "$d" -delete 2>/dev/null' EXIT
fail() { echo "bots stamp check: FAIL, $*"; exit 1; }
r="$d/repo"
mkdir -p "$r/tools/headless" "$r/sim" "$r/content" "$r/unity/tools" "$r/docs/tools/architecture"
cp "$REAL/unity/tools/with-lock.sh" "$REAL/unity/tools/machine-recorder.sh" "$r/unity/tools/"
cp "$HERE/bots_stamp.sh" "$HERE/tests_stamp.sh" "$r/docs/tools/architecture/"   # bots_stamp.sh is a wrapper of tests_stamp.sh since FTT-448
S="$r/docs/tools/architecture/bots_stamp.sh"
g() { git -C "$r" "$@"; }
g init -q; g config user.email check@local; g config user.name check
echo 'tmp/' > "$r/.gitignore"; echo 'bin/' >> "$r/.gitignore"
echo a > "$r/tools/headless/A.cs"; echo s > "$r/sim/S.cs"; echo c > "$r/content/c.json"
mkdir -p "$r/docs/tools/architecture/known-red"; : > "$r/docs/tools/architecture/known-red/bots.txt"   # the bots area copies it (FTT-497)
g add -A; g commit -qm one
export BOTS_STAMP_ROOT="$r"
export BUILD_LOCK_DIR="$d/lock"   # the lock, its queue and the machine records of these runs stay in the throwaway folder
mkdir -p "$BUILD_LOCK_DIR"

# 1. the hash
[ "$(bash "$S" tree-hash)" = "$(bash "$S" commit-hash HEAD^{tree})" ] || fail "a clean tree and its commit hash differently"
mkdir -p "$r/tools/headless/bin"; echo x > "$r/tools/headless/bin/out.dll"
[ "$(bash "$S" tree-hash)" = "$(bash "$S" commit-hash HEAD^{tree})" ] || fail "an ignored file changed the hash"
echo a2 > "$r/tools/headless/A.cs"
[ "$(bash "$S" tree-hash)" != "$(bash "$S" commit-hash HEAD^{tree})" ] || fail "a changed file did not change the hash"
g add tools/headless/A.cs
[ "$(bash "$S" tree-hash)" = "$(bash "$S" commit-hash "$(g write-tree)")" ] || fail "a staged change and the tree hash differently"
echo n > "$r/tools/headless/New.cs"
[ "$(bash "$S" tree-hash)" != "$(bash "$S" commit-hash "$(g write-tree)")" ] || fail "an untracked file did not change the hash"
rm "$r/tools/headless/New.cs"

# 2. the gate: one run, "commit again", then no run
export BOTS_STAMP_RUNNER="echo run >> '$d/runs'; sleep 4"
out="$(BOTS_GATE_WAIT=1 bash "$S" gate)"; st=$?
[ "$st" -eq 75 ] || fail "the first commit without a stamp ended $st, right is 75 (commit again): $out"
out="$(BOTS_GATE_WAIT=1 bash "$S" gate)"; st=$?
echo "$out" | grep -q "already in the queue" || fail "a second commit of the same files did not find the run in the queue: $out"
sleep 6
out="$(bash "$S" gate)"; st=$?
[ "$st" -eq 0 ] && echo "$out" | grep -q "passed already" || fail "after the run passed, the commit still ran something ($st): $out"
[ "$(wc -l < "$d/runs" | tr -d ' ')" = 1 ] || fail "$(wc -l < "$d/runs") runs for one set of files, right is 1"

# 3. a failing run refuses
echo a3 > "$r/tools/headless/A.cs"; g add tools/headless/A.cs
out="$(BOTS_STAMP_RUNNER="echo broken test; exit 1" BOTS_GATE_WAIT=20 bash "$S" gate)"; st=$?
[ "$st" -eq 1 ] && echo "$out" | grep -q "broken test" || fail "a failing run did not refuse with its lines ($st): $out"

# 4. the run keeps its place in the queue
echo a4 > "$r/tools/headless/A.cs"; g add tools/headless/A.cs
bash "$r/unity/tools/with-lock.sh" --no-grant bash -c "sleep 6" > /dev/null 2>&1 &
sleep 1
out="$(BOTS_STAMP_RUNNER="echo G >> '$d/order'" BOTS_GATE_WAIT=1 bash "$S" gate)"; st=$?
[ "$st" -eq 75 ] || fail "the gate behind a held lock ended $st, right is 75: $out"
sleep 1
bash "$r/unity/tools/with-lock.sh" --no-grant bash -c "echo Y >> '$d/order'" > /dev/null 2>&1
sleep 3
order="$(tr '\n' ' ' < "$d/order" 2>/dev/null | sed 's/ $//')"
[ "$order" = "G Y" ] || fail "the runs went '$order', right is 'G Y' (the gate's run lost its place)"
wait
echo "bots stamp check: ok, the hash follows exactly the files, one run per set of files, a pass lets the next commit through with no run, a failure refuses, the gate's run keeps its place in the queue"
