#!/usr/bin/env bash
# The bot tests with coverage (FTT-441, 28 Nov): which lines of the bot code they run. Copies the BUILT tool (make bots-build first) into
# the out folder, marks the copy's bot code with coverlet (`dotnet tool install -g coverlet.console`; Microsoft's dotnet-coverage records
# nothing on this Mac, its profiler does not start), runs `bot-tests` on the copy under the build lock, then prints the bot code's share of
# lines run (bots_coverage.py). The tool in tools/headless/bin is never touched, so other bot runs meanwhile run unmarked code.
# The whole run is long (26 min on 28 Nov): measure a few families with ONLY, the same before and after a batch of new tests.
#   bash tools/headless/bots_coverage.sh <out folder> [part of the test names, as make bots-test ONLY=]
# The names part must have no spaces (coverlet splits the tool's arguments at spaces): "every-tower-takes-his-pick", not "aim every-tower...".
# --include-test-assembly: coverlet leaves out the program it starts unless told, and the plan bot lives in that program.
root="$(cd "$(dirname "$0")/../.." && pwd)"
dotnet="${DOTNET:-/Users/yassineboujida/.dotnet/dotnet}"
coverlet="${COVERLET:-/Users/yassineboujida/.dotnet/tools/coverlet}"
out="${1:?out folder}"
only="${2:-}"
export DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$dotnet")}"
mkdir -p "$out/bin"
stamp="$(date +%Y%m%d-%H%M%S)"
echo "$(date +%H:%M:%S) copying the built tool into $out/bin"
# BOTS_BIN: another built tool (for example a private copy of HEAD from bots_break.sh, tmp/bots-break/<name>/tools/headless/bin/Release/net8.0),
# when the shared folder holds other sessions' half done rules.
rsync -a --delete "${BOTS_BIN:-$root/tools/headless/bin/Release/net8.0}/" "$out/bin/" || exit 1
dll="$out/bin/Hollowtide.Headless.dll"
args="$dll bot-tests"
[ -n "$only" ] && args="$args --only $only"
echo "$(date +%H:%M:%S) bot tests with coverage${only:+, only $only}, into $out/bots-$stamp.cobertura.xml"
"$root/unity/tools/with-lock.sh" --no-grant bash "$root/tools/while_game_closed.sh" "$coverlet" "$dll" \
  --target "$dotnet" --targetargs "$args" \
  --include-test-assembly --include "[Hollowtide.Headless]*" --include "[Hollowtide.Game]Hollowtide.Game.Bot*" --include "[Hollowtide.Game]Hollowtide.Game.Personality*" \
  --format cobertura --output "$out/bots-$stamp.cobertura.xml" > "$out/bots-$stamp.txt" 2>&1
echo "$(date +%H:%M:%S) tests: $(grep -c '^ok ' "$out/bots-$stamp.txt") ok, $(grep -c '^FAIL ' "$out/bots-$stamp.txt") failed, $(grep -c '^off ' "$out/bots-$stamp.txt") off"
grep -E '^FAIL ' "$out/bots-$stamp.txt"
python3 -I "$root/tools/headless/bots_coverage.py" "$out/bots-$stamp.cobertura.xml"
