#!/bin/bash
# The whole bot test suite on a private copy of HEAD (plus BOTS_BREAK_ADD files), one test family per light run, so each run stays
# under the light lock's 300 s and his open game is never starved (FTT-504, 29 Nov: a whole pass in one run is too long for a light turn).
#   [BOTS_BREAK_ADD="<files>"] bash tools/headless/bots_families.sh <name> [<family> ...]
# With no family named it runs every family the test files declare. Prints each test line, then one line per family with its seconds.
root="$(cd "$(dirname "$0")/../.." && pwd)"
name="${1:?name}"; shift
bash "$root/tools/headless/bots_break.sh" "$name" '@no-test-is-named-this@' >/dev/null || { echo "the copy did not build"; exit 1; }
copy="$root/tmp/bots-break/$name/tools/headless"
dll="$copy/bin/Release/net8.0/Hollowtide.Headless.dll"
dotnet="${DOTNET:-/Users/yassineboujida/.dotnet/dotnet}"
fams=("$@")
[ ${#fams[@]} -eq 0 ] && fams=($(grep -rhoE '\("[a-z:]+ [a-z0-9-]+", set' "$copy"/BotTests*.cs | sed -E 's/^\("([a-z:]+) .*/\1/' | sort -u))
for f in "${fams[@]}"; do
  start=$(date +%s)
  "$root/unity/tools/with-lock.sh" --no-grant --light "$dotnet" "$dll" bot-tests --only "$f " 2>&1 | grep -E '^(ok|FAIL|off|red) |bot tests:'
  echo "family $f: $(( $(date +%s) - start )) s"
done
