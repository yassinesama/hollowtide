# shift-audit: state for the next session (written 24 Nov 20:40, at the handoff to Codex)

shift-audit owns the engine's shape and its checks (docs/tools/architecture), CLAUDE.md, every Unity build, proof run and swap into his game, the web build and its deploy, and the pushes when asked. Board project: hollowtide. Read CLAUDE.md first; this file says what is live and how to redo each step. Nothing new is built unless he asks (design, 24 Nov 20:40).

## What is live

- The web game: https://hollowtide-4n8.pages.dev (Cloudflare Pages project "hollowtide", deploy 24 Nov 20:35, https://3d83b509.hollowtide-4n8.pages.dev). Web build on rules f1291b89 (fingerprint rules_tree b8dd4d3d8149, content_tree 366268a3bbde), content 71c5b356, with screens' upright fix (a6d92043), clean touch replay view (65e9fe4d), Replays list at phone size (3947be24) and world's replay speeds (b9afdc50). Records only, no films. Five records: iterative-12-91-rounds-full-game-abbey-1 (77588 / 39e43b843649b564), blank-none-10-rounds-try-1-full-game-abbey-1 (46892 / 99010d7eb02cf0d3), blank-12-10-rounds-try-1-full-game-abbey-1 (59470 / a21deb2d1ebeae1b), blank-24-12-10-rounds-try-1-full-game-abbey-1 (50579 / 99877b2de3b39f8a), blank-12-fewer-inputs-10-rounds-try-1-full-game-abbey-1 (52286 / f1dc48b0a594f7b8). Each is proven the same game as headless .NET in Chrome and, played at 10x, in WebKit with an iPhone agent.
- His Mac game (unity/build/mac-mono): build 25 Nov 23:52 (FTT-082: storehouse own stock, open racks, unloader hall steps, meteor at buildings, oak bar icons), rules bca027e6, content 7872bdb6. Smoke and eight scenes green (arrowcliff bluearrow twoarchers meteor sinking buildcap rockheights unloaderlook). The 21:17 build (FTT-089, rules 2fa19541, content b9fac8e2) is in unity/build/last-good. Usual scene list for a swap build: those eight.

## FTT-089 notes (25 Nov evening)

- make icons (unity/tools/icons.sh) refreshes Unity's copy of content and the model list (ArtTable) before drawing; without it a batch run drew from old content and missed new models. Each run also redraws a few unrelated icons by a few pixels: commit only the ones the job is about, put the rest back.
- ArtTable.asset in the tree lists 18 new art models (catapult_plank, combiner_*, forge_*, lumber_camp_*, mason_*, mine_*, outpost_*, saw_table_*, storehouse_rack_*, tesla_tower_plank) whose .glb.meta files are not committed. Not committed: it waits for art to commit those .meta files, or the IDs in it point at nothing in git.
- rockheights runs on maps/abbey (parade.sh); on the flat arena it found 0 peaks.
- Every heavy run never goes beside his game (Codex review, 26 Nov): GUARD in the Makefile (tools/while_game_closed.sh) on sim-check, sim-fast, sim-test, sim-on-live-content, every HEADLESS bot run, both learner chunks and balance-rules, and the push's heavy half in .githooks/pre-push. It waits for his game to close (GAME_WAIT_MAX, the push uses PUSH_QUIET_WAIT), checks every 5 s, and stops the run with exit 75 and "STOPPED, his game opened ... <command>" when he opens it. The learners resume from state.json (saved through a temp file and a move). ALLOW_BESIDE_GAME=1 leaves the push unguarded. Not yet proven by a real push.
- Icons: since 26 Nov a building's bar icon follows the look row's "oak" model, as the game draws it (IconRender, world 317c5bc1). Every make icons run still redraws a handful of icons by a few pixels (arrow_tower, arrow_tower_plank, belt_merge, lumber_camp_stone, sawmill_stone, point_maker, stick_maker, hero, hero_sword): commit only the icons the job names, look at each, put the rest back. The world facts golden goes in the same commit as any new icon file; a commit may touch only one owner's area, so a model list (ArtTable, world) and icons (ui) go in two commits, each with the facts file matching what it adds.
- Open: FTT-106, write the flat-reach count in target_suite.py once core's World.Reaches lands (core's uncommitted work in sim/ on 25 Nov night), ceiling at that commit's count. World's card unloader-checker: the unloader's opening shows a magenta checker, and the meteor mid-flight frame misses the meteor.
- Each run uses one grant up (with-lock moves it); the standing grant is his, used only when the lead's is gone and the job is the same. Unity's Burst compiler crashed once mid-icons (segfault in its own thread): a retry went through.
- Live content tests take content/economy.py from the same commit (EconomyDriftTests 5/5).
- The push's balance rules now print the unhandled exception. The 25 Nov push crash: 69e5640b had rules 122 needing limits.json rockTopMetres, which landed later (b9fac8e2). HEAD runs clean: 2 rules out (both "stone by day 2"), no gate rule out.
- The commit-msg hook refuses a message without "FTT-nnn " at the start ("no-card:" and git merges pass).
- The exact Mac app (IL2CPP): unity/build/mac-exact, rules 4549d2a3, content 87db48be; it replayed the night 8 record to the same tick and hash as headless. make play-exact opens it; make exact RECORD=<id> [SIM=<commit>] rebuilds and proves it.
- His phone video of the night 8 brain: /Users/yassineboujida/.claude/jobs/e441c46c/tmp/night8-brain.mp4 (711 s, 126.9 MB).

