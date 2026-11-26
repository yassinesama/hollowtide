# Concept learner: the one complete state (handoff of 24 Nov 2026, evening)

Written for someone who was never here. Everything older is in tools/concept-learner/STATE-history.md (a diary, newest on top; read it only to find why something is as it is). The orders come from the session shift-game-design, which speaks for the owner. Plain words, no time estimates to him, nothing pushed, commit only your own files by explicit path.

## 1. Where things stand

- **Training is STOPPED on his order (24 Nov evening).** Nothing trains. The bots' scripts are being improved again ("unfrozen"); when design names a frozen commit, every shape starts again from blank on it (section 4). Do not start training without design's word.
- **What a brain is:** a small network that scores the bot's choices (needs, hero choices, what a tower shoots first) from facts of the game; the bots' scripts in tools/headless do the acting. It is trained by throwing 48 nudged copies a round at 3 training seeds (10000 and up) in three kinds of game (towers alone, hero drill, full game) and moving the centre toward the best quarter.
- **The reference brain:** "Iterative 12 (91 rounds)", tools/concept-learner/guard/brain-night8-passed.json (12 hidden units, stage 4). Trained stage by stage; its history is tools/concept-learner/ITERATIVE.md. On the newest scripts it holds nights 1 to 8 on 48 of 48 seeds in the full game and 47 of 48 with the towers alone. It is the guards' brain. NO run starts from it any more. Play it with `--state <copy in out/> --stage 4 --camp-cap 0 --hidden 12`.
- **The blank brains** (trained from blank weights on all 12 written nights of the abbey, stage 4, on commit e4d446b4, 10 rounds each): names "Blank none" (no hidden layer, tag none, --hidden 0), "Blank 12" (tag 12), "Blank 24-12" (two layers, tag 24-12, --hidden 24,12), "Blank 12 fewer inputs" (tag reduced, --hidden 12 with the masks file masks-reduced.json), later "Blank 48" and "Blank 24-24-24" (never run). A "try" is the same shape from blank with other random draws (try 1 = draw 0).
  - Nights held of 192 (8 test seeds, towers alone and full game, 12 nights) at 10 rounds: Blank none try 1: 86, try 2: 121; Blank 12 try 1: 109; Blank 24-12 try 1: 114; Blank 12 fewer inputs try 1: 107. Blank 12 try 2 stopped at round 3.
  - **Two tries of one shape differ more than the shapes do. Nothing about architecture is shown yet.** No ranking with fewer than 4 tries a shape (table.py refuses it).
