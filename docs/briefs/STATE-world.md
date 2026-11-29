# STATE-world (feed-the-towers-world), 29 Nov 2026 night, stopped on the lead's call

Landed lately: FTT-405 no building hides a belt item (Hide gone, 128a0733); FTT-482 sawmill double plank (a choreographed piece goes the frame its belt item appears, fe2d42a2; MakerPass.BothFrames, PlantStay proves it red); FTT-489 refiner steps use their own <row oak>_<step> line models (a0ee3f68, ArtTable repaired ca3b4c09, refinersteps 16 of 16 green); FTT-469 bobbing arrow over the hero at the first tutorial step (38fcf136, scene herospot green); content audit: ArtTable names and models must have the same row count (b876254e); lumbermachine and minemachine set up beside a node with a storehouse on a belt (23537fd7).

Waiting on the next proof batch (all on tmp/proof-batch.txt):
- FTT-499 beltwatch 41a2ea9e: near a junction or overflow the step check allows the rules' router glide (0.6 m a tick, two ticks a frame at x3). 9 of the 11 jumps on 14b54064 were that glide at one overflow. Expect them gone.
- FTT-499 mine and camp 9598c356: on a full belt the rules' hold time runs out while the item waits for room, it then leaves with share -1 and no hold listed (core, 29 Nov). A gatherer's drawn piece now keeps its own clock (Work / HandSeconds) in HandAt, so it sits at the tile at ItemOut. Expect no 0.67 m pop in minemachine and lumbermachine.
- FTT-508 mine icon: row word showsNode (mine), WorldGame.WorkSigns.cs draws a board with the item icon of the rules' work node (NodeItem), follows a node change; one icon material maker shared with the filter (ItemPicture). Scene minesigns: a mine beside each ore kind, icon equals the first item the rules gathered there, two kinds differ, pictures in Logs/minesigns. Not tested: a mine moving to another node kind.

OPEN (handed to the lead)
- beltwatch 14b54064, not yet read: a fish 7.6 m beside the fishery (11.9, 12.5) and two wood jumps by the lumber camp (-7.9, -3.5) 1.6 m and (-6.5, -2.4) 0.75 m: new items with no held piece drawn before them. Read again after the batch.
- FTT-384 elevator: the hidden-frame reason is named by the scene's skip counters (SkipNoElevator, SkipNoLook, SkipNoBatch); read the next elevator log and fix that one. If riders are still on at the end, send core the exact tile.
- FTT-409 junction look: not a wiring fault (the table points to Art/Feel/belts/belt_junction.glb); art restyled the lid (df1f4486).
- FTT-438 beltwatch-short (a986027a): the lead lands it when a batch shows the seconds.
- Owed: docs/flow.d2 and make flow for the new scenes (beltwatch, elevator, GatherMachines, refinersteps, herospot, minesigns); old: two dark poles in 1-rope-out-east, FTT-246 heavy_runner icon, FTT-291 and 292 frame times. The old two-lane refiner models are unused; art retires them.

Gotchas
- Commit by explicit path, one owner per commit (content and world files in one commit are refused); card key first. Facts golden: bash docs/tools/architecture/facts_of_index.sh <your paths>. A commit may be refused "for now" by the live-test queue or blocked by .git/index.lock of another session's live commit: retry in a loop, never delete the lock; check with git log that it landed.
- Builds compile a clean copy of a commit: only committed code reaches a proof. make compile-light refuses while a build holds the lock.
- The step check (MakerPass.StepWatch) matches each drawn piece to the nearest piece of the frame before: a new item with nothing near it reads as a jump. Read the "step jump" lines and the JUMP lines (nearest building, belt tile) before blaming the drawing. The rules' own step test (0.6 m a tick) is the authority on rules moves.
- The board refuses picture paths outside ~/workspace or ~/Desktop: copy into tmp/world-shots first. Claim hands back cards in queue order; setting a refined card to progress takes it.
- sim/ and Bridge/Sim come only from core through a sync. Use python3 for file edits. No apostrophes in parade.sh rows.