## The web version with records: how to build, prove and deploy

1. Records are made by the concept learner (tools/concept-learner, its film/pin step) into ~/Library/Application Support/hollowtide/Hollowtide/records (index.json rows carry sim, content, rules_tree, content_tree, end_tick, hash; each folder log.txt and keys/<tick>.state). Which rows go online: RECORDS_SHIPPED in game/tools/web_deploy.py.
2. The web build, one lock turn, on the records' rules: export the content commit to unity/build/content-export/content-<c> (git archive <c> content), then under bash unity/tools/with-lock.sh: make sim-sync SIM_REF=<sim commit> (unity/tools/sim_stamp.sh fills SimBuild.Commit, ContentCommit, RulesTree, ContentTree) and Unity -batchmode -executeMethod Hollowtide.World.Editor.MainScene.Web with HOLLOWTIDE_CONTENT_DIR set to the export (about 6.5 minutes). Output unity/build/web-main.
3. The deploy folder without upload: python3 -I game/tools/web_deploy.py --no-upload --upright (unity/build/web; records only, a record ships only when its fingerprint equals the build's; --films ships films; --upright turns the "turn your phone" cover off, the game draws upright since a6d92043). A local server on http://127.0.0.1:8769/ serves that folder (python3 -m http.server 8769 --directory unity/build/web).
4. Prove before any upload, all in docs/tools/architecture:
   - web_record_check.py <page> <record id> <end tick> <end hash>: plays the record in Chrome from its commands (?parade=record&replaypick=<id>), compares end tick, hash and every key state.
   - web_speed_check.py <page> <record id> [--size 393x852] [--to-end <tick> <hash>]: real ticks a second at 1x to 10x (20 a second at 1x), and a record played to its end at 10x, in WebKit with an iPhone agent.
   - web_clean_view_check.py <page> <record id> <out> [--size]: the bar fades and comes back on a tap.
   - web_touch_check.py <page> <record id> <out> (TOUCH_SIZE=393x852 for upright): drag moves the camera, pinch zooms (reads world's &camlog lines).
   - webkit_probe.py <page> <out> [seconds]: WebKit at iPhone size, landscape and portrait, console, errors, memory, pictures. grep INVALID_OPERATION in its console files must find nothing.
   - sim_safari_watch.sh <url> <out> [seconds]: the iOS Simulator's real Safari (iPhone 17 Pro, iOS 26.5; boot with xcrun simctl boot 42D3B773-5BD3-4C4A-8E80-7C564B9398F3), pictures and its log. It could not be rotated from a script.
   - If a record parts from headless: tick_hash_hunt.sh <record id> <from> <to> (the browser's &tickhash against make replay FILE="<log.txt> --tickhash <from>-<to>", core's e0ceb6f1) names the first differing tick and parts.
5. Deploy: bash unity/tools/with-lock.sh --no-grant python3 -I game/tools/web_deploy.py --upright. It runs game/tools/phone_memory_check.py first (WebKit at iPhone size, menu to a playing record, under 1000 MB, peak today 495 MB) and uploads nothing when that fails; then wrangler pages deploy. He said yes to publishing these records (through design, 24 Nov).
- The page carries an error box: on any error, or always with ?debug=1, it shows memory, seconds, screen size and the last 14 console lines; a tap hides it.
- Lessons of 24 Nov: the web once had its own smaller store caps (now one set, map 71c5b356, core c1ec7d7a); a desktop user agent gets the desktop canvas (the page now takes the phone layout on any coarse pointer); the iPhone memory check's taps go stale when the menus change (it now taps once more when a screen did not come); a temp folder reached through /tmp or /var breaks dotnet restore (use pwd -P).

## The fingerprint and the same-play list

- A record plays when its rows' rules_tree and content_tree equal the build's SimBuild.RulesTree and ContentTree (world 9b3f490d); an older row without them keeps the commit-name check. rules_tree = first 12 hex of sha1 of "git ls-tree -r <commit> sim/Core sim/Game" without the sim/Game/SimBuild.cs line; content_tree = first 12 hex of git rev-parse <commit>:content.
- Core's b8d27588 (one reader of the store sizes, play identical) changes the rules tree, so the five records would be refused on it. Owed, after his phone is fine: prove the five records end the same on b8d27588 headless (make replay FILE=<record folder>), re-stamp their rows' rules_tree (no re-recording), and take that sim at the next web build.
- Approved by design, not built: docs/tools/architecture/same-play.json, a list of rules trees each proven to replay every shipped record to the same end tick and hash; sim_stamp.sh compiles it into SimBuild as accepted trees. Condition: every replay checks its end hash on screen, and a replay that ends on another hash than its record says so plainly in the list and on the replay bar (world and screens).

## Mac builds and locks

- Side build into unity/build/mac-side: bash unity/tools/with-lock.sh bash unity/tools/pass_side.sh <sim commit> <scenes>; usual scenes arrowcliff bluearrow twoarchers meteor sinking buildcap, plus filmshape filmclick for replays. Smoke runs by itself; never name "smoke" as a scene. SIDE_DIR and SIDE_METHOD (MacExact) build other folders.
- Swap into his game only with his game closed and in the same lock turn as the build: bash unity/tools/with-lock.sh bash -c 'bash unity/tools/pass_side.sh HEAD <scenes> && bash unity/tools/swap_side.sh'. Stamp the cards (replay-click, concept-learner, learner-bot): board hollowtide task <card> '{"build": "<date time> (rules <c>, content <c>)"}' --by shift-audit.
- The lock (unity/tools/with-lock.sh): arrival order; --pair for the two learners; --light for bot builds and short tests, up to two beside a learner chunk (LIGHT_SLOTS, aff4355d; measured, no cost on the trainer's rounds); re-entrant for its holder (HT_LOCK_HOLDER). make lock-check runs lock_order_check.sh (7 cases) and bots_stamp_check.sh.
- The bots' commit gate (e11d7fe9): tests run on exactly HEAD plus the commit in a copy; a pass leaves a stamp (tmp/bots-test-stamps/<hash>), so the next commit of the same files goes through with no lock; without one, a background run keeps its place in the queue.
- Film shape: a rules commit that changes RenderSnapshot or MapView fields changes the film shape and refuses older films; name such a commit in any swap message.
- Standing grant (unity/.build-grant-standing): builds and tests while he plays, side folder only, never swap while his game is open, muted, no focus.
- A running script is never edited in place: write a new file and mv it over. Commit messages are plain (no AI attribution; the commit-msg hook refuses it).

## Open, owed or watched

- The b8d27588 re-stamp and same-play.json (above), after his phone is fine.
- The speed label "10x (6x)" beside the speed button needs a UiReplay field from screens; world fills it from runner.RealTicksPerSecond / 20.
- The health line names any target not at its goal (daacb525); 36 of 36 green at the handoff.
- Parked by him: the archer's crossbow under the ground (the sinking scene reports it).
- The concept learner's earlier film step reused one working folder (keys of the game before; fixed in ca23b0e7, records refused when a key lies after their end).