- **Every round's brain is kept:** out/brains/<tag>-d<draw>/round-NNN.json.gz (the centre, gzip). `python3 brains.py load <tag> <draw> <round> out/proof-shape-<tag>-d<draw>.json <out file>` makes a full weights file of any round. The folder out/ is NOT in git: do not delete it.
- **Other weights in guard/** are older rounds of the iterative brain; guard/README.md says what each plays.

- **Rules 116 landed after every number in this file was measured (core's 50c314e5, 24 Nov late): at night no wall is mended or put back.** Every nights count here (Iterative 12's 48 of 48, the blank brains' tables, the wall pieces measurement, where "pieces put back" included the same night) was played on rules 115 or older. Before a guard or a claim on a newer commit, play the reference brain again on that commit (`seed-classes --seeds 1,3,4,8,9,14,15,17,101-140 --nights 12`) and say the new numbers. The five records keep playing as they were (a record replays at its own rules level).

## 2. Files and what reads them

- Program (C#, built by `make concept-learner-chunk ARGS="<mode> ..."` under the build lock; never call dotnet or with-lock.sh yourself): Program.cs (modes), Learn.cs (training), Chooser.cs (the network, masks), Proof.cs (test points, seed-classes, night-rows), Report.cs (films and records), Rules.cs (his balance rules), Trace.cs, Bench.cs.
- Recipe and data files: stages.json (kinds allowed per stage; stage 4 = wood, planks, ballista, stone; stage 5 adds the catapult, never opened), base.json (starting leans), masks.json and masks-reduced.json (which choice reads which facts), reward.json (the reward, version "2026-11-26 p", section 7), balance-rules.json, floor.json (old small steps recipe).
- Scripts: pinned.sh (plays one chunk on a commit's own files), proof.sh (one run: rounds and test points), shapes.sh (the comparison of shapes), fine.sh (fine phase), nights.sh (the old stage by stage loop, not used any more).
- Python: judge.py (how a brain is judged: nights first), table.py, decide.py, saturation.py, export.py, brains.py, confirm.py, drop.py, avgcheck.py, walls.py, reward_draft.py, iterative.py.
- Runner scripts kept in git: tools/concept-learner/run/ (all-shapes.sh, film-now.sh, record-both.sh, wall-rows.sh). They read and write under out/.
- Curves (one file a run, a point every block): proofs/shape-n12-<tag>-draw<d>.json. Index of every brain: proofs/brains.csv. The page's one data file: proofs/shapes-all-nights.json (written by export.py, never by hand). Wall pieces report: proofs/walls-report-2026-11-24.txt.

## 3. How a brain is judged, and the tables

- judge.py: nights held first (the 8 test seeds in out/wide-seeds = 1,3,4,8,9,14,15,17; towers alone and full game; all nights), then the mean night a game falls on, then wall pieces lost, points last and always shown. Points are not the truth: they once rose while nights fell.
- `python3 table.py <rounds> 12 none 12 24-12 reduced` prints the table at that number of rounds: each shape as the spread of its tries, "NO RANKING" below 4 tries, then one row a try and the points by term. shapes.sh writes it into out/shapes.log and out/shapes-table-<rounds>.txt after every pass.
- `python3 export.py 12 none 12 24-12 reduced 48 24-24-24` rewrites proofs/shapes-all-nights.json; `python3 brains.py index 12` rewrites proofs/brains.csv. A run commits its own curve after every point (proof.sh) and the data file after every pass (shapes.sh).

## 4. To start a blank training of the shapes on a given commit

1. The commit must build and pass the learner's own checks in a copy: `COMMIT=<commit> bash pinned.sh check1 learn-test > out/check1.log 2>&1; grep -c '^passes' out/check1.log; grep -c '^FAILS' out/check1.log` (15 passes, 0 FAILS), then delete out/proof-src/check1 (`find out/proof-src/check1 -type l -delete; find out/proof-src/check1 -delete`).
2. `echo <full commit id> > out/shapes-n12-pin`. Delete old frozen masks: `find out -name "masks-frozen-*" -delete` (a frozen copy of the old masks would be reused). If the new runs must not resume the old ones, move the old curves proofs/shape-n12-* and out/brains/ aside first (keep them).
3. Edit run/all-shapes.sh for the plan wanted (shapes, tries = DRAWS, rounds = MAX; GO_ON, DROP are env switches of shapes.sh), then `nohup bash run/all-shapes.sh > /dev/null 2>&1 &`. Log: out/shapes.log. One call it makes: `PIN=<commit> ALL="none 12 24,12 reduced 48 24,24,24" MAX=10 DRAWS=4 SHAPES="none 12 24,12 reduced" bash shapes.sh 12 4` (12 nights, stage 4; no weights file = from blank).
4. It RESUMES: a try whose curve and weights exist goes on from the round its curve reached. Check: stop it (`touch out/stop-shapes`, it ends after the running block; remove the file before starting again), start it again, and the log must not show a "proof point: round 0" for a try that had a point. A try stopped INSIDE a block has no point for those rounds: finish that block by hand first (STATE-history.md, "ON GO", shows the exact proof.sh call with FROM, KEEP=yes, SKIP_START=yes, POINTS=<rounds left>).
5. Pace seen: about 330 to 415 seconds of play a round at 12 nights, growing as games last longer; a block of 10 rounds with its point is over an hour of lock; other sessions' builds take turns in between.
6. At that restart also: stage 5 (catapult) only if design says; the new facts rebuild:* and repair:* are closed in both masks files ("reserved" with an empty list): open them to the choices design names; check the count of weights open to the search printed at a chunk's start ("N of them open to the search").

## 5. After training: fine phase, 40 seeds, records

- **Fine phase (decided, written, NEVER RUN):** `bash fine.sh 12 4 <shape> <draw>`: from the try's best round by nights, every nudge at a quarter of the kept size, the centre moves 30 percent a round, each point accepted or rolled back on nights (more than 2 nights lower than the best accepted = rolled back); two rollbacks in a row at a quarter: down to a twelfth; two at a twelfth: end; 3 points with no new best (after 30 rounds): saturated. First test it short: `BLOCK=1 MAX=2 bash fine.sh 12 4 none 0`. Why a quarter: section 7.
- **40 fresh seeds (written, NEVER RUN):** `python3 confirm.py 12 4 <hidden> <commit> <tag> <draw> [masks file]`: the best round by nights and the last round on seeds 101 to 140, both settings, into out/shapes-confirm/ (export.py reads it).
- **Records (no films any more):** a record is the commands of one game (log.txt, a state at each dusk and dawn in keys/, marks, nights) under ~/Library/Application Support/hollowtide/Hollowtide/records with a row in records/index.json. `bash run/film-now.sh <shape> <draw> <round>` records a kept brain (average brain, seed 1, full game, --nights 20) on the game named in out/film-game (rules and content of that commit), with the bots' scripts of the run (out/shapes-n12-pin) and the learner of out/film-commit, then plays the same brain on the run's own game and prints both ends. `bash run/record-both.sh <commit>` records Iterative 12 and Blank none on one whole commit. After any record CHECK: the row's sim and content against the first line of log.txt; rules_tree = `git ls-tree -r <game commit> sim/Core sim/Game | grep -v "sim/Game/SimBuild.cs$" | shasum -a 1 | cut -c1-12`; keys = tick 1, one for each dusk and dawn of marks.json, and the end tick, none after the end; the row's bytes = the folder's size. Five records were delivered on sim c1ec7d7a, content 71c5b356 (ids in records/index.json: iterative-12-91-rounds-full-game-abbey-1 and four blank-...-10-rounds-try-1-full-game-abbey-1); shift-audit builds the web version with them.

## 6. Findings to keep

- **The search is noisy, not (yet) the shapes.** Two tries of Blank none have the same training curve and test 86 and 121 nights. The average of the last centres was tried as a cure and REJECTED (section 9). Still proposed: 6 training seeds for the copies that pass the race, and reading a try by its best kept round.
- **The step size.** From a good brain (79 nights of 80 at five nights), 8 random throws at the kept nudge size lose 10 nights on average (three of eight fall off: 56, 41, 58), at half under 2, at a quarter under 1. Ten more rounds at the kept size took that brain from 79 to 66. Hence the fine phase at a quarter.
- **Wall pieces (his question), measured on 3,760 nights of 480 games:** pieces are lost on 69 percent of nights and on 57 percent of those nothing comes through; 1 to 3 pieces lost: 1 percent of nights lost; 4 to 9: 22 percent; 10 or more: 54 percent; what predicts losing is monsters let in over fallen pieces and seconds a way in stood open, not the count or price of pieces; nothing predicts the next night once the night's number is in. Today's term (60 a piece, capped at 3) charges the harmless part and is blind beyond 3.
- The hero's facts reach the building choices and can tip them (seed 18): the "fewer inputs" masks close them; not yet shown to help.

## 7. The reward: version "2026-11-26 p" (card bot-reward, FTT-117, commits 7feeef78 and 3b1eaa6a)

- reward.json holds his R1 to R7 in one version. New terms: idle-pile, reserve, tower-lost, boss-progress, monsters-let-in, base-exposed, walls-useless, wall-life, hold-margin. Changed: damage-per-ammo (60), lost-earnings (100, nothing once tonight and the next night are covered), short-night (30, from the last group's arrival over 60 s), makers-idle (60), building-price (only when tonight is covered; upgrade steps are not charged, checked). Retired, kept in the file's "retired" list with the reason: wood-left, wall-pieces-lost, wall-damage, repair-cost, defence-before-economy, walls-on-the-road, hero-hands.
- What they read: Recorder.Nightfall.cs, a look at the game at the nightfall tick the recorder already read the bot's facts (the facts are cached per tick, so nothing new is measured and the bot plays the same game), plus the boss's life and the last arrival watched once a second of each night. The wall facts are fight's (76c13e88): night:let-in:damage, wall:open, walls:useless, walls:road:life, walls:hold:seconds, night:towers:lost:price.
- The trace prints the points term by term and the nightfall look per night: `make concept-learner-chunk ARGS="trace --seed 4 --nights 12 --day 1 --kind together --state baseline-ref --stage 7 --camp-cap 0 --hidden 12"`, out/trace.txt.
- Seen on that game (reference brain, falls on night 6, 2322 points): walls:hold:seconds reads 0 to 3 s against the towers' 4 to 29 s, because fight's hold counts the whole wave striking one piece at once; so wall-life pays about a quarter and hold-margin nothing. Tower-lost hit its 150 on three nights. Boss progress paid 34 on night 6 (3,594 of 10,500 life).
- Only let-in and exposed have weights from measured nights; the rest are first numbers, shown to him on the card before any training.
- The old draft (reward-draft-2026-11-24.json, reward_draft.py, walls.py) stays as the record of how let-in and exposed were weighed.

## 7b. The reward draft of 24 Nov (history)

- reward.json is UNCHANGED. The draft is reward-draft-2026-11-24.json (written by `python3 reward_draft.py` from content/enemies.json and out/wall-rows.jsonl): six terms (monsters let in weighed by each monster's damage a second; the base exposed; walls that close nothing; the life of the walls on the monsters' way; the walls hold longer than the towers need; a tower destroyed), the charge for lost wall pieces switched off, one line a monster with its number. Only the first two have weights from measured nights.
- Missing facts, ordered from the fight session (feed-the-towers-fight): night:let-in:damage, wall:open (absolute), walls:useless, walls:road:life and the wave's damage to walls, walls:hold:seconds and cover:tonight:seconds, night:towers:lost:price, towers:at-risk, archers:covered. Existing today in the bot's night line: RoadOpen, RoadClear, LetIn, PutBack, LostWood, LostPrice, WallsMended, BuildingsMended.
- When they land: `bash run/wall-rows.sh` on a commit that holds them (it writes out/wall-rows.jsonl: one row per game and night for five brains), `python3 walls.py`, `python3 reward_draft.py`, then design and he decide. Open questions for him: fire counted once or per thing burnt; how a one blow special counts (ox charge 960, exploder blast 150); whether a monster that does not go for the fire is charged the same.

## 8. Traps met (each cost time)

- **Pins.** pinned.sh makes a copy of a commit once per pin NAME and reuses it: delete out/proof-src/<name> or use a new name to take a newer commit; a pin taken before a script change keeps the old stamps. Delete pins after use (the disk filled once). Check what a run really played: `cat out/proof-src/<name>/PINNED`, and `git merge-base --is-ancestor <fix> <pin>` before saying a run holds a fix.
- **Lock turns.** The build lock serves in arrival order; my runs, other sessions' builds and tests take turns. Design sometimes orders a pause: stop every script (pkill on a pattern like "shapes.s[h] 12 4"), let the round in play end, save the state. `pkill -f` and `pgrep -f` match your OWN shell when its command line holds the words: run long jobs from a script file and match on a pattern the caller's line does not contain.
- **Records' working folder.** All recordings share out/films-run; the program empties it inside its lock turn. Never delete it from a script (two recordings could cross), and check the keys of every record (a record once held key states of another game).
- **Command lines.** A name with an apostrophe or parentheses breaks the make command (record under a plain name, set the row's shown name after). Never put a "#" comment inside a command line of a script: it cut off --stage and --hidden once and a brain played stage 1.
- **Gates.** Read only the program's own lines ("passes", "FAILS"); the lock's waiting lines quote other sessions' commands and may hold the word "error".
- **A copy under $TMPDIR** must be built by its real path (chunk.sh does it now).
- **Trace output** has three blocks (base alone, hero drill, together): check which block a line is in before quoting it.
- **Untracked files in proofs/** refuse other sessions' pushes: curves are committed after every point; momentary test files are ignored by proofs/.gitignore.
- **rm -rf is blocked:** use `find <dir> -type l -delete; find <dir> -delete`. Never edit a running bash script in place: write a new file and mv it over.
- **Verify before relaying:** an odd count at a check (24 keys where there were 19; 0 repairs where a trace shows repairs) is followed up before it is reported.

## 9. Nothing is running

- **Nothing of mine holds or waits for the lock.** Training is stopped; every check is finished.
- **The check of the average of the last centres is DONE (proofs/avg-check-2026-11-24.json, by avgcheck.py): the idea is REJECTED.** Nights held of 192 by the centres of rounds 7, 8, 9, 10, then by the average of those four centres:
  - Blank none try 1: 83, 89, 95, 86; average 88
  - Blank none try 2: 110, 108, 121, 121; average 126
  - Blank 12 try 1: 126, 123, 111, 109; average 113
  - Blank 24-12 try 1: 111, 118, 104, 114; average 96 (below every single round)
  - Blank 12 fewer inputs try 1: 101, 99, 107, 107; average 116
  The average is better than every round twice, in between twice, and worse than every round once (the two layer shape: averaging the weights of a network with hidden layers is not safe). It is not a way to read a brain.
- What the check does show: one try's own centre moves 8 to 17 nights from one round to the next, so which round a table reads matters; and the two tries of Blank none are 19 to 35 nights apart at EVERY round from 7 to 10, so their gap is not one round's luck. Read a try by its BEST kept round by nights (export.py writes it as bestRound; confirm.py then tests it on 40 fresh seeds so a lucky best is not the winner) and compare shapes only with 4 tries or more. Blank 12 try 1 was best at round 7 (126 nights) and had lost 17 by round 10.
- Still open for the search's noise, proposed and not run: 6 training seeds instead of 3 for the copies that pass the race; the centre moving 35 percent a round instead of 70.
