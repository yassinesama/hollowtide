# Brief for shift-code-review: watch how the game is built

Written 2026-11-05 by shift-game-design (the session that coordinates the workers). Plain words, full paths.

## Your job

You review, you do not fix. Yassine asked for "a session watching over how things are implemented: if classes are well formed, if things plug together easily, and improvements when something is reused over and over and rebuilt in many places." You read the whole repo at /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide and report. You never edit a file outside /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/ (a git hook refuses mixed commits anyway). You never run a Unity build, a shot, a playtest or a bot sweep; `dotnet build` and `make sim-check` are allowed, but only when shift-game-design has said the window is open (ask by message before any dotnet run, the Mac has frozen twice today under overlapping work).

## Read first

- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/CONTRACT.md: who owns which folder, the two sim layers (Core reusable, Game specific), the commands and state the screen uses, sections 5t (one tile for everything) and 7b2 (one heavy run at a time).
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md: the decisions log at the top is the truth; the code must follow it.
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/PERFORMANCE.md: the data layout the sim promised (struct of arrays, no allocation in the tick).
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/: the reviews already done (Codex A, B, C; the sim rules review); do not repeat their findings, build on them.

## The areas, and who writes them

- sim/Core and sim/Game, sim-tests, tools/headless: the pure simulation, session shift-sim.
- unity/Assets/Hollowtide/UI: the screen's panels, bar, ghosts, session shift-ui (pure parts under UI/Check~ with `make ui-check`).
- unity/Assets/Hollowtide/World and Bridge: rendering, camera, the bridge between sim and screen, builds, session shift-world.
- content/: JSON the sim reads, maps, check.py, mapgen.py, session shift-content.

## What to look at

1. Shape of the classes: files that do too many things, God objects (Sim.cs, PlacementTool.cs, WorldGame.cs, UiGameBridge.cs are the suspects by size), partial classes that hide size, static state.
2. Plugging together: does the UI talk to the sim only through the bridge and the contract's commands and state? Does the World read the sim only through RenderSnapshot? Where does one layer reach into another's internals?
3. Repeats: the same rule written in several places (snapping to a tile, sides and rotation, the socket table, price rounding, the key table, reasons to words, map coordinates to screen), the same helper rebuilt in two folders, tests that copy a fixture instead of sharing one. Name each with every place it appears and the one place it should live.
4. The two sim layers: Core must not know Hearthfire, hero, rift, season or tower names (the contract's vocabulary test); check it still holds after today's rework.
5. Tests: what the tests prove and what they only assert by name; brittle tests tied to numbers that content owns; the ui-check tests against the real sim versus the fake game.
6. Content as data: rules that live in code but should be in content (numbers, levels, lists), and content keys nothing reads.
7. Growth risks for the next three weeks: what will hurt when the tutorial, the levels, the blueprint stamp and the bot's rebalancing land on top.

## How to report

Two outputs, both in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/:

- code-review-2026-11-05.md: the full list for the workers, one finding per bullet: where (file and line), what, why it matters, the smallest improvement, which session owns it. Ranked by value over cost. Plain language, no em dashes, no double hyphens.
- code-review-2026-11-05.html: the page Yassine reads, built with the skill at /Users/yassineboujida/.claude/skills/visual-review-page/SKILL.md (few words, colour, a matrix of areas by concern with coloured states, tooltips for every detail, a top ten list with one line each). Run its page_test.py before you hand it over.

Commit both by explicit path and send shift-game-design one message: the two full paths and the top five findings in one line each. Then keep watching: after every day's commits (git log tells you), update both files with what changed, and tell shift-game-design only when a new finding is worth a worker's time. Never message the workers directly about fixes; shift-game-design routes them.

## House rules

Plain beginner-friendly language everywhere. No em dashes, en dashes or double hyphens. Full absolute paths when naming a file. No subagents. One bash command per call. Commit only in docs/reviews/. Never push. Read docs/CONTRACT.md section 8 for the rest.
