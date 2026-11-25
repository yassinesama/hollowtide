# Lead state (25 Nov 2026, 20:40)

The queue is on: `board hollowtide next` says what is ready and why the rest waits. Refined and running: FTT-076 upgrades (map), FTT-058 towers-rock (fight, real rock height per tile, rules own it, world draws from it after), FTT-090 art-retire (art), FTT-088 kanban-view (board-builder). Waiting: FTT-066 target-balance (map after the ladders: waves 5 to 8 until the well built base is about 0.85, wood-only failing from 5 accepted, nights 1 to 4 and 9 unchanged, no limits.json), FTT-089 playable-build (shift-audit, needs 076, 066, 058), then FTT-080 fable-review (claude-fable-5-2, own named session) and FTT-086 knowledge-pages.

His orders still open:
- When the build is swapped into his game: launch the game for him (he asked: "run the game once build ready"), then clear or compact every session at its job boundary, and go on with the queue.
- The build includes: plank icons redrawn (make icons now refreshes content first), make sim-test waits while his game is open, sim-sync at newest rules, the balance rules crash in the push gate (concept-learner chunk.sh line 29, Abort trap 6), after it the commit-msg hook that requires an FTT key.
- Every commit message starts with its card key (CLAUDE.md, 442263b9).
- Never clear or compact a session mid work; compact_sessions.py refuses busy sessions and sessions holding a card.
- After the rock rule: world draws rocks from the rules' heights (fight writes what to change); core's three tier fields (speed, hopperMax, outputCap), then the next build (BRIEF-next-build.md, core's A1 answers at the end of section A).
- Waiting on him: armour 3 vs 4/5 (3 in, my pick), depot name, scarce-ammo (play check in this build).
- Codex had no usage at the push; numbers-in-rows closed on my own review at his word.
- Pushed: origin/main 69e5640b. Push only when he says.
