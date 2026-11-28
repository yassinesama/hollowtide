#!/bin/bash
# His builds come from a commit, never from the shared working tree (28 Nov, FTT-451, his words: "of course the build should be a
# release so a commit"). The side build compiled whatever sat in unity/: on 28 Nov world's unfinished elevator drawing went into
# a build of his game and hung the sinking scene.
#
#   bash unity/tools/with-lock.sh bash unity/tools/release_build.sh <commit> [scene ...]     then, his game closed: swap_side.sh
#
# A private copy of the repository (RELEASE_DIR, default ../hollowtide-release, a "git clone --shared": its own folder and .git,
# the objects read from this one) is moved to exactly <commit> and cleaned of anything not in it, and pass_side.sh runs THERE:
# the rules, the content, the code, the scenes, every file the build reads is the commit's. The app it proves is then copied into
# this repository's unity/build/mac-side, where swap_side.sh takes it as before. Sessions may keep saving in the shared tree.
# Its Unity import cache (unity/Library) stays between builds; the first time it starts as an instant copy of this one's (APFS clone).
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
REL="${RELEASE_DIR:-$(cd "$ROOT/.." && pwd)/hollowtide-release}"
say() { echo "$(date +%H:%M:%S) release: $*"; }
COMMIT="$(git -C "$ROOT" rev-parse --short=8 "${1:?usage: release_build.sh <commit> [scene ...]}^{commit}")" || exit 1
shift

if [ ! -d "$REL/.git" ]; then
  say "making the private copy in $REL"
  git clone --quiet --shared --no-checkout "$ROOT" "$REL" || { say "clone failed"; exit 1; }
fi
git -C "$REL" fetch --quiet origin || { say "fetch from $ROOT failed"; exit 1; }
git -C "$REL" -c advice.detachedHead=false checkout --quiet --force --detach "$COMMIT" || { say "checkout of $COMMIT failed"; exit 1; }
# Anything not in the commit goes, except what Unity and the builds keep between runs (all ignored by git, so -x is never used).
git -C "$REL" clean --quiet -fd || { say "clean failed"; exit 1; }
left="$(git -C "$REL" status --porcelain --untracked-files=no | head -3)"
[ -z "$left" ] || { say "the copy still differs from $COMMIT: $left"; exit 1; }
if [ ! -d "$REL/unity/Library" ] && [ -d "$ROOT/unity/Library" ]; then
  say "first build: the import cache starts as a copy of this repository's (instant on APFS)"
  cp -cR "$ROOT/unity/Library" "$REL/unity/Library" 2>/dev/null || cp -R "$ROOT/unity/Library" "$REL/unity/Library"
fi
# The folders a build writes into, which git does not hold (28 Nov: the first build of a new copy failed in 7 s, the save guard's start
# mark and Unity's log had no folder).
mkdir -p "$REL/unity/build" "$REL/unity/Logs"
# RELEASE_WEB=1 (28 Nov, FTT-446): the web build of the commit instead of the Mac one, in the copy (final_build.sh WEB_ONLY), then
# web_deploy.py: the laptop check (LAPTOP_MAP) and, when it passes, the upload. NO_UPLOAD=1 stops before the upload.
if [ "${RELEASE_WEB:-0}" = 1 ]; then
  say "web build of $COMMIT in $REL"
  WEB_ONLY=1 bash "$REL/unity/tools/final_build.sh" "$COMMIT" || { say "the web build failed"; exit 1; }
  if [ "${NO_UPLOAD:-0}" = 1 ]; then say "web ready in $REL/unity/build/web, not uploaded (NO_UPLOAD=1)"; exit 0; fi
  python3 -I "$REL/game/tools/web_deploy.py"; exit $?
fi
say "building $COMMIT in $REL (exactly the commit, nothing from the shared tree)"
# This repository's pass_side.sh, pointed at the copy (PASS_ROOT): an older commit's own pass_side typed this repository's path and
# built the shared tree (28 Nov, the first release build). The tools it calls inside the copy are the commit's own.
PASS_ROOT="$REL" bash "$ROOT/unity/tools/pass_side.sh" "$COMMIT" "$@"; rc=$?
[ -d "$REL/unity/build/mac-side/Hollowtide.app" ] || { say "no app was built in $REL, nothing copied"; exit 1; }
# 0 passed, 76 built beside his open game (not proven); anything else: nothing is copied, his game folder is untouched.
if [ "$rc" != 0 ] && [ "$rc" != 76 ]; then say "the build or a scene failed (exit $rc), nothing copied; logs in $REL/unity/Logs"; exit "$rc"; fi
[ "${RELEASE_COPY:-1}" = 0 ] && { say "proof only (RELEASE_COPY=0): the app stays in $REL/unity/build/mac-side, nothing copied for his game"; exit "$rc"; }
mkdir -p "$ROOT/unity/build/mac-side"
rsync -a --delete "$REL/unity/build/mac-side/" "$ROOT/unity/build/mac-side/" || { say "copying the app back failed"; exit 1; }
say "the app of $COMMIT is in $ROOT/unity/build/mac-side ($(cat "$ROOT/unity/build/mac-side/Hollowtide.app/Contents/built-from.txt" 2>/dev/null)); swap_side.sh puts it in his game folder"
exit "$rc"
