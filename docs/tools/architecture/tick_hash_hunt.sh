#!/usr/bin/env bash
# Where does the browser part from headless .NET on a command record? (24 Nov, the web replay proof.) Runs both over one window of
# ticks and names the first tick and the parts that differ (tick_hash_compare.py).
# Usage: tick_hash_hunt.sh <record id> <from tick> <to tick> [page url]   (the page served from unity/build/web, default port 8769)
#   HUNT_SIDE=headless or browser runs one side only (the other's file must exist from an earlier run).
# Headless: core's make replay FILE="<log.txt> --tickhash <from>-<to>" (e0ceb6f1): one line per tick in the window, parts at its
# ends and every 100th tick. The working tree's sim/ must be the record's rules (checked).
# Browser: web_record_check.py with &tickhash=<from>-<to> (world's 58f952e9), its console saved.
# Files: tmp/tickhash/<record id>-<from>-<to>.headless.txt and .browser.txt
set -uo pipefail
R="$(cd "$(dirname "$0")/../../.." && pwd)"
id="$1"; from="$2"; to="$3"; url="${4:-http://127.0.0.1:8769/index.html}"
REC="$HOME/Library/Application Support/hollowtide/Hollowtide/records"
row="$(python3 -I -c "import json,sys; r=[x for x in json.load(open(sys.argv[1])) if x['id']==sys.argv[2]]; print(r[0].get('file') or r[0]['id'], r[0]['sim'], r[0]['end_tick'], r[0]['hash']) if r else sys.exit(1)" "$REC/index.json" "$id")" || { echo "hunt: no record $id"; exit 1; }
read -r file sim end hash <<< "$row"
out="$R/tmp/tickhash"; mkdir -p "$out"
base="$out/$id-$from-$to"
if [ "${HUNT_SIDE:-both}" != browser ]; then
  if [ -n "$(git -C "$R" diff --name-only "$sim" HEAD -- sim)" ]; then echo "hunt: note, sim/ moved since the record's $sim (core: rules 115 keeps these records' hashes)"; fi
  echo "$(date +%H:%M:%S) headless: ticks $from to $to (core's make replay --tickhash, e0ceb6f1)"
  make -C "$R" --no-print-directory replay FILE="'$REC/$file/log.txt' --tickhash $from-$to" > "$base.headless.txt" 2>&1
  echo "$(date +%H:%M:%S) headless: $(grep -c '^tick ' "$base.headless.txt") tick lines"
fi
if [ "${HUNT_SIDE:-both}" != headless ]; then
  echo "$(date +%H:%M:%S) browser: ticks $from to $to"
  python3 -I "$R/docs/tools/architecture/web_record_check.py" "$url" "$id" "$end" "$hash" \
    --query "parade=record&replaypick={id}&mute=1&tickhash=$from-$to" --save "$base.browser.txt" | grep -vE "^[0-9:]+ tick [0-9]+"
fi
python3 -I "$R/docs/tools/architecture/tick_hash_compare.py" "$base.browser.txt" "$base.headless.txt"
