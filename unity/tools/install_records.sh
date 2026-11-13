#!/usr/bin/env bash
# Copies a tournament run's event-sourced records (shift-sim's tools/headless/out/<run>/records/: one folder per game plus
# index.json) into the app's data folder, where the replay viewer lists them (13 Nov). The records folder is replaced whole.
# Usage: bash unity/tools/install_records.sh tools/headless/out/round8a/records
set -eu
src="${1:?records folder}"
dst="$HOME/Library/Application Support/hollowtide/Hollowtide/records"
[ -f "$src/index.json" ] || { echo "install records: no index.json in $src"; exit 1; }
mkdir -p "$dst"
find "$dst" -mindepth 1 -delete
cp -R "$src"/. "$dst"/
echo "install records: $(find "$dst" -mindepth 1 -maxdepth 1 -type d | wc -l | tr -d ' ') records, $(du -sh "$dst" | cut -f1), in $dst"
