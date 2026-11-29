# STATE-art2 (feed-the-towers-art2), 29 Nov 2026

Stopped 29 Nov on his call (workers finish their open cards, then the lead works alone). Every card below is landed and in review; pictures wait for the next batch of proof scenes (gatherspots, keyslist, worksline).

## Card FTT-509 ghost-line-to-node (29 Nov, in review, look)
- Rules: Result.WorksAt and WorksItem (sim/Game/Sim.WorksNode.cs) carry the node DoPlaceBuilding's spot check chose (spot.NodeSlot, via Sim.placingNode, read once by FillWorksNode in DoPlaceBuildingCommand). WorksNodeTests: the check's node is the node the placed building works.
- Screens: GatherSpotPlan.WorksLine passes the rules' answer on; PlacementTool.MarkWorksNode draws the line (ghost.Bar); HollowtideUI.WorksIcon.cs puts the item picture on a disc over the node. WorksLineTests (ui-check, real rules). Bridge: RealSim.ToUi maps the two fields.
- Same card: the mine "4 / 30 rocks" fix, Sim.NodesNeeded skips World.Unlimited kinds (UnlimitedRockNeedsTests). A camp still needs 4 trees.
- Proof scene worksline (maps/abbey, copper and silver 7 m apart). Not run yet.
- A new Result field reaches Unity only after `make sim-sync`: add the bridge line after the sync, else Unity stops compiling.

## Card FTT-485 shortcuts-list (29 Nov, in review, look)
- KeyList.cs builds the Keys card rows from the one key table (BarKeyMap, BarGroups, CardKeyPlan); KeysPanel.cs lays them out; pause menu entry Keys. KeyListTests checks each key section by section (L is the lumber camp on the bar and the gate on a card). RepoContent.cs is the shared live content loader for screen tests. Proof scene keyslist.

## Card FTT-488 upgrade-shows-rate (29 Nov, in review, look)
- LadderPlan.RateGains and BeltCardPlan (Top, SpeedLine, NextTail) show now and next per minute; the figures are the rules' (ItemRate.NextRatedMadePerMinute, World.BeltTopRate) handed over in UiGameBridge (StatsInto, FillLoaded fills catalog.beltTop). Test UpgradeRateTests.

