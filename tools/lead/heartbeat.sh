#!/bin/bash
# The lead's fallback heartbeat: wait, then run the automatic compact check so its result wakes the lead.
sleep "${1:-1500}"
python3 /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/tools/lead/auto_compact.py
