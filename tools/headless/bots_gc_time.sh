#!/usr/bin/env bash
# Times the bot tests with the one-thread memory cleaner and with the server one (FTT-441, 28 Nov: the rules tests went 174 s to 58 s
# with ServerGarbageCollection). Runs the BUILT tool (make bots-build first), once each way, under one hold of the build lock.
#   bash tools/headless/bots_gc_time.sh [part of the test names, as make bots-test ONLY=; empty for all]
root="$(cd "$(dirname "$0")/../.." && pwd)"
# BOTS_BIN: another built tool folder (a private copy of HEAD from bots_break.sh) when the shared folder holds other sessions' half done rules.
dll="${BOTS_BIN:-$root/tools/headless/bin/Release/net8.0}/Hollowtide.Headless.dll"
dotnet="${DOTNET:-/Users/yassineboujida/.dotnet/dotnet}"
only="${1:-}"
inner='
dotnet="$1"; dll="$2"; only="$3"
for gc in 0 1; do
  echo "$(date +%H:%M:%S) bot tests with DOTNET_gcServer=$gc${only:+, only $only}"
  s=$(date +%s)
  if [ -n "$only" ]; then out=$(DOTNET_gcServer=$gc "$dotnet" "$dll" bot-tests --only "$only"); else out=$(DOTNET_gcServer=$gc "$dotnet" "$dll" bot-tests); fi
  e=$(date +%s)
  echo "$(date +%H:%M:%S) gcServer=$gc: $((e - s)) s, $(echo "$out" | grep -c "^ok ") ok, $(echo "$out" | grep -c "^FAIL ") failed, $(echo "$out" | grep -c "^off ") off"
done
'
"$root/unity/tools/with-lock.sh" --no-grant bash "$root/tools/while_game_closed.sh" bash -c "$inner" _ "$dotnet" "$dll" "$only"
