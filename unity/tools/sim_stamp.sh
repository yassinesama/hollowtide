#!/usr/bin/env bash
# Fills the bridge copy of sim/Game/SimBuild.cs with the sim commit just synced (SYNCED_FROM) and the content commit
# (the last commit touching content/, with +dirty when content has changes not committed), so every save and run log
# header says which sim and content made it (sim aca3498, 12 Nov). Run by make sim-sync after the copy.
set -eu
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
FILE="$ROOT/unity/Assets/Hollowtide/Bridge/Sim/Game/SimBuild.cs"
[ -f "$FILE" ] || { echo "sim stamp: no $FILE (sim older than aca3498), nothing stamped"; exit 0; }
sim="$(cat "$ROOT/unity/Assets/Hollowtide/Bridge/Sim/SYNCED_FROM")"
content="$(git -C "$ROOT" log -1 --format=%h -- content)"
if [ -n "$(git -C "$ROOT" status --porcelain -- content)" ]; then content="$content+dirty"; fi
sed -i '' -e "s|public const string Commit = \"[^\"]*\";|public const string Commit = \"$sim\";|" -e "s|public const string ContentCommit = \"[^\"]*\";|public const string ContentCommit = \"$content\";|" "$FILE"
grep -c "\"$sim\"" "$FILE" >/dev/null || { echo "sim stamp: Commit line not found in $FILE"; exit 1; }
# 24 Nov (design: a record is refused only when the rules really differ): the rules' fingerprint, the first 12 hex of sha1 of
# "<tree of sim/Core> <tree of sim/Game>" at the synced commit (sim/View only draws and is not in the state hash), and the content's,
# the first 12 hex of the tree of content/ at its commit ("dirty" when content has changes not committed). Filled only when
# SimBuild.cs has the RulesTree and ContentTree constants; the record writer stamps the same in each index row.
if grep -q "RulesTree" "$FILE"; then
  rules_tree="$(printf '%s %s' "$(git -C "$ROOT" rev-parse "$sim:sim/Core")" "$(git -C "$ROOT" rev-parse "$sim:sim/Game")" | shasum -a 1 | cut -c1-12)"
  ccommit="${content%+dirty}"
  content_tree="$(git -C "$ROOT" rev-parse "$ccommit:content" | cut -c1-12)"
  [ "$content" != "$ccommit" ] && content_tree="dirty"
  sed -i '' -e "s|public const string RulesTree = \"[^\"]*\";|public const string RulesTree = \"$rules_tree\";|" -e "s|public const string ContentTree = \"[^\"]*\";|public const string ContentTree = \"$content_tree\";|" "$FILE"
  echo "sim stamp: rules tree $rules_tree, content tree $content_tree"
fi
echo "sim stamp: sim $sim, content $content"
