#!/bin/bash
# The learner's best and worst game as films in his Replays menu, beside the films already installed (the installer replaces the whole folder,
# so the installed films and their index are copied in first, any older learner films left out).
# Usage: bash tools/learner/films.sh [--seeds 1-4]   (the games run under the build lock through make learner-chunk)
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
installed="$HOME/Library/Application Support/hollowtide/Hollowtide/films"
make -C "$repo" learner-chunk ARGS="films $*"
merged="$here/out/films-merged"
mkdir -p "$merged"
find "$merged" -mindepth 1 -delete
python3 -I "$here/merge_films.py" "$installed" "$here/out/films" "$merged"
bash "$repo/unity/tools/install_films.sh" "$merged"
