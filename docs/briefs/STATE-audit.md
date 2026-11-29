# shift-audit: state for the next session (written 29 Nov 00:10, after the final proof of 63315b71)

shift-audit owns the engine's shape and its checks (docs/tools/architecture), CLAUDE.md, every Unity build, proof run and swap into his game, the web build and its deploy, and the pushes when asked. Board project: hollowtide. Read CLAUDE.md first; this file says what is live and how to redo each step. Its boss is feed-the-towers-lead.

## What is live

- His Mac game (unity/build/mac-mono): rules 00a291dc, content b78cc391, swapped 28 Nov 19:45. unity/build/last-good: rules 317a1d12, content 9c4a79fd (28 Nov 14:06). unity/build/mac-side still holds 00a291dc / b78cc391 (28 Nov 17:16): the 29 Nov run copied nothing back.
- The web game: https://hollowtide-4n8.pages.dev, last deployed 24 Nov 20:35 on rules f1291b89, content 71c5b356, records only (five rows, see "The web version" below). Not rebuilt since.

## The final proof of 29 Nov (63315b71): NOT GREEN, no swap, no push

Command (the lead's order, rank 0): bash unity/tools/with-lock.sh env HIS_GAME=1 bash unity/tools/final_proof.sh 63315b71 gallery sinking beltwatch minemachine lumbermachine beltlab elevator sawmillcut garrisonday showplace openingshot gatherspots newmonsters edges-valley stepcard refinersteps herospot fletcherline. It builds exactly the commit in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide-release, runs the smoke and the scenes, then the guided games on a git archive of the commit. 23:38 to 00:04.

- Smoke green. Green scenes: gallery sinking beltlab sawmillcut garrisonday showplace openingshot gatherspots newmonsters edges-valley stepcard refinersteps herospot.
- Red, inside the lead's allowed list: beltwatch (2 belt jumps, largest 1.16 m), minemachine (1 jump, 1.36 m), elevator (11 of 1741 frames hid a rider, "no elevator near"), fletcherline (never finished; one door, FTT-503).
- Red, NOT allowed: lumbermachine. "its belt to the storehouse is laid: FAIL storehouse -1" (the scene got no storehouse), then "0 trees emptied, camp moved on: False" and a smash count check red. A setup failure in the scene or the rules refusing the storehouse spot; owner world or map, not looked into.
- Guided games: FAIL. guided-wood stuck at step 6 of 16 on seeds 7 and 9. FTT-484 made the project compile; the chapter itself stalls. The script passes --seed 7 and the run reported seeds 7 and 9.
- Logs: /private/tmp/claude-501/-Users-yassineboujida/93fe50b2-ba93-4a0e-988a-f734a967e3a4/scratchpad/final-63315b71.log (the run) and /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide-release/unity/Logs/parade (one log per scene). The run before: tmp/final-a36186a8/.

## Gotcha found on 29 Nov: allowed reds still block the swap

unity/tools/release_build.sh copied the app back into unity/build/mac-side only when the build and every scene passed, so with any red, even an accepted one, swap_side.sh would have put the OLD side build into his game. Fixed the same night (the lead's order): the caller passes ALLOWED_REDS="scene=reason;scene=reason". When pass_side's only failure is red scenes and every one is on that list, the log says "allowed red: <scene>, <reason>" per scene and the run counts as passed (exit 0, copied); a red not on the list, a red smoke or any other failure still blocks. pass_side's output is kept in hollowtide-release/unity/Logs/pass-side.out. Proven on fake outputs (all allowed: exit 0; lumbermachine not on the list: exit 1; smoke red: exit 1). Never copy an app by hand around it.

The lead's allowed list for his final build: beltwatch (belt jumps at junctions, overflows), minemachine (a mine's first item, FTT-499), elevator (hidden frames), fletcherline (one door, FTT-503), and sawmillcut only when one rerun passes.

## How to redo each step

- Final build for his game: the command above, through with-lock.sh with HIS_GAME=1. Then, only when green by the lead's rule and his game is closed: bash unity/tools/swap_side.sh (it checks twice that his game is closed and keeps the old one in last-good), then push main (never force), then tell the lead.
- Side build for a worker's proof: bash unity/tools/with-lock.sh bash unity/tools/pass_side.sh <sim commit> <scenes> into unity/build/mac-side. Smoke runs by itself; never name "smoke" as a scene.
- A red scene: run it on the last good build first (PARADE_APP=unity/build/last-good/Hollowtide.app bash unity/tools/parade.sh <scene>); the same failure there means it is not the new commit's, but it is still someone's card.
- Grants: unity/.build-grant (one use, the lead writes it) or the standing grant unity/.build-grant-standing (side folder only, never a swap while his game is open, muted, no focus).
- The lock (unity/tools/with-lock.sh): arrival order; --pair for the two learners; --light for bot builds and short tests; re-entrant for its holder (HT_LOCK_HOLDER). make lock-check proves it.
- Heavy runs never go beside his game: GUARD in the Makefile (tools/while_game_closed.sh) waits for it to close and stops a run with exit 75 when he opens it.
- A running script is never edited in place: write a new file and mv it over.

## The web version with records: how to build, prove and deploy

1. Records come from the concept learner (tools/concept-learner) into ~/Library/Application Support/hollowtide/Hollowtide/records; which rows go online is RECORDS_SHIPPED in game/tools/web_deploy.py.
2. Web build, one lock turn, on the records' rules: export the content commit (git archive <c> content) to unity/build/content-export/content-<c>, then make sim-sync SIM_REF=<sim commit> and Unity -batchmode -executeMethod Hollowtide.World.Editor.MainScene.Web with HOLLOWTIDE_CONTENT_DIR set to the export. Output unity/build/web-main.
3. Deploy folder without upload: python3 -I game/tools/web_deploy.py --no-upload --upright.
4. Prove before upload (docs/tools/architecture): web_record_check.py, web_speed_check.py, web_clean_view_check.py, web_touch_check.py, webkit_probe.py (no INVALID_OPERATION in its console files), sim_safari_watch.sh; a record that parts from headless: tick_hash_hunt.sh.
5. Deploy: bash unity/tools/with-lock.sh --no-grant python3 -I game/tools/web_deploy.py --upright (it runs phone_memory_check.py first and uploads nothing when it fails).
- A record plays only when its rules_tree and content_tree equal the build's (SimBuild.RulesTree, ContentTree). Rules changes since 24 Nov change the rules tree, so the five records need a headless replay proof and a re-stamp before the next web build (same-play.json, approved, not built).

## Open, owed or watched

- The lumbermachine setup failure and the guided-wood step 6 stall block the final build. The lead decides who takes them.
- The allowed-red path through release_build.sh (above).
- The b8d27588 re-stamp and same-play.json for the web records.
- The speed label "10x (6x)" beside the replay speed button needs a UiReplay field from screens.
- Parked by him: the archer's crossbow under the ground (the sinking scene reports it).
