#!/bin/bash
# Measures the known-red lists on a commit (FTT-448): runs the ui, sim and live tests on exactly that commit (tests_stamp.sh run, each
# in its own copy and lock turn) and writes the names of the tests that failed into docs/tools/architecture/known-red/<area>.txt.
#   bash docs/tools/architecture/known_red_measure.sh [commit, default HEAD] [areas, default "ui sim live"]
# Then read the diff and commit the lists. A list only shrinks after this first fill: use it again only to take fixed tests out.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
STAMP="$ROOT/docs/tools/architecture/tests_stamp.sh"
tree="$(git -C "$ROOT" rev-parse "${1:-HEAD}^{tree}")" || exit 1
for area in ${2:-ui sim live}; do
  if [ "$area" = content ]; then
    # The content check's known problems (content_problems.py): check.py on a copy of the commit's content, under the lock (it builds
    # tools/headless), its problem lines written to known-red/content.txt.
    src="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/ht-content-known-XXXXXX")" && pwd -P)"
    git -C "$ROOT" archive "$tree" sim content tools/headless unity/Assets | tar -x -C "$src"   # the commit's own unity files, as the gate's copy
    echo "$(date +%H:%M:%S) known red: content check on tree $tree"
    bash "$ROOT/unity/tools/with-lock.sh" --no-grant python3 -I "$src/content/check.py" "$src/content" > "$ROOT/tmp/known-red-content.log" 2>&1
    list="$ROOT/docs/tools/architecture/known-red/content.txt"
    echo "# content/check.py problems at the last commit (content_problems.py, no new problem). One line per problem. Only shrinks." > "$list.new"
    python3 -I "$ROOT/docs/tools/architecture/content_problems.py" list "$ROOT/tmp/known-red-content.log" >> "$list.new" || { echo "content check gave no verdict, see tmp/known-red-content.log"; rm -f "$list.new"; find "$src" -delete; continue; }
    mv "$list.new" "$list"
    find "$src" -delete
    echo "$(date +%H:%M:%S) known red: content: $(grep -vc '^#' "$list") problems (log tmp/known-red-content.log)"
    continue
  fi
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
