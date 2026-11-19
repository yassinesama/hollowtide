#!/bin/bash
# Keep the Hollowtide pages server up on http://127.0.0.1:8795/ (wave designer, /cast, /ideas, /maps).
# Run every minute by the Dagu job hollowtide-pages (~/workspace/personal/andon/dags/hollowtide-pages.yaml), so the
# pages come back by themselves after a restart (the Mac froze and was reset on 19 Nov 2026 and they stayed down).
# If the server answers, it says so and stops. If not, it starts serve.py in its own session (so it outlives this
# run), waits up to 30 s for it to answer, and fails with the reason if it never does.
# The server's own output goes to ~/Library/Logs/hollowtide-pages.log.
set -eo pipefail
ROOT=/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide
PORT=8795
URL="http://127.0.0.1:$PORT/api/map-designs"   # the cheapest page: no big page is rebuilt to answer it
LOG="$HOME/Library/Logs/hollowtide-pages.log"
PY=/Users/yassineboujida/.pyenv/versions/3.11.14/bin/python3   # the Python make waves uses (pyenv); Dagu's PATH has no pyenv and the Mac's own 3.9 is older
say() { echo "$(date '+%H:%M:%S') $*"; }

if curl -s -o /dev/null --max-time 10 "$URL"; then
  say "pages server answers on port $PORT, nothing to do"
  exit 0
fi
say "pages server not answering on port $PORT, starting it"
"$PY" -c '
import subprocess, sys
subprocess.Popen([sys.executable,"docs/tools/wavedesign/serve.py", sys.argv[1]], cwd=sys.argv[2],
                 stdin=subprocess.DEVNULL, stdout=open(sys.argv[3], "a"), stderr=subprocess.STDOUT, start_new_session=True)
' "$PORT" "$ROOT" "$LOG"
for i in $(seq 1 30); do
  sleep 1
  if curl -s -o /dev/null --max-time 5 "$URL"; then
    say "pages server up after ${i} s: http://127.0.0.1:$PORT/maps"
    exit 0
  fi
done
say "pages server did not answer within 30 s; last lines of $LOG:"
tail -5 "$LOG"
exit 1
