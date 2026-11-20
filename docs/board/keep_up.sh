#!/bin/bash
# Keeps the review board up on http://127.0.0.1:8796/ (run every minute by the Dagu job hollowtide-board).
# If it answers, nothing happens; if not, it starts it and checks it answers.
here="$(cd "$(dirname "$0")" && pwd)"
url="http://127.0.0.1:8796/api/state"
log="$HOME/Library/Logs/hollowtide-board.log"
if curl -sf -o /dev/null --max-time 3 "$url"; then
  echo "$(date '+%H:%M:%S') board answers, nothing to do"
  exit 0
fi
echo "$(date '+%H:%M:%S') board not answering, starting it"
nohup python3 "$here/board.py" serve >> "$log" 2>&1 &
for _ in 1 2 3 4 5 6 7 8 9 10; do
  sleep 1
  if curl -sf -o /dev/null --max-time 2 "$url"; then
    echo "$(date '+%H:%M:%S') board up on http://127.0.0.1:8796/"
    exit 0
  fi
done
echo "$(date '+%H:%M:%S') board did not answer after 10 s, see $log"
exit 1
