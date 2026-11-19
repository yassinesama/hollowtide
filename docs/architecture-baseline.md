# Refactor baseline and step log

Kept by shift-audit. One line per step: what changed, what the checks said. Newest at the bottom.

## Status dashboard

- Frozen commit the refactor starts from: 9fb8c041 (19 Nov 2026)
- Rules test suite before any change: 1,258 tests, 1,248 pass, 8 red, 24 min 42 s on a busy Mac
- Rules test suite now: 1,195 tests, all pass but the Range start time when the Mac is busy, 1 min 45 s
- Lines of rules code the tests run: 89.2% (Core 94%, Game 85%, View 90%); the gaps are the test bot, not the game
- Safety net (Suite=Regression): 70 tests, golden files in sim-tests/fixtures/refactor-net
- Drawing and bridge safety net: docs/tools/architecture/golden/world-facts.txt, 1,123 lines
- Targets: 24 checks, see `make health-why`; ceiling in docs/architecture-target-counts.json
- Unity proof scenes baseline: docs/baselines/world-2026-11-19.txt (written by shift-world)
- Set aside, not deleted: see retired/README.md

Known reds inherited (not regressions)
- The Range takes about 1.9 s to start (RangeTests, red only when the Mac is busy)
- Four speed tests go red under coverage or load (CrowdCost, HunterCost, RoadCost, Range start)

Open questions
- Does the Endless button go with its map (equilibrium): ???
- Does the Replays row of the menu stay: ???

## Steps

- Step 0 (16f2b887, 75b46f2d, f9c2416d): safety net, targets, `make health`, the commit and push gates. No game code changed.
- Step 1 (0ccf86b2): recorded nights set aside (444 files, 48 tests). Tests no longer write into tracked folders. Suite 1,195 tests.
- Step 2: the rules tests read the frozen content by default (target B10 green); `make sim-on-live-content` runs them on the live folder. The abbey ramp test reads the ramp's width from the ramp line (the map no longer writes "width").
- Step 3: seven maps set aside (gen-1 to gen-5, testbed, barracks) with their play targets and menu entries; the map generator no longer writes them. Kept: abbey, valley, range, mountain hold, the three guided maps, the five test arenas (the Unity proof scenes run on them), first (the default map in about 25 places) and equilibrium (Endless, his call pending). Content audit passes, game code compiles, special cases record lost exactly one line (the barracks menu entry).
- Step 4: the Campaign button and mode are gone (menu plan, start menu, bridge, map constant, menu test); New game on the old save screen starts the abbey. The game title is one content field (words.json game.title, Feed the Towers), read by the menu, the loading screen, the first question and the window title (target B14 green). Standing build grant taught to with-lock. ui-compile 0 errors, ui-check 623 pass, compile-check 0 errors, content audit passes. Not yet seen in a Unity run.
- Unity proof after step 4 (side build, his game closed): quick smoke 8 checks 0 failed; rockcells 0 off; range all ok but the known start time red (63 lanes since content 9fb8c041, 245 posed bodies each its own monster); enemykinds 20 kinds, only the known colossus feet red, so the bone clogger and drakeling are clickable, barred and leave a body. Same as shift-world's baseline. Numbers kept in docs/baselines/audit-step4-2026-11-19.txt.
