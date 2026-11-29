# Feed the Towers (code name Hollowtide): rules for every session in this repo

Game Off 2026, deadline 1 Dec. The player sees "Feed the Towers"; "Hollowtide" is only the code name (folders, namespaces). These rules exist because the same mistakes came back for two weeks: a new monster with no icon, a giant drawn on an archer, a number typed in three places. Read them before you touch anything. The long reasons are in docs/code-audit.md and the step log in docs/architecture-baseline.md.

## The three rules he gave, in his words

"I specifically requested to not repeat yourself, to have things that are similar together. To never fear a refactoring instead of patching things as we go."

1. **Do not repeat yourself.** One fact lives in one place and everyone else reads it. A number typed twice will drift.
2. **Similar things together.** A thing (a monster, a tower, an item) has ONE home. Its parts are not scattered by layer.
3. **Refactor, do not patch.** The second time a problem of the same kind appears, stop patching: fix the shared mechanism and add a check so it cannot come back.

## One home per thing, no kind names in code

- A kind's numbers are its row in content/ (enemies.json, buildings.json, units.json, items.json). Nothing else types them.
- A kind's name is NEVER typed in drawing, bridge or screen code (`if (name == "bat")`). If a kind needs something special, that is a value on its row or in its look data, and a general option in the shared code that reads it. Proof scenes (Parade.cs) may name kinds.
- A posed monster is shown by ONE presenter, unity/Assets/Hollowtide/World/Game/PosedPresenter.cs, from the "present" block of its pose table. Do not write a per monster file again. Its header says what the block holds.
- Every other monster's look is a row in unity/Assets/Hollowtide/World/Resources/World/Looks.json (the look table, read only by LookTable.cs): which code draws it (crowd, creature, boss), its model, colours, clips, its motion traits, its effects. Code asks for a trait ("heavy", "wades", "procedural"), never for a kind by name. A new special case is a new trait in the table and a general option in the code that reads it.
- Buildings, walls, belts and soldiers are rows of the same look table ("buildings", "walls", "beltShapes", "units"): the model each is made from and the words the moving and feel code asks for (tower, crew, maker, gather, store, hub, block, flash...). A building with a model file of its own name needs no row at all. Drawing code asks `LookTable.BuildingIs(kind, "smoke")` or `BuildingWord(kind, "maker")`; the feel code asks through FeelKinds. A kind's NUMBER (it changes with the map) is asked from WorldGame.RunKinds, never kept by a drawer.
- A part of the world that keeps state per game declares its own reset beside that state (`static readonly bool newRunX = PerRun(w => ...)`); there is no list to add it to.
- The height of the ground is the rules' MapView.HeightAt (Ground.At passes it on). Nothing else works a height out.
- The content's own vocabulary (section names, shape words, role words, flag names) is typed once in unity/Assets/Hollowtide/UI/Scripts/ContentWords.cs; the bridge uses those constants.
- References point one way only: rules core, then this game's rules, then the picture (sim/View), then the bridge, then the drawing (World); the screens (UI) see only their own interface, which the bridge fills. The rules never use Unity. Check B15 refuses a wrong way reference and any loosening of the allowed lists (LAYERS_SIM, LAYERS_UNITY in target_suite.py); changing those lists needs shift-audit's yes.
- Don't repeat yourself (his rule 28 Nov): the same setting, setup or block of lines lives in ONE place and everyone calls it; never copy it into a second file. If you are about to paste lines that exist elsewhere, make a shared helper and call it from both. Example of what not to do: "fog off" (IgnoreFog, DebugRevealAll) was typed into 256 test files, so one fog change meant 256 edits.
- Composition over inheritance for game things: a thing is a row plus opt in behaviour (a word on its row, a hook, a block in its look row), never a class per kind.
- One mechanism per job. Before writing a NEW shared mechanism (something other code plugs into or asks), write its five line why note in docs/why/ (docs/why/README.md says the five lines) and get shift-audit's yes; the commit gate refuses a new non partial class in a shared folder that no approved note names. The notes there say why each existing mechanism exists. Before writing a second way to do something that exists (a second upgrade ladder, a second reader of a content file, a second place that works out ground height), extend the first.

## What every thing must have: the contract

docs/tools/architecture/things.schema.json lists what a monster, building, unit and item must have (its values, its icon, something that draws it, its cast row, a map that sends it, and more). docs/tools/architecture/things_check.py checks it, one small function per rule.

