#!/bin/bash
# The heavy half of the push check (23 Nov, design: a push waited 3 hours for an empty Mac while the learners and the bots held the
# build lock back to back). The pre-push hook runs this under unity/tools/with-lock.sh, so a push takes a ticket and gets its turn
# in arrival order like every other heavy run, instead of needing a moment when nothing runs at all.
# Inside the lock: wait for the quiet gate (only what runs outside the lock can still be going: his game, a rules test run, a stray
# dotnet) up to PUSH_QUIET_WAIT seconds, then the whole health check, then the guided games when the push needs them.
# Usage: push_heavy.sh <guided_needed 0|1> [<rules_needed 0|1>]
root=$(git rev-parse --show-toplevel)
guided_needed="${1:-0}"
rules_needed="${2:-0}"
wait_max="${PUSH_QUIET_WAIT:-600}"
# ALLOW_BESIDE_GAME=1, passed on purpose (19 Nov, Yassine: tests may run while he plays): the check runs even with his game open.
if [ -z "${ALLOW_BESIDE_GAME:-}" ] && [ -x "$root/tools/quiet.sh" ]; then
  waited=0
  until q=$(bash "$root/tools/quiet.sh" 2>&1); do
    if [ "$waited" -ge "$wait_max" ]; then
      echo "Push held: still not quiet after ${wait_max}s holding the build lock:" >&2
      echo "$q" >&2
      exit 1
    fi
    [ $((waited % 60)) -eq 0 ] && echo "$(date +%H:%M:%S) push: holding the lock, waiting for quiet: $(echo "$q" | sed -n 2p)" >&2
    sleep 10
    waited=$((waited + 10))
  done
fi
if ! out=$(caffeinate -i python3 -I "$root/docs/tools/architecture/health.py" --full 2>&1); then
  echo "Refused by the health check:" >&2
  echo "$out" >&2
  exit 1
fi
echo "$out"
# The guided games (20 Nov, his rule: a tutorial step that cannot pass is a bug that must not ship). Already inside the lock, so
# make is called directly (a second with-lock here would wait for itself). Off while guided-off.txt exists (FTT-506), with its reason.
off="$root/docs/tools/architecture/guided-off.txt"
if [ "$guided_needed" = 1 ] && [ -f "$off" ]; then echo "guided games off: $(head -1 "$off")"; guided_needed=0; fi
if [ "$guided_needed" = 1 ] && [ -z "${HOLLOWTIDE_GUIDED_OVERRIDE:-}" ]; then
  if ! g=$(make -C "$root" --no-print-directory ui-newcomer-guided 2>&1); then
    # 21 Nov: when the bot never ran, its own lines say why; never an empty reason.
    why=$(echo "$g" | grep -E '^guided:' | tail -1); [ -z "$why" ] && why=$(echo "$g" | grep -vE '^\s*[0-9]+ ' | tail -3 | tr '\n' ' ')
    echo "Refused by the guided games: $why" >&2
    exit 1
  fi
  echo "$g" | grep -E '^guided:' | tail -1
fi
# His balance rules (23 Nov, design: "quick ones on content changes, brain ones on demand"): the bench rules of
# tools/concept-learner/balance-rules.json, played by the concept learner on the PUSHED commit's content (a copy, --content) when the
# push changes the content, the rules or the list. A rule marked "gate": true (settled by design) that is OUT refuses the push (the
# command exits 1 and its last line counts the settled rules out); the other rules only report. The brain rules stay on demand:
# make balance-rules BRAIN=yes. Inside the lock, so called directly.
if [ "$rules_needed" = 1 ] && [ -f "$root/tools/concept-learner/chunk.sh" ]; then
  # 23 Nov (design): the CODE too is the pushed commit's, not the working folder (another session's unsaved rename had made the bench
  # rules read OUT): the commit's sim, tools/headless, tools/concept-learner and content are archived into a temp folder and built there
  # (the concept learner's PROOF_SRC, 55c14ee8), and the rules play that content.
  sha=$(awk '$2 !~ /^0+$/ {s=$2} END {print s}' "$root/unity/Logs/.push-refs" 2>/dev/null); [ -z "$sha" ] && sha=HEAD
  pushed=$(mktemp -d "${TMPDIR:-/tmp}/ht-push-rules-XXXXXX")
  if git -C "$root" archive "$sha" sim tools/headless tools/concept-learner content | tar -x -C "$pushed"; then
    r=$(PROOF_SRC="$pushed" PROOF_COMMIT="${sha:0:8}" bash "$root/tools/concept-learner/chunk.sh" rules --content "$pushed/content" 2>&1); rc=$?
  else
    r="could not take the pushed commit's files (git archive $sha)"; rc=1
  fi
  find "$pushed" -delete 2>/dev/null
  echo "$r" | grep -E '^Balance rules|^ *(in range|OUT) *[|]|out of range'
  if [ "$rc" -ne 0 ]; then
    if echo "$r" | grep -q 'settled rules (gate)'; then
      echo "Refused by his settled balance rules: $(echo "$r" | grep 'settled rules (gate)' | tail -1)" >&2
      exit 1
    fi
    # A step that could not run says so in its own line, loudly, on both outputs; the push goes on (no settled rule could be checked).
    # 26 Nov (FTT-089): an unhandled exception is named first. On 69e5640b the program died on 'limits.json: "rockTopMetres" is
    # missing' (rules 122 landed before its content row) and only "Abort trap: 6" was shown, which says nothing.
    why=$(echo "$r" | grep -E 'Unhandled exception' | head -1)
    [ -z "$why" ] && why=$(echo "$r" | grep -iE 'error|failed|could not' | tail -2 | tr '\n' ' ')
    echo "BALANCE RULES DID NOT RUN on ${sha:0:8}: ${why:-$(echo "$r" | tail -1)}"
    echo "BALANCE RULES DID NOT RUN on ${sha:0:8}: ${why:-$(echo "$r" | tail -1)}" >&2
  fi
fi
exit 0
