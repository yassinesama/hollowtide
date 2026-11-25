# Handoff to Codex, 24 Nov 2026 evening

You take over from the Claude sessions (their limits run out). You do all the work yourself, one job at a time. Game Off deadline: 1 Dec 2026. "Feed the Towers" is the game; "Hollowtide" is its code name. Repo: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide (branch main, one checkout).

## 0. Read first, in this order

1. CLAUDE.md at the repo root (the rules of the repo; they bind you too)
2. docs/bot-method.md (how the bot works, what was tried and refused)
3. tools/concept-learner/STATE.md (training: the newest sections on top; everything under "RUNNING" is over)
4. docs/briefs/STATE-fight.md, STATE-core.md, STATE-audit.md, STATE-bots.md, STATE-belts.md, STATE-hero.md (each session's last state; if one is missing or old, trust git log and the code)
5. docs/DESIGN.md, the lines dated 2026-11-24 (his words; grep "2026-11-24")
6. tools/concept-learner/ITERATIVE.md (how the old brain was trained) and tools/concept-learner/reward-draft-2026-11-24.json

Before anything: `git status` and `git log -30`. Unfinished edits of another session may lie in the tree (for example sim-tests/Game/WallHoleTests.cs from core). Read them, finish or set them aside, never delete on a guess.

## 1. How he wants the work (he is the owner, Yassine)

- Plain beginner words, short answers, the result first. No em dash, no en dash, no double hyphen in prose. Full absolute paths alone on a line. No time estimates. Answer in chat; make a page only when asked.
- His decisions go into docs/DESIGN.md as one dated line with his own words in quotes; what you decided in his place ends with "decided for him, to review". Append with printf, commit by explicit path.
- Commits: `git commit -m "..." -- <paths>`, plain messages, NO AI attribution of any kind. A new file needs `git add -- <path>` first. A commit hook checks: a rules change (sim/) needs a test in the same commit; one owner per commit.
- The designated pusher was shift-game-design; you push now, never force. Pushes run heavy checks and a reviewer; do not hold the Mac while he waits for something else.
- Never launch the game for him unless he asks. Unity and heavy runs go only through unity/tools/with-lock.sh or the make targets. His own game folder (unity/build/mac-mono) is only changed by unity/tools/swap_side.sh. Never two Unity runs at once.
- Never delete with rm -rf (blocked): use find -delete or move to /Users/yassineboujida/.Trash.
- He reads his board at http://127.0.0.1:8796/ (command `board hollowtide ...`). Only his Verified closes a card.
- One source of truth: no number that a content row holds is ever typed in code, and no monster or tower name in code.
- The game never routes a belt by itself for the bot; the bot lays straight belts it planned whole.
- Verify every claim by hand before you report it, and say plainly when you were wrong.

## 2. Where things stand

Training is STOPPED by his order. Nothing trains. The scripts are unfrozen: the body is being improved. He reviews the games on his phone: https://hollowtide-4n8.pages.dev (replays are the recorded commands, not films; free camera; never make films or videos for him).

| Brain | What it is | Held (8 test games, 12 nights) |
|---|---|---|
| Iterative 12 (91 rounds) | tools/concept-learner/guard/brain-night8-passed.json; the old brain, trained bit by bit | nights 1 to 8 in 48 of 48 full games, 47 of 48 towers alone (newest scripts of that day); night 9: 0 |
| Blank none, 10 rounds | no hidden layer, two tries | 86 and 121 of 192 nights |
| Blank 12, 10 rounds | one layer of 12 | 109 |
| Blank 24-12, 10 rounds | layers 24 then 12 | 114 |
| Blank 12 fewer inputs, 10 rounds | 12, masks-reduced.json | 107 |

Two tries of ONE shape differ by 35 nights, more than the shapes differ (28). So nothing can be said about architecture yet; my "a hidden layer is worth two nights" was withdrawn. Never rank shapes with fewer than 4 tries each; show the spread.

Every brain of every round is kept in tools/concept-learner/out/brains/ (git does not track out/). Curves: tools/concept-learner/proofs/shape-n12-*.json. Data file for a page: proofs/shapes-all-nights.json. Index: proofs/brains.csv.

## 3. What he ordered today and is still open

| Job | State | Where |
|---|---|---|
| Walls mended or put back at night: NOT allowed ("go for 2, walls by day only") | core was asked; check git log for the rules level and the limits.json row | docs/DESIGN.md |
| Monsters hit only walls that block their own way; exploders go to the next ("Once the wall is broke enough for giant to pass, monster shouldn't focus at all on walls that don't block them and go to the next") | core was asked; started (WallHoleTests.cs) | STATE-core.md |
| Walls that do not close the whole lane ("a wall was put but didn't close the whole lane so it is useless and that should be punished until it tries to fix the wall. Or we fix it in script") | fight was asked: find the causes in the five games, fix in the script, then a penalty as a safety net | STATE-fight.md |
| Towers lost to archers; arrow towers (range 20, 2x on archers) are not used against them (archer range 12.5); a destroyed tower must cost points | fight was asked: trace, then one fix per cause | STATE-fight.md |
| Table of nights held with the three repair versions (only version 2 is wanted now) | fight was asked | STATE-fight.md |
| Sectors: "use that for the brain to know where it is coming from ... create a supplied arrow tower in that area" | design only: sectors are the monster roads cut by the wall lines; the brain reads the WORST and second worst sector (same names on any map); a choice adds one fed arrow tower there; after the two rules | section 5 |
| Facts for the brain, read from the game's own answers | rebuild:/repair: ready, far, lacks landed (e800af45, closed by masks); fight was asked for wall:open, walls:useless, towers:at-risk, archers:covered, night:let-in:damage, tower prices, sectors | STATE-fight.md |
| Reward draft (six terms) | written, NOT in use; waits for fight's facts and his yes | section 4 |
| Codex review of the numbers and an HTML page of all brains | not started: he asked "let's review thoroughly with codex too what these number means and produce an html visual of those results for all brains". Feed: proofs/shapes-all-nights.json. Read /Users/yassineboujida/.claude/skills/visual-review-page/SKILL.md | section 6 |

Waiting for him (ask in chat only when blocked): does fire count once or per thing burnt (pick: per thing); do one blow effects (ox charge 960, exploder 150, 400 on walls) count in full once (pick: yes); do hound, kite and archers count like the rest (pick: yes); his bar "fire untouched and nothing came through" instead of "no piece lost" (pick: yes); wave and weather questions in the board.

Older open questions he has not answered: board cards towers-rock and giant-back, hero strength flag, two balance rules slightly out of range (wood left at nightfall 1, balanced player fire level 2 1.5 s early).

## 4. The reward he asked for (a draft, nothing changed in reward.json yet)

His words (24 Nov): no charge for lost wall pieces (the material it loses is the signal). Charge for each monster let in, stronger costs more, proportional to all the damage it can do (attack damage a second plus explosion, stomp, charge, fire, throw, each from its row). Two exposure terms: an absolute one (points every few seconds while a monster can walk to the fire) and one for a wall that does not close the lane (until it is fixed). Promote walls: more life of walls on the monsters' way is better. Let it juggle attack against wall life (seconds the walls hold against seconds the towers need to kill). A tower destroyed costs points. Punish letting more damage pass.

Measured on 3,760 nights of 480 games (tools/concept-learner/proofs/walls-report-2026-11-24.txt, made by walls.py):

- Pieces lost: none or 1 to 3 = nights lost 1 to 2 percent; 4 to 9 = 22 percent; 10 or more = 54 percent.
- Monsters let in: none = 0 percent, 1 to 9 = 2, 10 to 49 = 36, 50 or more = 54. Seconds a way stood open: never = 1, up to 30 s = 74, longer = 47. Price and count of pieces add nothing once those are in. Nothing predicts the NEXT night once the night number is in.
- Towers lost to archers: none = 4 percent of nights lost, 1 or 2 = 15, 3 or more = 23.
- Today's term (60 a piece, first 3 a night) charges the harmless part and is blind beyond.

The draft (reward-draft-2026-11-24.json, reward_draft.py): let in 0.6 a unit of damage a second, at most 220 a night; exposed 5 points every 5 seconds, at most 100; useless wall 2 points every 5 seconds, at most 60; wall life on the way earns up to 40; hold margin earns up to 60; tower destroyed at most 150 (scale open). The 0.6 and the last four are NOT measured with the facts: rerun tools/concept-learner/run/wall-rows.sh (git tracked copy of the runner) on a commit that holds fight's facts, then walls.py and reward_draft.py, and show him the weights before they go in.

Also from the old drop (2,658 to 2,138): the only terms that rose were building-price and defence-before-economy (about +160 to +180 a game for building less and later). His next reward should not pay them when tonight's defence is not covered. Show it to him with the rest.

A reward change = edit tools/concept-learner/reward.json, raise its version line, run the learner's own tests (make concept-learner-chunk ARGS="learn-test"), in one commit with its reason. The code stops if the file lacks a number it reads.

## 5. Training plan once the body is done

Order, do not skip:

1. **Body done**: the jobs of section 3 landed, each guarded. Guard rule: Iterative 12 (guard/brain-night8-passed.json) and Blank 12 (10 rounds, try 1) play 48 seeds (1,3,4,8,9,14,15,17 and 101 to 140), both settings, newest landed base; nights held not lower; one change per commit; the numbers in the commit message. The rules level changed, so the old replays (records) stay valid only for the web build of their rules.
2. **Freeze**: choose a commit. Build it in a copy and run the learn test BEFORE anything: `COMMIT=<id> bash pinned.sh check1 learn-test` in tools/concept-learner (15 passes, 0 FAILS), then delete out/proof-src/check1. Write the full id into out/shapes-n12-pin. DELETE old frozen masks (`find out -name "masks-frozen-*" -delete`) and MOVE the old curves proofs/shape-n12-* and out/brains/ aside (keep them), else the new runs resume the old ones. STATE.md section 4 has the exact steps. Everything below plays that one commit.
3. **Open the new facts** (a blank start, so no widening): tools/concept-learner/masks.json and masks-reduced.json; the entries "reserved" with an empty list are closed, put the choices he or you decided on them (rebuild:, repair:, towers:, archers:, wall:, sectors). Check the printed count "N of them open to the search" at the first chunk's start.
4. **Reward** in reward.json (section 4) with his yes, learn-test green.
5. **Stage**: stage 5 is stage 4 plus the catapult (stages.json); use it from the start only if fight's guard is clean, else 4.
6. **How a brain is read** (averaging check done, REJECTED, 24 Nov 21:45, proofs/avg-check-2026-11-24.json): the average of the last 4 centres beat every single round twice, was between twice, and was worse than every round once (24-12: 96 against 104 to 118), so do not average weights. One try's own centre moves 8 to 17 nights from round to round, so the LAST round is not the brain: read a try by its best kept round by nights, confirmed on the 40 fresh seeds (step 11). Against the noise of the search use 6 training seeds instead of 3 for the copies that pass the race (proof.sh train line, --seeds 3). All numbers in the tables predate rules 116 (walls by day only).
7. **Shapes, from blank, all 12 written nights, 4 tries each**: start with 12 and 24,12 (the two candidates), then 48 and 24,24,24 only if the spreads say so. Command, from tools/concept-learner:

```
PIN=$(cat out/shapes-n12-pin) SHAPES="12 24,12" DRAWS=4 FILMS=no nohup bash shapes.sh 12 5 >> out/shapes.log 2>&1 &
```

   (12 = the nights, 5 = the stage; a fresh start because no start file is given; it resumes by itself from the curves if it stops; `touch out/stop-shapes` ends it after the running block; watch out/shapes.log. Do not set DROP=yes. Every block is 10 rounds and one test point on seeds out/wide-seeds. FILMS=no: he wants records only.)
8. **Judge** by nights held first (judge.py), then the mean night it falls, then wall pieces; points are only a tie breaker and are always shown. Table per pass: out/shapes-table-<rounds>.txt, spreads of the tries, "NO RANKING" under 4 tries. Points breakdown by term is in the same file: read it every time (points and nights disagree).
9. **Saturation**: shapes.sh stops a shape at round 40 or later when three points in a row bring no new best on nights or points beyond the noise (saturation.py). Cap 400 rounds.
10. **Fine phase** (fine.sh <nights> <stage> <shape> <draw>; UNTESTED, test it first on a short run: `BLOCK=1 MAX=2 bash fine.sh 12 5 12 0`): from each try's best round by nights, nudges at a quarter of the kept size (measured safe: a throw at a quarter loses 0 nights on average, half 1.6, full 10.4), centre moves 30 percent, a point after each block, rolled back if it loses nights, down to a twelfth after two rollbacks in a row.
11. **Confirm** the best round of each try on 40 fresh seeds (101 to 140, never used to pick; confirm.py, UNTESTED): full game and towers alone. The winner is chosen on those.
12. **Record and show**: the winner's game (record only, seed 1, `--nights 20`) into his records, then the web version (section 7). Names: "Blank <shape>, <rounds> rounds, try <n>: full game".
13. **Review**: run Codex's own review of the numbers (you are Codex: be harsh on luck and overfit; check every number against the files), then the HTML page (section 6).

If the score or the nights fall between two points: do not only report. drop.py plays the brains 0, 25, 50, 75, 100 percent of the way from the good to the bad, random steps from the good one at the full, half and quarter size, the terms that moved, and the seed that lost most day by day. Say step too big, reward pays the wrong thing, luck of the training games, or overfit to the wave variants.

Known truths that cost hours, keep them: test seeds repeat games (use the 8 wide seeds, 40 fresh for a number); a fixed full nudge near a good brain breaks it; a "best copy" of a round is often luck; guards must use the newest base and name it; never put a # comment inside a command of a script; check a run's own command in the machine log before suspecting others; build the pin in a copy and run learn-test first; a record's keys folder must be emptied before each recording (fixed ca23b0e7) and every key checked; the app takes a record only on rules of the same fingerprint.

## 6. The page he asked for (not started)

Input: tools/concept-learner/proofs/shapes-all-nights.json. One static dark HTML file (visual-review-page skill; small words, colour, tooltips, works on a phone), per brain shape: layout, weights, games and rounds, nights held for nights 1 to 12 in both settings with the spread of the tries, the points by term, best round, saturation round, fine phase before and after, the 40 seed result, every drop with its cause, and a link to its replay. State plainly what is measured and what is luck. Save it at docs/shapes-review.html and give him the full path. Only after the runs and your review.

## 7. The web version and his phone

Files: docs/briefs/STATE-audit.md (written by the audit session) has the commands; game/tools/web_deploy.py deploys to https://hollowtide-4n8.pages.dev (he approved publishing). Records (commands) are what plays; they carry rules_tree and content_tree (fingerprint, git tree hash of sim/Core and sim/Game without SimBuild.cs, and of content). A replay is accepted if its fingerprint equals the build's. Steps: web build through the lock (IL2CPP, about 6 minutes), prove each record in Chrome (docs/tools/architecture/web_record_check.py: end tick, end hash, every key) and in WebKit as an iPhone (portrait and landscape, drag and pinch, 0 WebGL errors), then deploy. Never deploy a replay whose hash differs from headless. The exact Mac app: `make play-exact` (proof: `make exact RECORD=<id>`).

The five records online (sim c1ec7d7a / content 71c5b356, rules_tree b8dd4d3d8149, content_tree 366268a3bbde): iterative-12-91-rounds-full-game-abbey-1 (tick 77588, hash 39e43b843649b564), blank-none-10-rounds-try-1-full-game-abbey-1 (46892, 99010d7eb02cf0d3), blank-12-10-rounds-try-1-full-game-abbey-1 (59470, a21deb2d1ebeae1b), blank-24-12-10-rounds-try-1-full-game-abbey-1 (50579, 99877b2de3b39f8a), blank-12-fewer-inputs-10-rounds-try-1-full-game-abbey-1 (52286, f1dc48b0a594f7b8). When the new rules land (walls, targets) new records must be made on them.

Approved but not built: a "same play as" list of rules trees proven by equal hashes (docs/tools/architecture/same-play.json) with an end hash warning on screen; the "10x (6x)" label (bridge number runner.RealTicksPerSecond exists, the screen field does not).

## 8. Useful commands

- Bot tests: `make bots-build`, `make bots-quick`, `make bots-test ONLY=<name>`; heavy bot runs only through their make targets.
- Rules tests: `make sim-test`; safety net `make sim-test ARGS='--filter "Suite=Regression"'`.
- Health: `make health`, `make things`, `make health-why`. Balance rules: `make balance-rules`.
- Replay a record headless: `make replay FILE="<record folder>"` (tick hashes: `--tickhash 3600-10200`).
- The lock: unity/tools/with-lock.sh (light runs `--light` beside others, two at a time). Nothing of yours may hold it while he waits for a build.
- Local logs: /Users/yassineboujida/Library/Logs/hollowtide/machine/2026-11-24.log (what took the lock and when).

## 9. Added after the file was written

- Walls that do not close the lane, found by fight (STATE-fight.md, 4c8ef1e9), no script changed: in the five records the lane as a whole has a way in at 1 of 41 dusks and 4 of 36 dawns, but it is the map's own line at y -16 that closes it. The bot's own lines often stand as 1 to 3 pieces of 8 (one piece at 14 of 15 looks in Blank 24-12), or are whole but 8 tiles in a wider lane. Cause, read from the code only (no scene yet): the rules lay only the pieces the pile pays and the hero can reach, and still answer ok, so the script takes a line as done. Pile against reach is not told apart. First fix to make: the script checks the line it got (pieces standing against pieces planned, the road closed) and finishes or extends it before anything new.
- Sectors (fight): no grid or sector exists in PlanBot or SenseRules. It would drop last night's price, wall life and the road share, and read archers as one number (damage still uncovered).
- Not started by fight: towers lost to archers, the repair versions table, the sectors. Not landed by core at 21:30: walls by day only and the wall target rule (look at git log and at STATE-core.md).
- 21:40 Walls by day only is IN: core 50c314e5, rules 116 (RepairWall, RestoreWall, the hero's mend, tower mending, a piece on a ruin or over a damaged piece are refused at night with night_walls; buildings and towers unchanged; a brand new line elsewhere at night stays allowed, full price, rises slowly). Map adds the limits.json key. Next for core: the wall target rule (its scenes reproduce the bug, tests in the tree).
- 21:50 Map has the night walls words and the limits.json key ready but not committed: the guided games refuse to run while his game is open. Screens was asked for the night_walls words in ReasonWords.cs. Map rewrites the stale advice night_5 to night_9_coming (old waves). If any of these is missing when you start, they are small jobs.
- 22:05 The wall target rule is IN: core 7da4361f, rules 117 (a piece is hit only when it stands in that body's own way; an open way is taken before a wall is broken, up to a 30 tile detour; exploders pass an opened outer wall; scenes green, full suite green). Left: a hole narrower than the ox or the hound is widened 6 to 7 m from the hole, not at it (his words: widen that hole); judge after the 48 seed check. CHANGED MEANING to watch: a wall line with open ends whose way round is within 30 tiles is now walked round, not broken, so the bot's short and half built lines are useless for real: the wall fixes of section 3 matter more. FIRST JOB for the new session: replay Iterative 12 and Blank 12 on the 48 seeds, both settings, before and after rules 116 and 117, nights held to 9, and say what moved; the waves may need tuning after it.
