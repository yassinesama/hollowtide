#!/bin/bash
# Copy the sim from its last commit (not the working tree) into the Unity bridge, so a build never
# carries shift-sim's half-done edits. Prints the commit it copied.
set -e
repo=$(cd "$(dirname "$0")/../.." && pwd)
tmp=$(mktemp -d)
git -C "$repo" archive HEAD sim/Core sim/Game | tar -x -C "$tmp"
rsync -a --delete --exclude bin --exclude obj --exclude .build --exclude .gitignore --exclude "*.csproj" --exclude "*.meta" "$tmp/sim/Core" "$tmp/sim/Game" "$repo/unity/Assets/Hollowtide/Bridge/Sim/"
find "$tmp" -delete
echo "$(date +%H:%M:%S) sim synced from commit $(git -C "$repo" log --oneline -1 -- sim/ | cut -c1-60)"
