# shift-audit: state for the next session (written 29 Nov 02:35, audit stops; the lead runs the final build)

shift-audit owns the engine's shape and its checks (docs/tools/architecture), CLAUDE.md, the Unity builds, proof runs, swaps into his game and the pushes. Since 29 Nov 02:30 (his call) the workers stop after what they hold and the lead does the rest, the final build included. This file says exactly how to run it.

## What is live now

- His game (unity/build/mac-mono): rules c1d93d07, content a36186a8, swapped 29 Nov 00:58 after the quick smoke only (his "run the game now"). Not pushed.
- unity/build/last-good: rules 00a291dc, content b78cc391 (28 Nov 19:45).
- Batch 1 on 3804b159 was cancelled on his order (no swap, no push).
- The web game: https://hollowtide-4n8.pages.dev, last deployed 24 Nov, not rebuilt since.

## The single final build: exactly how

1. His game must be closed. Check: `ps -Ao comm= | grep -E "Hollowtide(UI)?\.app/Contents/MacOS"` prints nothing (a proof app under unity/build/mac-side does not count). with-lock.sh waits by itself for his game to close before any Unity run.
2. Pick the commit: `git -C /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide log --oneline -1` once all open work has landed. Below it is written <commit>.
3. Run it (one command; the release build of exactly that commit in ../hollowtide-release, then the smoke and the scenes; the guided games are skipped because docs/tools/architecture/guided-off.txt exists, FTT-506):

```
bash unity/tools/with-lock.sh env HIS_GAME=1 "ALLOWED_REDS=beltwatch=belt jumps, FTT-499;minemachine=a mine's first item jump, FTT-499;lumbermachine=a camp's first item jump, FTT-499;elevator=hidden frames;fletcherline=one door, FTT-503" bash unity/tools/final_proof.sh <commit> gallery sinking beltwatch minemachine lumbermachine beltlab elevator sawmillcut garrisonday showplace openingshot gatherspots newmonsters edges-valley stepcard refinersteps herospot fletcherline minesigns > tmp/final-<commit>.log 2>&1
```

   Run it from the repository root. About 25 minutes.
4. Read the result: `grep -E "final:|release:|allowed red|FAIL|never finished|pass side|smoke exit" tmp/final-<commit>.log`.
   - Last line "final: ALL GREEN: ready for the swap": go on to 5.
   - "red and NOT on the allowed list: <scenes>", "smoke was red", a compile error or any other failure: no swap. The scene logs are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide-release/unity/Logs/parade
   - sawmillcut is not on the list. If it is the only red: `PARADE_APP=/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide-release/unity/build/mac-side/Hollowtide.app bash unity/tools/with-lock.sh bash unity/tools/parade.sh sawmillcut` once; green there is accepted (his rule), then rerun step 3 with "sawmillcut=a timing flip that passed on one rerun" added to ALLOWED_REDS, or copy only after the lead decides.
   - The allowed list accepts a whole scene, not one line. For each allowed red, check its log has no FAIL line other than its known one (beltwatch, minemachine, lumbermachine: only the "jumps" lines; elevator: only "no thing riding is ever hidden"; fletcherline: "never finished"). A setup line red (for example "belt to the storehouse: FAIL storehouse -1") blocks the swap.
5. Swap, with his game closed: `bash unity/tools/with-lock.sh bash unity/tools/swap_side.sh`. It checks twice that his game is closed, keeps the current game in unity/build/last-good, copies unity/build/mac-side into unity/build/mac-mono and prints "swap: done, ... sources rules <c>, content <c>".
6. Push: `git -C /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide push origin main` (never force). The pre-push hook runs the whole health check and the safety net tests, then the Codex reviewer; the guided games are off. A refusal names its reason; fix that, do not push around it.

Jump counts per scene to watch (the lead's question): the 29 Nov 01:49 run on 14b54064 had beltwatch 11 (largest 5.00 m), minemachine 9 (0.67 m), lumbermachine 4 (0.69 m), sawmillcut 1 (1.09 m), all in the drawing (the rules moved no item over 0.6 m a tick). World had them.

## What changed in the tools on 29 Nov

- release_build.sh ALLOWED_REDS (fa9ed5c9): "scene=reason;..."; when every red is on it the run counts as passed and the app is copied to mac-side for the swap. Before, any red copied nothing and a swap would have put the old build in his game.
- things_check belt_ports (3459f6b3, FTT-503): a maker may name one entry side per input good its recipes take, never its exit side. make belt-ports-test.
- Guided games off (FTT-506, his call: the tutorial is killed): docs/tools/architecture/guided-off.txt holds the reason; push_heavy.sh (31201071), final_proof.sh (14b54064) and make content-check (1ac0f989) skip them while it exists. Delete the file to turn them back on.
- The lock (bb576ba4, b50b7a60): only Unity runs (builds, smoke, proof scenes, make sim-sync) take turns; every other with-lock call starts at once. A Unity run waits for his game to close whatever the beside-his-game switch says (the Mac froze and restarted at about 01:55 with a proof run beside his open game). A ticket, run file, owner or mutex written before the Mac booted, or naming a process that started after it was written, counts as dead (make lock-check, case 11).
- The commit gate (3804b159): no per commit test suites; owner, drawing and health checks stay. HOLLOWTIDE_TESTS_PER_COMMIT=1 brings them back. The full suites (make sim-test, ui-check, sim-on-live-content, bots-test) run once per batch when the lead calls it; they read the shared tree, so a red may be another session's unfinished file.

## Open

- CLAUDE.md and BRIEF-lead 4d still describe the old routine (stamps per commit, guided games in the push, the lock for tests). Changing CLAUDE.md needs his yes.
- The smoke failure of 01:26 (booted False at 10 s beside his open game, before the restart): not seen with his game closed; the quick build of 00:58 booted. If it comes back with his game closed, mac_smoke.py's 10 s hidden boot is the place to look.
- Screens asked for pictures from the final build: the start menu (Abbey (beginner), The two rifts (advanced), What is this game?, Exit), the What is this game? page, and in the abbey game the top bar plus the hearthfire's card; for cards menu-two-maps and top-bar-materials (commits ab2f4580, e502a808).
- Art's FTT-467 asks for sawmillcut 5 runs out of 5 on a build at or after 6845d5cc, logs to art.
- Four runs from before the lock change wait in unity/.build-queue on the old script (two while_game_closed caffeinate runs, a ui Check test, a live content test); restarting them makes them start at once.
- The web version: the five records need a headless replay proof and a re-stamp of their rules tree before the next web build (same-play.json, approved, not built).
