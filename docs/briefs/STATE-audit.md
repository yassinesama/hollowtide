# shift-audit: state for a fresh session (written 23 Nov 22:45, before a compact; his game updated 22:42)

shift-audit owns the engine's shape and its checks (docs/tools/architecture), CLAUDE.md, every Unity build, proof run and swap into his game, and the pushes when asked. Board project: hollowtide. Read CLAUDE.md first; this file says only what is live tonight.

## His game

- 24 Nov 00:07: build with rules 80a82666, content b9e29fbe, all green (usual scenes plus filmclick filmshape film enemyselect uiscreens). New film shape since f179fa3f: only the round 72 films (and later) play; rounds 50 and 60 are refused with a plain line. Holds the cards read from the picture (1248ff4a), unreadable films greyed out (33ac6001), abbey nights 5 and 6 (provisional) and the escorts. The sim-sync hold below is over. Stamped: replay-click, concept-learner, learner-bot.

- 23 Nov 23:24: build with rules 05e5643e, content 37d9c4dd (screens' 05e5643e: in a film, one rule hides every card action button, cards stand on the play bar). All green, filmclick 7 of 7, replay-click stamped. HELD: sim-sync to f179fa3f (film shape change) for screens' bridge repoint, until design says new films exist. The 22:42 notes below are the build before.

- In his game (unity/build/mac-mono): build 23 Nov 22:42, rules 72698093, content 37d9c4dd. It holds rules 114 (the stuck hero), screens' replay clicking (4868b4c7), the replay end fix (6877d417), film cards from the film's own content (3f0f8fdd) and world's 6d8cba72. Every scene was green. The previous good app (22:00, rules 926ee6c7) is in unity/build/last-good.
- world's filmclick ran on that app at 22:43: 6 of 6 ok, pictures in unity/Logs/filmclick, lines sent to world.
- The concept learner, the bots and the fight session were told at 22:43 that his build had its turn; they run again.
- Cards that carry the build stamp: replay-click, hero-stuck, hall-white-ball, archers-cliff, blue-archer-shots, hero-target, two-archers, baby-runner, night-repair, necro-meteor, grey-floor, learner-bot, concept-learner. Command: board hollowtide task <card> '{"build": "<date time> (rules <c>, content <c>)"}' --by shift-audit

## Standing orders

- Design (23 Nov, he handed the night loop over): keep his game current without asking him. Swap each green side build into mac-mono when his game is closed, send design the stamp and what it holds, stamp the cards, and tell design whenever a push is refused.
- Standing grant (unity/.build-grant-standing, from him 19 Nov): builds and tests also while he plays, side folder only, never swap while his game is open, muted, no focus, no launch for him.
- Usual scenes for a swap build: arrowcliff bluearrow twoarchers meteor sinking buildcap (sinking always runs). Smoke runs by itself in pass_side; never name "smoke" as a scene, the parade has no such scene and the build is marked red (23 Nov 23:16). The script that builds and swaps in ONE lock turn is a scratchpad helper: bash <scratchpad>/build-then-swap.sh <scenes>; if it is gone, run: bash unity/tools/with-lock.sh bash -c 'bash unity/tools/pass_side.sh HEAD <scenes> && bash unity/tools/swap_side.sh'. Never swap outside a lock turn (a queued build can rebuild the side folder mid copy).
- Film shape (design, 23 Nov 23:20): a rules commit that changes RenderSnapshot changes the film shape hash, and Film.cs refuses every older film. Before a swap, check the sim stamp; if it carries such a commit, swap only once new films exist in that shape, or build on the rules commit before it (scratchpad build-then-swap-at.sh <sim commit> <scenes>). Name such a commit in the swap message. f179fa3f is one.
- When his game is open: no build (pass_side refuses) and no swap; wait for it to close (a watcher: until no Hollowtide app runs, sleep 30, then build and swap).
- A running script is never edited in place: write a new file and mv it over (bash reads a running script by byte offset).
- Commit messages are plain: no Co-Authored-By, no Claude-Session, no Generated with (CLAUDE.md, and the commit-msg hook now refuses them, 8e17aeef).

## Checks added on 23 Nov (all committed)

- make thing: own shown name and plural, the first_seen advice line in today's name, "like" look rows read as LookTable does (no own size), a like kind's copied clips or effects refused, abilities named in the texts (things.schema.json "abilities"), a monster that shoots over walls names its "projectile" (fed0e870). thing-import writes {"like": parent} and an icon .meta with a fresh guid.
- Counts: B1m monster names in the bot's decision code (ceiling 7), B1n monster colours typed in pages (0). The commit gate now also measures the lizard counts T2, T3, T4 (40c910d8).
- Commit gate: a rename leaving the old name in a content text is refused; a commit that moves the world facts carries the golden file (it travels with any area); a ceiling never goes up; the bots' fault tests run on tools/headless commits and wait at most a minute for the lock (LOCK_MAX_WAIT); AI attribution lines are refused.
- Push: the things and the data model are read from the last commit; his balance rules (tools/concept-learner/balance-rules.json) are played on every push that changes content, sim or the list, from a git archive of the pushed commit (code and content, PROOF_SRC and PROOF_COMMIT); report only, except a rule marked "gate": true that is OUT refuses the push; a step that cannot run prints BALANCE RULES DID NOT RUN. make balance-rules [BRAIN=yes] runs them on demand.
- Build lock: rules test targets (make sim-test, sim-check, sim-fast, sim-on-live-content) hold the lock; the lock is re-entrant for its holder's own command (HT_LOCK_HOLDER, da5120e1) and lock_order_check.sh case 6 plays it. make sim-on-live-content tests the live content against the last commit's rules code (docs/tools/architecture/live_content_test.sh) and waits for quiet inside its turn.
- Side build: the guard skips folders ending in ~; the app carries Contents/built-from.txt and the swap label reads it; parade.sh follows only the game copy it opened.

## Open, owed or watched

- Parked by him (23 Nov, docs/DESIGN.md): the archer's crossbow under the ground. The sinking scene reports it, never fails on it. World's work is in tmp/crossbow-baked-lift.patch.
- Gaps sent to owners from the monster audit: the bot's archer logic types kind names (bots, B1m ceiling 7 must fall); the tutorial prose has only the rename check.
- When a balance rule is settled by design, the concept learner marks it "gate": true; nothing to change in the push.
- The concept learner's header now names the commit (0f740afe); the push passes PROOF_COMMIT.
- The lock folder unity/.build-lock collects time-<pid>.txt files of light runs while a turn stays open; they go when the turn ends. Harmless, noticed 22:33.