## Cards FTT-480 gather-place-help and FTT-484 rotate-hint (28 to 29 Nov, in review)
- GatherSpotPlan lights the spots round the pointer the rules accept (9 by 9 window, each the rules' own check); refusal words not_a_node and on_node live in content/words.json "reasons" (ReasonWords.HandContent). Proof scene gatherspots.
- RotateHint: "R to rotate" over the ghost of a building that turns; the key is BarKeyMap.RotateKey.


## Card FTT-373 belt-port-check (28 Nov, in review)
- things_check.py belt_ports (need word in things.schema.json for buildings); pack.py recipe step 3, a throwaway_refiner with depth 1.5, must be refused. shift-audit agreed; its untracked content_problems.py and content_gate.sh are not mine.

## Card FTT-460 trap-pay-dead (28 Nov, in review)
- PayTrap (sim/Game/Sim.Traps.cs) is the one Pay for traps; DoPlaceTrap keeps its pre rules 37 path for old games. Sim.Traps.cs has #nullable enable; B16 ceiling 22309.

## Card FTT-457 money-traps-walls (28 Nov, in review)
- sim-tests/Coverage/Money/MoneyWallsTests.cs: walls (not retired, not gates), gates (BeltsCross) and traps, one Theory each, plus a count test. Money.cs holds the shared checks (Plentiful, Expect with a signed share, TakeDown, Report) for both matrices.
- A gate's piece price is its whole cost times 1 / its width; WallMaking finds the wall a gate is made from. New test files under sim-tests need a line in docs/design/rules-parts.json (committed first, design area).

## Card FTT-454 money-matrix (28 Nov, in review)
- sim-tests/Coverage/Money/MoneyMatrixTests.cs: a Theory over every kind of BuildingMatrixTests.Kinds (22), plus a count test. Expected pile moves come from the row (Cost, Tiers) and Cost.Charge (rounded up per item); a pile of 2000 of each item keeps wood paid as wood.
- BuildingMatrixTests: New, Kinds, EmptyPile, GivePrice, Spot, B, Finish are internal; NewFor(name, out kind) picks the abbey for a gatherer whose node the first map lacks.
- Traps and walls: FTT-457.

## Card FTT-449 test-history (28 Nov, in review)
- tmp/test-history.sqlite, two tables: runs (family, source unique, at, seconds, commit, dirty, who) and results (one row per test). Only docs/tools/test_history/store.py opens it. The same source read twice adds nothing.
- Readers (docs/tools/test_history/readers.py): trx through tools/test_times/trx_run.py results() (the one trx reader), bot ok/FAIL lines, parade check lines, dotnet console "Failed" lines (gate logs).
- Hooks: Makefile tested_trx <family>,<command with $(TRX_TO)> wraps sim-test, sim-fast, sim-on-live-content, ui-check; bots-test tees into a run folder and records it. Family names must not contain a comma.
- Not hooked: proof scenes and the commit gate; their logs (unity/Logs/parade, tmp/*-test-stamps) are swept by make test-history. The gate's sim and ui logs give failures only; --logger trx in tests_stamp.sh would fix that (shift-audit's file).
- Who: TEST_WHO, else the board card whose convo is this CLAUDE_CODE_SESSION_ID, else the login name.


## Card FTT-402 refiner-rich-look (27 Nov, in review, look)
- His rule (through the lead): a refiner is ONE belt wide; only one entry tile and one exit tile connect, straight across; everything else is decoration and must not read as belt. Ballista quality (oak kit, many details, moving parts that show the work), his sawmill pictures as the reference (docs/art/reference/his-sawmill-reference-a and -b).
- Footprint fixed with the lead, map and world: 1 tile across the belt, 2 along it; x -0.5..0.5, z -1..1; in at (0, 0.24, 1) north, out at (0, 0.24, -1) south. The band, beams and height are a straight belt's, so the belts north and south meet it flush. The side yard (west) and the pulley or cam (east) hang over the sides as look only.
- Builder: docs/art/refiners/build_line.py. Its header is the contract (footprint, path, parts, MOVES per kind with each moving part's motion). Export and pictures: docs/art/refiners/line_headless.py (`-- sawmill mason forge combiner`, LINE_OUT=<folder> required for the export, LINE_PICS_ONLY=1 for pictures only).
- Files: unity/Assets/Hollowtide/Art/Feel/refiners/<kind>_line.glb, _plank, _stone, _iron (16 files, kind = sawmill, mason, forge, combiner). Their .meta files are committed (a2797a12). His yes for the look came 28 Nov through the lead; world was told the same day to draw them. Until world switches, nothing draws them: world's look rows still point at the two-lane _lanes models (FTT-372 must move to the _line files and the 1 by 2 footprint; map and content must agree on the footprint).
- Every kind shares cabin(): a west wall (log, stone, brick or plank), an open east side on posts so the work is seen, two framed belt mouths (posts, lintel, brass arrow), a plank roof whose colours tell the kinds apart (sawmill wood, mason slate, forge clay, arrow maker straw) in the wood and plank steps. Stone footing from the stone step, iron straps on the iron step.
- Moving parts: sawmill _blade, _carriage, _slab, _pulley, _dust; mason _stamp, _rocker, _grind, _chips; forge _fire, _hammer, _cam, _bellows, _smoke, _sparks; arrow maker _press, _handle (child of the press), _feather, _tip_<stone|iron|fire|stun>. Every kind has _frame and _tread (2 m band, V 0 to 2).
- Pictures (not in git): docs/playtest/2026-11-27-refiner-line, per kind _game (play camera beside his picture), _sides (four sides, south and north square to the belt), _steps.
- The two-lane models of FTT-396 (*_lanes.glb) are still in the folder and still what the game draws; retire them once world draws the _line ones.

## Card FTT-409 junction-look (27 Nov, in review, look)
- His picture docs/art/reference/his-mine-junction-reference-2026-11-27.png: a raised box on four corner posts, arrows on its lid (red in, blue out), the belt open under it at belt height on every side, so items ride through and never vanish.
- docs/art/belts/junction_box.py is exec'd after build_belts.py and build_belt_blocks.py and replaces build_junction, build_overflow, gate and filt. docs/art/belts/junction_box_headless.py loads belt_steps.py (STEPS_SHOTS=none), writes the files (JB_OUT=<folder>) and the pictures (docs/playtest/2026-11-27-junction-box). Files: Art/Feel/belts/belt_junction and belt_overflow in four steps, Art/Feel/wood-set/belt_gate and belt_filter (wood only, as before).
- Every node name is the same as before (checked by comparing the glb node lists), so world draws them with no change. Moved joints: gate _bar hinge (-0.5, 0.6, -0.56) at the south mouth, lamps (-0.38, 0.91, -0.38); filter _arrow (0, 0.93, -0.05) on the lid, _picture (0, 1.14, 0.39). Passage open from 0.24 to 0.8, posts at +-0.455.
- belt_steps.py still holds the old build_junction for its own sheets; anyone re-running belt_steps.py with STEPS_EXPORT writes the OLD junction back into the plank, stone and iron files. Run junction_box_headless.py after it, or move the box into build_belts.py (its owner's call).

## Tools
- docs/art/search_polypizza.py <words>: lists CC0 models on Poly Pizza (id, title, author). docs/art/fetch_polypizza.py downloads them (CC0 only) into vendor/ outside the repo. kenney.nl refuses scripted downloads (403).
- docs/art/refiners/parts_sheet.py: free parts side by side (PARTS_FIT=1 scales each to 1 m). inspect_part.py: one model's meshes and four sides.
- The free sheds, fences and logs from Poly Pizza did not match the oak look; the lines are all oak kit.

## Gotchas
- build_levels.py (loaded by every wood-set headless script) sets a global PICS; name a pictures folder something else.
- In the pictures, a turn about game z is a turn about Blender -y (the forge hammer and the mason rocker use -angle on rotation_euler.y), a turn about game x is about Blender -x.
- An item is at most 0.42 tall (top 0.66) and 0.25 to each side of the line: every tool rests above 0.66 and side tools stay outside 0.25.
- The Blender MCP (live Blender) was not running; everything here runs headless with Blender -b.