- `make things`: every thing, one line per problem.
- `make thing ID=<id>`: the checklist of one thing, yes or NO per line. This is how you add a new thing: write its id in its table, run it, fill what it lists.
- A monster can start as a copy of another: `make thing-export ID=<similar>` then `make thing-import DIR=<folder> AS=<new id>` (its rules row, look row, pose table, icon, model).
- `make recipe` proves the whole recipe on a copy of the data: a throwaway monster and a throwaway building come in, the checklist asks for what they lack, and both end complete with no code. It is part of the health check (B7).
- **When something reaches the game half done and a file could have told us, add the rule in the same pass as the fix** (a word in the schema, a function in things_check.py; the recipe is at the top of that file). Fixing the one case without the rule is not done.

## The health gate

- docs/data-model.md is the data model drawn in Mermaid from the schema and the shape of the tables (not their numbers). When you add a field to a table, a kind of thing, a look section or a need, stage your change, run `make data-model` (it draws from the staged files) and commit the drawing with it, whatever your area; the commit gate refuses a stale drawing.

- Every commit runs `make health` in its quick form (.githooks/pre-commit). It refuses a commit that makes a structure count go UP (a kind name typed in code, a hand parse of a content file, a copied block, a harder function) or leaves a thing incomplete. The counts only go down. Their ceiling is docs/architecture-target-counts.json; the list of counts is docs/tools/architecture/target_suite.py.
- Every push runs the whole check with the safety net tests (.githooks/pre-push), then, when the push touches the rules, the content or the play bot, the guided games (the bot plays every tutorial chapter on three seeds; a step that cannot pass refuses the push), then a reviewer: Codex, read only, free on his login, reads the code being pushed against these rules and answers one verdict line; it refuses only on an explicit break of a rule here (docs/tools/architecture/review_push.sh; each review is kept in unity/Logs/review/). If it is wrong, say so to shift-audit; do not push around it.
- The checks never read the shared working tree: the commit gate measures what is staged and refuses only a count your commit makes worse than the last commit (a commit with no code is not measured), the push check measures the last commit, and `--record` measures the last commit (commit your work first, then record). Another session's half done files can neither block you nor lower a ceiling, and your own uncommitted fix does not count.
- When your count went down, lower its ceiling and only its: `python3 -I docs/tools/architecture/target_suite.py --record <your ids>` (for example `--record B1d T1`). Never a bare `--record`: the tree holds other sessions' unfinished work.
- Small files (his rule 27 Nov, card FTT-416): code and tests 500 lines, Python 600, hand written tables 40 KB. A new file over its max is refused. A file over it today may shrink, never grow (a warning until 2 Dec, refused after). Near the max, split by topic (a partial file, one section per file) before adding. An exception is only a line in docs/tools/architecture/big-files.json with its reason and the day he agreed, never a raised max.
- `make health-why` shows the details. Do not edit a ceiling or a check to get past it. If a check is wrong, say so to shift-game-design and change it with the reason written down.
- Refactor steps also keep docs/tools/architecture/golden/world-facts.txt in step: `python3 -I docs/tools/architecture/world_facts.py` shows what changed; a special case that left a file must have gone INTO the shared mechanism.

## Tests

- A test first for each new behaviour: a commit that changes sim/ code must change a test under sim-tests/ in the same commit (.githooks/commit-msg refuses it otherwise). A commit where nothing behaves differently (lines moved, a split, a rename) writes "no behaviour change" in its message; the safety net's golden files are its proof. The push refuses any drop in the share of rules lines the safety net runs.
- The rules (sim/) build with every compiler warning as an error, at the highest warning level (sim/Directory.Build.props). A new rules file starts with `#nullable enable`; check B16 counts the lines of rules code in files without it, and the count only goes down (moving code between files leaves it as it is).

- Rules tests: `make sim-test` (about two minutes; `make sim-test ARGS='--filter "..."'` for a set). Tests do not take the build lock and run side by side, also beside a Unity build (his rule 29 Nov: "the lock is about building and playing together"); never run `dotnet test` on the rules by hand. They read a FROZEN copy of the content (sim-tests/fixtures/content-freeze), so a price edit cannot break them. `make sim-on-live-content` runs them on the live content: content runs it before landing a change.
- The safety net (`--filter "Suite=Regression"`) compares with golden files in sim-tests/fixtures/refactor-net. A golden file that changes is a behaviour change: a mistake, or meant, and then it is written again on purpose (HT_NET_WRITE=1) and its diff is read.
- Screen logic: `make ui-check`. Screen compile: `make ui-compile`. Whole game compile without Unity: `make compile-check`, or `make compile-light` beside a running proof scene or his game (his yes, 20 Nov; it still waits while a Unity build or a rules test run is going).
- A rules test starts its game from the one shared test starter (the settings every test needs, fog off among them, written once); it passes only what makes it different. It never writes its own copy of the shared settings.
- Every new test is proven to catch the bug it is written for (his rule 28 Nov): break the behaviour on purpose (change the line it checks, or remove the call), run the test and see it red, put the code back and see it green; write both results in the card note. The test must run in the normal suite (make sim-test, make ui-check or the bot tests): never skipped, never only behind a filter or a hand flag.
- A test never writes into a tracked folder.

