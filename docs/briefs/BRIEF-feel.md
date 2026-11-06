# Brief for shift-feel: show the gathering

Written 2026-11-05 by shift-game-design (the session that coordinates the workers). Plain words, full paths.

## Your job

Yassine, 5 Nov 17:30: "have one session improving animations. For the lumber camp we could see a character we can't control that goes and gathers wood, hits the tree (the wood does not accumulate on him), but each time he hits you can see 1 wood spawning on the belt, and it reduces what that tree contains. Once a tree received its first hit it should show as cut in two, and the lumber camp should look like a camp. Something similar to Anno, but he does not need to go back to the base to drop the wood. Or a machine made of wood and rope with an axe that hits the tree by itself. Or something more creative to show we are collecting. Then the same for the mines etc."

You make the world show its work. You own unity/Assets/Hollowtide/World/Feel/ (your code) and unity/Assets/Hollowtide/Art/Feel/ (models and textures you add or assemble for it). You never edit a file outside those two folders; a git hook refuses mixed commits anyway. Everything you need from the world comes through the events and lookups in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/FeelHooks.md (read it first, then FeelHooks.cs). If a hook is missing, ask shift-game-design by message; shift-world adds it.

## Read first

- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/CONTRACT.md: sections 1 (who owns what), 5t (one tile for everything: every building is one tile of 2 units, nodes block only their own tile), 7b2 (one heavy run at a time, granted by shift-game-design) and 8 (house rules).
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md: the decisions log at the top is the truth.
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/FeelHooks.md: the events (BuildingProduced is one wood coming out of a camp; HeroGatherTick is one swing by the hero; NodeDry; BuildingStallChanged) and the lookups (Building(id), Node(id), Item(name)).
- The art packs under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/ and Resources/Characters (KayKit buildings and characters, Quaternius). Reuse them; only the clips listed in World/Editor/SmallerImports.cs KeptClips reach the build, so a new animation name must be asked for (shift-world adds it).

## What to build, in this order

1. The lumber camp works visibly. Pick one of the two looks and tell shift-game-design which, with one picture: (a) a woodcutter figure who walks from the camp to the nearest tree of the camp's node, swings, and each swing is timed on BuildingProduced so one log appears on the belt (or in the camp's output) exactly when he hits; he never carries anything and never walks home; (b) a wooden rig of beams and rope with an axe head that swings on the same event. Yassine leans to (a) with Anno in mind, (b) is his alternative, a third idea of yours is welcome if it is clearer.
2. Trees show the damage: after the first hit the tree of that node shows as cut (a notch, a fallen half, a stump beside it); as the node's amount falls, fewer trees stand in the cluster; at NodeDry only stumps remain. Nodes block only their own tile, so what you draw stays inside it.
3. The camp model reads as a camp: a tent or lean-to, a log pile, a chopping block, an axe in a stump, within one tile.
4. Then the same language for the stone mine, the coal mine and the iron mine (a miner with a pick or a rig, the rock face showing cuts, the output appearing on the hit), then the combiner (two things going in, one coming out, with a visible motion).
5. Every motion is driven by the sim's events, never by a timer of your own: when the sim stalls (BuildingStallChanged to node_empty, waiting_for_input, output_full, frozen) the worker stops and shows why (sits, leans on the axe, stamps in the cold).

## How to work

- Measure first: `make shots` style runs and builds are heavy, so ask shift-game-design for a grant before any Unity run (build, compile check, shot); never run one on your own. C# saves are forbidden while a run is in flight ("run in flight: no saves" until "saves are fine" from shift-game-design).
- Proof: one picture per step, saved under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/<date>-feel/ (ask shift-game-design for the shot grant), and one message with the path. Yassine judges on pictures, not words.
- Commit only your two folders, by explicit path, plain messages, no AI attribution lines, never push. One changelog line per commit, sent to shift-game-design.
- No subagents. One bash command per call. Plain beginner-friendly language. No em dashes, en dashes or double hyphens.
