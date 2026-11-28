#!/bin/bash
# The laptop check red then green (FTT-446): the built web folder as the laptop page (web_deploy --no-upload), served here, then
# played in desktop Chrome on a map that exists (expect passed, with memory and frame time) and on one that does not (expect FAILED:
# the game never starts). Run it under the build lock: bash unity/tools/with-lock.sh --no-grant --light bash game/tools/web_laptop_proof.sh
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
python3 -I "$ROOT/game/tools/web_deploy.py" --no-upload || exit 1
port=8771
python3 -m http.server "$port" --bind 127.0.0.1 --directory "$ROOT/unity/build/web" > /dev/null 2>&1 &
server=$!
trap 'kill $server 2>/dev/null' EXIT
sleep 2
check() { python3 -I "$ROOT/game/tools/phone_memory_check.py" --laptop "http://127.0.0.1:$port/index.html" "$ROOT/tmp/web-laptop-$1" "$1"; }
echo "== a map that exists (expect passed):"
check "${LAPTOP_MAP:-abbey}"; green=$?
echo "== a map that does not exist (expect FAILED, the game never starts):"
check no-such-map; red=$?
echo "proof: good map exit $green, missing map exit $red"
[ "$green" = 0 ] && [ "$red" != 0 ]