## Unity: one heavy thing at a time

A second Unity beside his running game froze this Mac twice.

- Every Unity run, build and proof scene goes through unity/tools/with-lock.sh and needs a grant written by shift-game-design (unity/.build-grant, or the standing unity/.build-grant-standing). Never start Unity or the game any other way.
- Build into the side folder only: `bash unity/tools/with-lock.sh bash unity/tools/pass_side.sh HEAD <scenes>` (unity/build/mac-side). It runs the quick smoke and the proof scenes you name.
- His game folder is unity/build/mac-mono. Only unity/tools/swap_side.sh puts a build there, only a build whose proof matched the baseline, and never while his game is open.
- Test runs are muted and never take the window focus. Never launch the game for him unless he asks.
- No Unity run (build, smoke, proof scene) while his game is open; with-lock.sh makes it wait (bb576ba4). Builds take turns because Unity opens the project once; never make a copy of the project to run two (his rule 29 Nov).
- Batches, not one by one (his rule 29 Nov): the commit gate runs only the fast checks; the full test suites, the build and the proof scenes run once per batch on HEAD when the lead calls it. A red in a batch goes back to the commit that touched it.
- A bot run (tournament, sweeps, plan films) is heavy too: start it only through its make target, which holds the same lock (HEADLESS in the Makefile), never a bare `dotnet run` of tools/headless; the push gate's guided games then wait their turn instead of failing.
- Do not save files under unity/ while a Unity build is compiling (the first minutes of pass_side.sh): Unity may read a half edited file.
- No red proof scene is left to be ignored. A scene that goes red ends, in the same pass, as one of: the game was wrong and is fixed; the scene was stale and is fixed (say why in a comment where it changed); or the scene is retired with its reason. Before calling a red "old", run it on the last good build (`PARADE_APP=unity/build/last-good/Hollowtide.app bash unity/tools/parade.sh <scene>`): the same failure there means it is not yours, but it is still someone's.
- Proof pictures he reviews go through the one shot helper in Parade.cs: Photo(path) takes a picture at twice the window's size; PhotoAround(dir, name, where, distance) pauses and takes the subject from four sides (north, east, south, west, same distance); when a contact or a gap is the point, at least one side is square to it. Trees and props between the camera and the subject are left out while a proof scene runs. Send all four to his card.
- A paused, untouched game draws no new picture (FrameCap, to save power). A scene that reads what the world drew waits for a drawn frame (or calls FrameCap.Stir()), never a fixed count of frames.
- Code under unity/ is compiled from the working tree by every build: keep it compiling whenever you are not in the middle of an edit (`make compile-check`, `make ui-compile`). The rules (sim/) reach Unity only through a synced copy of a COMMIT (`bash unity/tools/with-lock.sh --no-grant make sim-sync SIM_REF=<commit>`); a change of the rules that Unity code uses comes with the list of Unity lines to repoint.

## Committing

- One checkout, one branch (main), several sessions. Commit only your own files, by explicit path: `git commit -m "..." -- <paths>`. Never `git add -A`, never `git commit -a`.
- One owner per commit (the hook refuses a commit that mixes areas). Plain commit messages, no AI attribution.
- Since 25 Nov evening every commit message starts with its card key, for example "FTT-058 Rock height in the rules: ...", so the board links the commit to the card. Find the key with `board hollowtide cards`. Work with no card: ask the lead for one.
- Do not push unless shift-game-design or he tells you to.
- Nothing is deleted on a guess: `python3 -I docs/tools/architecture/retire.py <group> "<why>" <paths>` sets it aside in retired/ with a line in retired/README.md. He decides what is removed for good.
- Maps are written by their maker (content/hand_maps.py), not by hand. content/his-bases is an input of the abbey maker: leave it.

## The moving pieces drawing

docs/flow.d2 is the one drawing of how the game and its checks fit together: where each part lives, which part it is, what it does in plain words, with arrows following the data. He reviews the shape from docs/flow.html, not from the code. When you add, remove or change a tool, a check, a data file, a part of the game or who does what, edit docs/flow.d2 in the same pass and run `make flow`. A change of the shape without a change of the drawing is not done.

## Talking to him

