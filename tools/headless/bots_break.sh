#!/usr/bin/env bash
# His rule (CLAUDE.md Tests, 28 Nov): every new test is seen RED with its behaviour broken on purpose, then GREEN with the code put back.
# This runs the bot tests on a PRIVATE COPY of the last commit (sim/, content/ and tools/headless/ of HEAD, exported under
# tmp/bots-break/<name>/), never the shared folder: other sessions' half done files cannot change the result, and other sessions' builds
# meanwhile never see the break. Your own files not yet committed are laid on top with BOTS_BREAK_ADD (paths under tools/headless/, or
# new test files from anywhere). Then in each file it replaces the exact text OLD (found once, else it refuses) by NEW, builds the copy and
# runs its bot tests named ONLY, under the build lock. With no OLD/NEW triples it runs the copy as it is: the green half.
#   [BOTS_BREAK_ADD="<files>"] bash tools/headless/bots_break.sh <name> '<ONLY names, comma list>' [<file under tools/headless> '<old>' '<new>' ...]
# FTT-441.
root="$(cd "$(dirname "$0")/../.." && pwd)"
dotnet="${DOTNET:-/Users/yassineboujida/.dotnet/dotnet}"
name="${1:?name}"; only="${2:?ONLY names}"; shift 2
base="$root/tmp/bots-break/$name"
copy="$base/tools/headless"
mkdir -p "$base"
find "$base" -mindepth 1 -maxdepth 1 ! -name tools -exec find {} -delete \;
find "$copy" -name '*.cs' -delete 2>/dev/null
git -C "$root" archive HEAD sim content tools/headless docs/tools/architecture/known-red/bots.txt | tar -x -C "$base" || exit 1
for f in ${BOTS_BREAK_ADD:-}; do
  case "$f" in /*) src="$f" ;; *) src="$root/$f" ;; esac
  case "$src" in "$root/tools/headless/"*) dst="$copy/${src#"$root/tools/headless/"}" ;; *) dst="$copy/$(basename "$src")" ;; esac
  mkdir -p "$(dirname "$dst")"; cp "$src" "$dst" || exit 1
done
while [ $# -ge 3 ]; do
  python3 -I -c '
import sys
f, old, new = sys.argv[1:4]
s = open(f, encoding="utf-8").read()
n = s.count(old)
if n != 1:
    sys.exit(f"refused: the text is found {n} times in {f}")
open(f, "w", encoding="utf-8").write(s.replace(old, new))
print("broken on purpose:", f.split("/")[-1], "|", old.strip()[:100], "->", new.strip()[:100])
' "$copy/$1" "$2" "$3" || exit 1
  shift 3
done
lock="$root/unity/tools/with-lock.sh"
rm -f "$copy/bin/Release/net8.0/Hollowtide.Headless.dll"
"$lock" --no-grant --light bash "$root/unity/tools/build-step.sh" "$dotnet" build -c Release "$copy" -v q -nologo 2>&1 | grep -E ' error |Error\(s\)' || true
dll="$copy/bin/Release/net8.0/Hollowtide.Headless.dll"
[ -f "$dll" ] || { echo "no build of the copy"; exit 1; }
"$lock" --no-grant --light "$dotnet" "$dll" bot-tests --only "$only" 2>&1 | grep -E '^(ok|FAIL|off|red) |bot tests:'
