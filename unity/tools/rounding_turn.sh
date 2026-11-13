#!/usr/bin/env bash
# One turn of the rounding-helpers loop (13 Nov, Yassine: does the Mono build compute like .NET with sim's F32 helpers?): the first
# 600 ticks of yassine valley 1 on the Mono player (build/mac-mono) and on the IL2CPP app (build/mac, identical to .NET), each
# stopped at tick 601, then the first tick, body and value where the two mover dumps part.
# Usage: unity/tools/with-lock.sh bash unity/tools/rounding_turn.sh   (after make mac-mono on the sim to test)
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
D="$HOME/Library/Application Support/hollowtide/Hollowtide/replays"
start=$SECONDS
BOTRUN_APP="$ROOT/unity/build/mac/Hollowtide.app" BOTRUN_STOPAT=601 bash "$ROOT/unity/tools/botrun.sh" yassine 1 maps/valley turn-il2cpp-valley-1 >/dev/null
BOTRUN_APP="$ROOT/unity/build/mac-mono/Hollowtide.app" BOTRUN_STOPAT=601 bash "$ROOT/unity/tools/botrun.sh" yassine 1 maps/valley turn-mono-valley-1 >/dev/null
echo "sim $(cat "$ROOT/unity/Assets/Hollowtide/Bridge/Sim/SYNCED_FROM"): $(python3 -I "$ROOT/unity/tools/first_diff.py" "$D/turn-mono-valley-1/movers-600.txt" "$D/turn-il2cpp-valley-1/movers-600.txt") [runs $((SECONDS - start)) s]"
