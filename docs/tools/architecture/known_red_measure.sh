#!/bin/bash
# Measures the known-red lists on a commit (FTT-448): runs the ui, sim and live tests on exactly that commit (tests_stamp.sh run, each
# in its own copy and lock turn) and writes the names of the tests that failed into docs/tools/architecture/known-red/<area>.txt.
#   bash docs/tools/architecture/known_red_measure.sh [commit, default HEAD] [areas, default "ui sim live"]
# Then read the diff and commit the lists. A list only shrinks after this first fill: use it again only to take fixed tests out.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
STAMP="$ROOT/docs/tools/architecture/tests_stamp.sh"
tree="$(git -C "$ROOT" rev-parse "${1:-HEAD}^{tree}")" || exit 1
for area in ${2:-ui sim live}; do
  h="$(bash "$STAMP" "$area" commit-hash "$tree")"
  echo "$(date +%H:%M:%S) known red: $area tests on tree $tree (hash $h)"
  bash "$STAMP" "$area" run "$h" "$tree" > "$ROOT/tmp/known-red-$area.log" 2>&1
  red="$ROOT/tmp/$area-test-stamps/$h.red"
  list="$ROOT/docs/tools/architecture/known-red/$area.txt"
  head -1 "$list" > "$list.new"
  [ -f "$red" ] && cat "$red" >> "$list.new"
  mv "$list.new" "$list"
  echo "$(date +%H:%M:%S) known red: $area: $(grep -vc '^#' "$list") red (log tmp/known-red-$area.log)"
done