- He reviews on a local board: http://127.0.0.1:8796/ (one card per piece of work). Every session reports on its card, one line per update, plain words: `board hollowtide note <id> '<text>' --by <session>`; a picture: `board hollowtide image <id> <full path> '<caption>' --by <session>`; status: `board hollowtide task <id> '{"status": "review"}' --by <session>`; finished: `board hollowtide done <id> '<line>' --by <session>`; `board hollowtide cards` lists the ids. Anything visual gets a picture. A new question for him is a card with status question, its options, and a picture when visual. Keep messaging shift-game-design too.
- While working, every session says so on the board: `board hollowtide start <card> '<what>' --by <session>` when it starts, `board hollowtide ping <card> --by <session>` at least every 15 minutes, `board hollowtide stop <card> '<why>' --by <session>` when it stops. shift-audit does the same for each side build (the card the build serves).
- No session closes its own card. The lead closes a card when a test proves its done_when (red before, green after). Only a card with no test, or one that needs his eyes or a game, waits for his Verified (his order, 26 Nov). Finished work goes to review, either to look at: `board hollowtide task <id> '{"status": "review", "check": "look"}'` with its pictures (four sides, one square to any contact), or to play when only playing can show it: `board hollowtide task <id> '{"status": "review", "check": "play", "how": "<steps in the game, one per line>", "build": "<stamp>"}'` (the play checks gather in one list so he checks them in one game). A card set to review says in its line exactly what to look at and what right looks like (for example "a belt laid up the ramp lies on the ground with no step; check the pictures").

Plain words, as to someone who has never opened Unity. Short. No em dashes. Full absolute paths, alone on a line. Never report a time estimate. Answer in chat; build a page only when he asks. He reviews by looking and by playing, not by reading code.

## Work goes through cards

- Every job is a card on the board with its work packet: goal in his words, area, the files it writes, what proves it done, who does it. The lead (feed-the-towers-lead) writes the packets; you never start a job that has no card.
- A free worker takes its next job with `board hollowtide claim --by <your session name> --model <your model>`; it prints the whole brief. `board hollowtide show <id>` prints it again. One card at a time.
- When the work is committed: `board hollowtide land <id> --commits <ids> --learned '<what the next worker must know, or none>' --by <you>`, then set the card to review as below. Stuck: `board hollowtide release <id> '<why>' --by <you>`.
- Where knowledge lives: the card (goal, commits, lesson) first, then your area's STATE file (docs/briefs/STATE-<area>.md), then docs/DESIGN.md as history. The worker's old conversation is the last resort, found from the card's conversation id.
- Your conversation is cleared only after land (`board archive-context <name>` says safe). How it all works: ~/.claude/skills/task-queue/SKILL.md

## Who does what

The team since 25 Nov (set up to spend fewer tokens: the strongest model only thinks, cheaper ones do). Each session runs on the model written beside it and does not change it by itself:

- shift-game-design (Fable): the brain. Architecture, big decisions, his design talks. Not for routine.
- feed-the-towers-lead (Opus): the orchestrator. Hands out jobs, keeps the board, writes the build grants, logs his decisions, watches tokens. Its brief is docs/briefs/BRIEF-lead.md. **Where this file or a script still says "ask shift-game-design" for a grant, a job, a push or the board, it now means feed-the-towers-lead.**
- shift-audit (Opus): the engine's shape, the checks (docs/tools/architecture), this file, every Unity build, proof run and swap into his game, the pushes.
- feed-the-towers-core (Opus): the rules (sim/, sim-tests/).
- feed-the-towers-fight, feed-the-towers-bots, feed-the-towers-concept-learner (Opus): the play bots and their training.
- feed-the-towers-map (Sonnet): the maps and content rows (content/, the map makers).
- feed-the-towers-world (Sonnet): the drawing (unity/Assets/Hollowtide/World).
- feed-the-towers-screens (Sonnet): the screens (unity/Assets/Hollowtide/UI).
- feed-the-towers-pages, feed-the-towers-art, feed-the-towers-belts, feed-the-towers-hero (Sonnet): review pages, models, the belt and hero bot scripts.

A worker's memory is its file docs/briefs/STATE-<area>.md, not its conversation: it ends every job by writing and committing that file, and the lead clears it before the next job. A worker talks to the lead, not to the brain. No subagents and no Fable in any worker unless he says so for that job.

Helper sessions (his order 27 Nov evening): a busy worker (core and world first) may get its own helper session, a real Claude tab on Sonnet named after it (for example feed-the-towers-core-helper). A helper claims no cards; it takes well-cut pieces from its worker by message, on files nobody else writes, and hands them back. The worker reviews and commits. A helper never commits, never runs Unity, the rules test suite or bot runs, and never starts subagents.

A session names the files it will write before writing them, never builds Unity itself (it asks shift-audit for a side build with the scenes that prove its change), and saves nothing under unity/ while a build is compiling. If you need a file outside your area, ask its owner.
