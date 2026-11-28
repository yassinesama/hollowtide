#!/bin/bash
# The final build's Codex review (28 Nov, FTT-241): a commit range, one area at a time, read only, on his ChatGPT login. Unlike
# review_push.sh (one verdict line, the diff cut to 1,500 lines, it can refuse a push) this one reads the whole range of each area and
# lists findings for a person to triage; it refuses nothing. Only committed code: the shared tree's unsaved work of other sessions is
# never in the diff.
#   bash docs/tools/architecture/review_range.sh <base commit> <head commit> [area ...]   areas: rules drawing screens bridge (default all)
# Each review is kept in unity/Logs/review/final-<base>-<head>-<area>.md
set -u
base="$1"; head="$2"; shift 2
root="$(cd "$(dirname "$0")/../../.." && pwd)"
# Pinned once: other sessions commit while Codex reads, and a "HEAD" read per area gave each area another end (28 Nov).
base="$(git -C "$root" rev-parse --short=8 "$base")" || exit 1
head="$(git -C "$root" rev-parse --short=8 "$head")" || exit 1
out="$root/unity/Logs/review"; mkdir -p "$out"
paths() {   # the files of one area, as git pathspecs
  case "$1" in
    rules)   echo "sim/" ;;
    drawing) echo "unity/Assets/Hollowtide/World/" ;;
    screens) echo "unity/Assets/Hollowtide/UI/" ;;
    bridge)  echo "unity/Assets/Hollowtide/Bridge/ :(exclude)unity/Assets/Hollowtide/Bridge/Sim/ :(exclude)unity/Assets/Hollowtide/Bridge/Resources/" ;;
    *) return 1 ;;
  esac
}
command -v codex > /dev/null 2>&1 || { echo "review: codex not installed"; exit 1; }
for area in ${*:-rules drawing screens bridge}; do
  spec="$(paths "$area")" || { echo "review: no area $area"; continue; }
  diff_file="$out/final-$base-$head-$area.diff"; review_file="$out/final-$base-$head-$area.md"
  # shellcheck disable=SC2086
  git -C "$root" diff "$base" "$head" -- $spec ':(exclude)*.meta' ':(exclude)*.asset' ':(exclude)*.json' > "$diff_file"
  lines=$(wc -l < "$diff_file" | tr -d ' ')
  [ "$lines" -eq 0 ] && { echo "$(date +%H:%M:%S) review $area: no change"; continue; }
  echo "$(date +%H:%M:%S) review $area: $lines diff lines, Codex reading"
  prompt="You review the code a Unity tower defence game changed between two commits, in one area ($area), before the build the player plays.
The repo's rules are in CLAUDE.md at the repo root: read it first. The diff is on stdin; read the files around it in the repo when needed.
Report only real problems in the CHANGED lines, most severe first:
1. bugs: wrong results, a crash or exception, an index out of range, a null, state not reset between games, a value read before it is set,
   behaviour that differs from what the commit says it does;
2. clear breaks of a CLAUDE.md rule (a kind name typed in drawing, bridge or screen code, a second mechanism for one job, a copied block,
   a reference that points the wrong way).
For each: file:line, one sentence on what goes wrong and when, and how sure you are (sure or maybe). No style notes, no praise, no summary
of the diff. If you find nothing, say 'nothing found' and stop."
  codex exec -m gpt-5.6-sol -s read-only -C "$root" -o "$review_file" "$prompt" < "$diff_file" > /dev/null 2>&1
  if [ -s "$review_file" ]; then echo "$(date +%H:%M:%S) review $area: done, $review_file"; else echo "$(date +%H:%M:%S) review $area: no review (check codex login status)"; fi
done
