#!/usr/bin/env bash
# Copies a tournament run's films (shift-sim's tools/headless/out/<run>/films/: *.film plus index.json) into the app's data
# folder, where the replay viewer lists them (13 Nov). The films folder is replaced whole.
# Usage: bash unity/tools/install_films.sh tools/headless/out/round6a/films
set -eu
src="${1:?films folder}"
dst="$HOME/Library/Application Support/hollowtide/Hollowtide/films"
[ -f "$src/index.json" ] || { echo "install films: no index.json in $src"; exit 1; }
mkdir -p "$dst"
find "$dst" -mindepth 1 -delete
cp "$src"/*.film "$src/index.json" "$dst/"
echo "install films: $(ls "$dst"/*.film | wc -l | tr -d ' ') films, $(du -sh "$dst" | cut -f1), in $dst"
