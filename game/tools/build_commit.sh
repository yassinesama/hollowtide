#!/bin/bash
# FTT-533: prints the commit a build was made from, read from its built-from.txt (the first commit id in it, for example
# "rules a789047d, content 4d115636" gives a789047d). Used to label each upload on itch with the build's commit.
# Prints nothing and fails when the file is missing or holds no commit. Usage: build_commit.sh <built-from.txt>
set -euo pipefail
f="${1:-}"
[ -f "$f" ] || exit 1
grep -o -E '\b[0-9a-f]{7,40}\b' "$f" | head -1 | grep .
