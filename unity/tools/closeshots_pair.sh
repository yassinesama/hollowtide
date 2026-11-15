#!/usr/bin/env bash
# Two closeshots runs of the same save under one lock (14 Nov): the build as it is, then with one switch (default crowdvat=0, the old
# crowd batches), pictures in unity/Logs/closeshots and unity/Logs/closeshots-<switch name>, to compare a look before and after.
# Usage: unity/tools/with-lock.sh bash unity/tools/closeshots_pair.sh <save .txt copy> [switch]
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SAVE="$1"; SWITCH="${2:-crowdvat=0}"
export PARADE_APP="${PARADE_APP:-$ROOT/unity/build/mac-mono/Hollowtide.app}" PARADE_SAVE="$SAVE"
PARADE_SHOTDIR="$ROOT/unity/Logs/closeshots" bash "$ROOT/unity/tools/parade.sh" closeshots || exit 1
PARADE_SHOTDIR="$ROOT/unity/Logs/closeshots-${SWITCH%%=*}" PARADE_SWITCH="$SWITCH" bash "$ROOT/unity/tools/parade.sh" closeshots
