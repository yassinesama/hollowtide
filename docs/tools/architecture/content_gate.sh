#!/bin/bash
# The content's own checks on a copy of a commit (28 Nov, FTT-448 follow up; the lead: content/check.py crashed for 15 h and nobody saw
# it, so safe_map.py refused every map). tests_stamp.sh live runs it in its copy before the rules tests.
#   bash content_gate.sh <copy folder>
# 1. check.py on the copy's content (every map loaded in the sim, tools/headless built from the copy), held to its known problems,
#    known-red/content.txt in the copy (content_problems.py: a new problem or a crash refuses, an old one passes).
# 2. audit.py on the copy's content, which must pass.
# Both look up models, icons and code under unity/, which a content commit does not change: the copy gets a link to the shared unity/
# folder (tests_stamp.sh's clean up deletes the link, never what it points to). Exit 1 with FAIL lines naming what is wrong.
SRC="$1"
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../../.." && pwd)"
[ -d "$SRC/content" ] || { echo "FAIL content gate: no content folder in $SRC"; exit 1; }
[ -e "$SRC/unity" ] || ln -s "$ROOT/unity" "$SRC/unity"
# 28 Nov night: the copy holds the commit's own unity/Assets (tests_stamp.sh live), but Bridge/Resources/Content is made by the build
# from content/ and git ignores it, so audit.py said three files load "Content/..." from no Resources folder. The generated folder
# is linked from the shared tree: it is no part of any commit.
GEN="unity/Assets/Hollowtide/Bridge/Resources/Content"
if [ -d "$SRC/unity/Assets" ] && [ ! -L "$SRC/unity" ] && [ ! -e "$SRC/$GEN" ] && [ -d "$ROOT/$GEN" ]; then mkdir -p "$(dirname "$SRC/$GEN")"; ln -s "$ROOT/$GEN" "$SRC/$GEN"; fi
echo "$(date +%H:%M:%S) content gate: check.py on the commit's content"
python3 -I "$SRC/content/check.py" "$SRC/content" > "$SRC/content-check.txt" 2>&1
python3 -I "$HERE/content_problems.py" check "$SRC/content-check.txt" "$SRC/docs/tools/architecture/known-red/content.txt" || exit 1
echo "$(date +%H:%M:%S) content gate: audit.py on the commit's content"
if ! python3 -I "$SRC/content/audit.py" > "$SRC/content-audit.txt" 2>&1 || ! grep -q "audit: all checks passed" "$SRC/content-audit.txt"; then
  grep -iE "fail|error|Traceback" "$SRC/content-audit.txt" | head -8 | sed 's/^/FAIL audit: /'
  tail -3 "$SRC/content-audit.txt"
  exit 1
fi
echo "$(date +%H:%M:%S) content gate: passed"
