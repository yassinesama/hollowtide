#!/bin/bash
# The reviewer on every push (guard 3, his yes on 20 Nov): Codex, read only, on his ChatGPT login (no token cost), reads the code
# diff being pushed against the repo's rules (CLAUDE.md) and answers one verdict line. It can refuse the push.
#
#   bash docs/tools/architecture/review_push.sh <base commit> <head commit>
#
# Kept cheap: only a diff that touches code (sim/, unity/**/*.cs, docs/tools/**/*.py) is reviewed; the diff is cut to 1,500 lines;
# low reasoning effort; 6 minutes at most. It refuses ONLY on an explicit "VERDICT: BLOCK" naming a rule of CLAUDE.md that the
# diff breaks; a Codex that is missing, logged out, slow or unsure lets the push through with one line saying so (a broken tool
# never blocks his work). Every review is kept in unity/Logs/review/ for the next session to read.
# Skip for one push, only with shift-audit's word: HOLLOWTIDE_REVIEW_OVERRIDE=1
set -u
base="$1"; head="$2"
root=$(git rev-parse --show-toplevel)
[ -n "${HOLLOWTIDE_REVIEW_OVERRIDE:-}" ] && { echo "review: skipped (override)"; exit 0; }
files=$(git -C "$root" diff --name-only "$base" "$head" -- 'sim/*.cs' 'sim/**/*.cs' 'unity/Assets/Hollowtide/**/*.cs' 'docs/tools/**/*.py' | grep -v '/Bridge/Sim/')
[ -z "$files" ] && { echo "review: no code in this push"; exit 0; }
command -v codex >/dev/null 2>&1 || { echo "review: codex not installed, push not reviewed"; exit 0; }
out="$root/unity/Logs/review"; mkdir -p "$out"
stamp=$(date +%Y%m%d-%H%M%S)
diff_file="$out/$stamp.diff"; verdict_file="$out/$stamp.review.txt"
git -C "$root" diff "$base" "$head" -- $files | head -n 1500 > "$diff_file"
prompt="You review a push to a Unity game repo. The repo's rules are in CLAUDE.md at the repo root: read it first. The diff is on stdin.
Look ONLY for a clear break of one of these rules in the ADDED lines: a kind name (a monster, building, unit id) typed in drawing,
bridge or screen code instead of a word on its row; a second mechanism for a job one already does (a second reader of a content
file, a second upgrade ladder, a second place that works out the ground's height in metres; the rules asking the grid whether a cell is on a plateau
is not one, and the rules may not call MapView, which sits above them); a copied block of code; a reference that points the wrong way (the rules
using Unity, the screens reaching into the bridge or the drawing); a test written into a tracked folder; a new shared mechanism
with no why note in docs/why (a shared mechanism is a C# class under sim/ or unity/ that other game code calls or plugs into; a part
file of an existing class, a moved type, a test, a tool under docs/tools, and a screen or panel built on UiKit that the screens
only open and fill, like NightPanel or StartMenu, are not). Ignore style, naming and anything you are unsure of.
Answer with exactly one line first: either 'VERDICT: PASS' or 'VERDICT: BLOCK: <the rule> at <file>:<line>: <what to do instead>'.
Then at most five short lines of notes."
start=$(date +%s)
( perl -e 'alarm shift; exec @ARGV' 360 codex exec -c model_reasoning_effort=low -s read-only -C "$root" -o "$verdict_file" "$prompt" < "$diff_file" > "$out/$stamp.log" 2>&1 ) || true
# 20 Nov: the default model answered "at capacity" once: one retry on the deep review model of codex_review.sh before giving up.
if [ ! -s "$verdict_file" ] && grep -q "at capacity" "$out/$stamp.log" 2>/dev/null; then
  ( perl -e 'alarm shift; exec @ARGV' 360 codex exec -m gpt-5.6-sol -s read-only -C "$root" -o "$verdict_file" "$prompt" < "$diff_file" >> "$out/$stamp.log" 2>&1 ) || true
fi
secs=$(( $(date +%s) - start ))
if [ ! -s "$verdict_file" ]; then echo "review: codex gave no answer in ${secs}s (see unity/Logs/review/$stamp.log), push not reviewed"; exit 0; fi
line=$(grep -m1 -E '^VERDICT:' "$verdict_file")
if echo "$line" | grep -q '^VERDICT: BLOCK'; then
  echo "Refused by the reviewer (${secs}s): ${line#VERDICT: BLOCK: }" >&2
  echo "Full review: unity/Logs/review/$stamp.review.txt. Fix it, or if the reviewer is wrong, say so to shift-audit." >&2
  exit 1
fi
echo "review: ${line:-no verdict line, push not blocked} (${secs}s)"
exit 0
