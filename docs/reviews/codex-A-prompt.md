# Codex review A: the pure simulation

Prompt for the codex-review skill, run on the repo at /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide. Written 4 Nov night by shift-game-design, kept here since the scratch copy was lost in the 5 Nov crash.

Review run A of three for the Hollowtide game jam repo. Scope: the pure C# simulation under sim/Core and sim/Game (plus sim-tests) against the design in docs/DESIGN.md (the decisions log at the top first, then sections 1 to 8 and 11b) and the contract in docs/CONTRACT.md (sections 3, 4, 5 and 5t). There is no base branch; review the whole of sim/ as it stands on main. Note the sim is mid-rework on 5 Nov: one tile for everything built (CONTRACT 5t), core levels, belts that flow from the giver to the taker; judge the code against those decisions, not the older metre rules.

Look for: rules in the code that disagree with the design; player-reachable states the code does not handle (a belt removed under a running fork, a merge removed with items crossing it, a hero dying mid-unload, a wreck rebuilt while enemies stand on it, a tower frozen while switching ammo, a rift closed mid-wave, a map with no gap, a wall edge destroyed under a gate, the core levelling up while a belt feeds it, a locked building left standing after a restart at a lower level); determinism risks (iteration over unordered collections, floats from time, static state, dictionary order); allocation in the tick; places where a command's Check and Apply can disagree.

Report concrete findings with file and line, ranked by how likely a player meets them, each with the one-line fix. Plain language, no em dashes.
