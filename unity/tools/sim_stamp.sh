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
echo "sim stamp: sim $sim, content $content"
