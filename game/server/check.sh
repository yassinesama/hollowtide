#!/bin/bash
# Checks the live server (make server-check): a longer copy replaces a shorter one, a shorter one is ignored, a name sticks, the
# board keeps one line per device. Uses ids starting "check-" and removes them at the end.
set -e
U=${SERVER:-https://feed-the-towers.marmita.workers.dev}
DIR=$(dirname "$0")
q() { npx --yes wrangler d1 execute feed-the-towers --remote --json --config "$DIR/wrangler.toml" --command "$1" 2>/dev/null | python3 -c 'import json,sys; print(json.load(sys.stdin)[0]["results"])'; }
two=$'#map x\n{"seed":1,"map":"abbey.json"}\n{"tick":1,"cmd":"A"}\n'
three="$two"$'{"tick":2,"cmd":"B"}\n'
curl -s -X POST -H 'Content-Type: text/plain' --data-binary "$three" "$U/replay?device=check-d&game=check-g&build=check&why=minute"; echo
curl -s -X POST -H 'Content-Type: text/plain' --data-binary "$two" "$U/replay?device=check-d&game=check-g&build=check&why=close&name=Tester"; echo
q "SELECT lines, name, why, map FROM games WHERE device='check-d'"
echo "expected: lines 4 (the longer copy kept), name Tester, why minute, map abbey.json"
curl -s -X POST -H 'Content-Type: text/plain' --data '{"runId":"check-r1","device":"check-d","name":"A","map":"check","nights":2,"seconds":10}' "$U/runs"; echo
curl -s -X POST -H 'Content-Type: text/plain' --data '{"runId":"check-r2","device":"check-d","name":"B","map":"check","nights":3,"seconds":5}' "$U/runs"; echo
curl -s -X POST -H 'Content-Type: text/plain' --data '{"runId":"check-r3","device":"check-e","name":"C","map":"check","nights":1,"seconds":50}' "$U/runs"; echo
curl -s "$U/top?map=check"; echo
echo "expected: B (3 nights) then C, one line per device"
q "DELETE FROM games WHERE device LIKE 'check-%'" >/dev/null
q "DELETE FROM runs WHERE device LIKE 'check-%'" >/dev/null
echo "check rows removed"
