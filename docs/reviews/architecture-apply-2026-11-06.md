# Applying the architecture review, 6 November 2026

Yassine, 6 Nov 14:10: "Verify and apply the architecture. Make it reversible. And see what from the code review can also be tackled." This file is the plan and the ledger. shift-game-design keeps it.

## Reversible, how

- Nothing starts before the gameplay batch of 6 Nov (sim's first line rule, portal spawn, prebuilt fill, day trickle, economy stage 1 and 2) is built and in front of Yassine. That build gets the tag `before-architecture-2026-11-06` on the commit it was built from.
- Every step below is its own commit (or a short run of commits) with no play change: the message starts with `arch N:` where N is the step number. Reverting a step is `git revert` of those commits; the ledger at the bottom lists every hash per step, so a revert never has to hunt.
- Proof per step, before the commit: `make sim-check` and `make ui-check` green with the same test counts as before, and for any step that touches sim/ or Bridge/, `make replay FILE=...` on three run logs from ~/Library/Logs/hollowtide/runs prints the same hash as before the step (write the three hashes at the top of the step's commit message). A step that changes a hash is a play change and stops until shift-game-design says so.
- Build and launch only on grants, as always. The architecture pass gets one review build at the end, not one per step.

## The seven changes of the architecture page, verified against today's code

Verification is shift-code-review's job first: the page is from 5 Nov 14:50 and the code has moved (loupe, feel layer, road, portal, economy). For each change they confirm the line numbers and sizes, say whether it still holds, and write the acceptance check. Then the owner applies.

| Step | Change | Owner | Code review findings folded in | Order |
|---|---|---|---|---|
| 1 | One reader of content: the Bridge fills the catalog from sim.Content.Tables, the second reader goes | shift-world | 1 (units half size), 34 (stale catalog shadow), 36 (unread keys), 11 (caps from limits) | first, it fixes a visible bug |
| 2 | One trip for one fact: RenderSnapshot.CopyFrom goes, one ToUi for sim answers, event numbers from the sim's constants | shift-world | 7, 8, 9, 10 (AskedCache), 49 (GameMaps), 2 (SimIds), 4 (damage kind names) | second |
| 3 | Placement tool in five: delete the old sim branches, then one class per tool | shift-ui | 14, 15, 16 (UiShotScript out), 56 (one gate), 26 (sides and rotation in one pure file), 28, 29, 46 | parallel with 1 and 2, own folder |
| 4 | Main classes cut: WorldGame's event loop and terrain out, MainBoot's shot script out | shift-world | 17, 57, 60 (LookChecks), 23, 24, 30, 32 | after 2 |
| 5 | One idea of direction: a single sides and rotation file | shift-ui for the UI side, shift-sim confirms the sim's Sides is the reference | 26 | inside step 3 |
| 6 | Cut World into parts with plugs: Fighting, Building, Factory, Base and map, each a part with small interfaces | shift-sim | 19 (Do methods), 21 (RealSim past State), 22 (RockOr), 31 (node kind to item), 33 (one Rich fixture), 42 (prices from content in tests), 13 (SimOptions.Clone), 12 (tutorial counter), 38, 47 | last, biggest, after the gameplay batch and the sweep tuning |
| 7 | Names leave the kit: damage kinds, camera words and feel hook words move to tables the game fills | shift-sim (damage kinds), shift-world (camera, hooks), shift-feel (53 asmdef, 54 Extractor on Worksite) | 38, 53, 54, 55 (loupe camera to World) | with 4 and 6 |

Not touched by this pass, they change play or are a product call: 3 (stamp material), 5 (hero arrows half speed, a play change: Yassine decides), 25 (odd map sizes, a content check instead), 43 (delete StubSim and shrink FakeGame: after the pass), 45 (old Godot and showcase code: shift-game-design after the jam).

Fletcher removal (content 2b52c05) rides with the pass: Bot.Generic.cs, Bot.Relocate.cs (shift-sim), BarKeyMap.cs, UiCatalog.cs (shift-ui), WorldGame.cs (shift-world) drop the name.

## Ledger (filled as steps land)

| Step | Commits | Tests before, after | Replay hashes unchanged | Date |
|---|---|---|---|---|
