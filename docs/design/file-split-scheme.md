# How files split, so several sessions can work at once

Status: PROPOSED by shift-game-design on 27 Nov 2026, for cards FTT-411 (core), FTT-412 (bots), FTT-413 (world) and the small files check. The max sizes and the exception list wait for his yes on the question card file-size-max.

His words (27 Nov, through the lead): "any bottleneck responsible lead, like core or map, get them to refactor whatever files are too big and could be split so edited in concurrency. And/or have a way for them to work on the same files if necessary." Then: "the way they split can be designed with design". Then: "a max size per file, with exceptions, but they should be deserved and discussed".

## Why sessions queue today (measured 27 Nov)

- All sessions share one folder of the code (one checkout). A commit takes a whole file. So two sessions can never write the same file at the same moment: the first commit would carry the other's half done lines. The board holds a card back for exactly that reason.
- The rules files are the real queue: three or four sessions (core, core2, fight, bots) write World.Structures.cs, Content.cs and the two big bot test files.
- The content tables are a different case: buildings.json, enemies.json and abbey.json are written almost only by the map session, Looks.json almost only by the world session. There the queue is the one worker, not the file. Cutting the file frees nobody.
- Some cards name a whole folder in their touches (FTT-412 names tools/headless/, FTT-413 names the whole Resources/World folder). A folder holds back every card on any file in it. That makes a queue with no shared file at all.

## The rules for every file, old or new

1. **One topic per file, and the name says it.** A file holds one thing or one rule (World.Elevator.cs, Parade.BeltLab.cs). If its topic does not fit in two or three words, it holds two topics. No catch-all names: Structures, Misc, Helpers, New, a date or a round (Nov4Tests, Review2Tests).
2. **New work is a new file.** A card that adds a rule, a reader, a scene or a family of tests writes its own partial file (a partial file is one class written across several files). It does not add to a big file. This is why the Parade scenes never queue.
3. **The same topic has the same word on every floor.** content/enemies.json is read by Content.Enemies.cs and drawn from the enemies section of the look table. The elevator is World.Elevator.cs, BeltElevatorTests.cs, Parade.Elevator.cs. Anyone finds a thing's parts by its word.
4. **No list that every new file must be added to.** Such a line becomes the next hot spot. A new file shows up by itself (found by its name or its type), as the Parade scenes and the per game resets already do. A list stays by hand only when the order matters (the order the content tables are read in).
5. **A split only moves lines.** Whole methods move, nothing is renamed, nothing is fixed on the way. One commit per file that is split, "no behaviour change" in the message, goldens and test count the same. The old big file is emptied and removed (set aside with retire.py if needed), not left as a catch-all that fills again.
6. **Before making a file, look for the topic's file.** World already has 70 topic files. A method goes to the file of its topic when one exists (wall methods beside World.WallGaps.cs and World.WallPlan.cs), so a topic never gets a twin.
7. **A card's touches name files, not folders.** A folder only when the card makes that folder. After a split, the lead points the open cards at the new small files.
8. **The same file when it cannot be avoided: one writer, the other hands its lines over.** The session that holds the file stays the only writer. The second session writes its piece in a new file of its own, or sends the exact lines to the holder, who puts them in and commits. This is the helper way of 27 Nov, used between workers. For a content row: the map session writes every row; another session sends it the row.

## Each hot file

Line numbers are of 27 Nov. The owner moves the borders where the code says so; the rules above decide.

### sim/Core/World.Structures.cs (1101 lines, 43 commits in 4 days; core, core2, fight) : split now, by topic, then removed

| lines today | what it is | goes to |
|---|---|---|
| 35 to 191, 374 to 387 | may a building stand here, and why not (InReachAt, CheckBuilding, CheckMove) | World.PlaceCheck.cs |
| 192 to 305, 388 to 401 | putting it down and moving it (AddBuilding, MoveBuilding) | World.PlaceAdd.cs |
| 306 to 373 | deposits and mines on a node | World.Deposits.cs, or World.OnNode.cs if it is the same topic |
| 405 to 431, 459 to 493, 532 to 552 | walls: check, price, repair, add, swap | World.Walls.cs |
| 432 to 458 | upgrade steps of a building (TierCount, TierOf, NextTier) | World.Tiers.cs |
| 494 to 531 | FillTower | World.Towers.cs (exists) |
| 553 to 691 | removing and rebuilding | World.Remove.cs |
| 692 to 801 | what is worked out again when something is built or falls (StructureChanged, RampCells) | World.Changed.cs |
| 802 to 896 | resource nodes (NodeHolds, Blocks, TakeDownNode) | World.Nodes.cs |
| 897 to 1064 | groves | World.Groves.cs |
| 1065 to 1076 | what a building takes in and gives out | World.Sockets.cs (exists) |
| 1077 to the end | small geometry helpers | World.Geometry.cs |

### sim/Game/Content.cs (1209 lines, 26 commits; core, core2, fight) : split now, one reader file per content table

The file is named after the table it reads: Content.Enemies.cs reads content/enemies.json. A feature that adds its own fields to a row keeps its own small file, as today (Content.Garrison.cs, Content.OnNode.cs). Each field of GameContent moves beside the reader that fills it.

| stays or goes | what |
|---|---|
| Content.cs | ContentSet, ContentException, Build (the order the tables are read in, the one list kept by hand) |
| Content.Items.cs | ReadItemsAndNodes, Recipes, ItemsOf, CostOf |
| Content.Enemies.cs | ReadEnemies, LinkEnemies, ReadTakes, Target, Behaviour |
| Content.Buildings.cs | ReadBuildings, ReadBuilding, ReadRole, ReadHearthfire, Sockets, SideBits |
| Content.Belts.cs | BeltRowOf, ReadBeltRow |
| Content.Walls.cs | ReadWalls, ReadTrap, ReadWallKindScales |
| Content.Towers.cs | ReadTiers, ReadTowerFeeds, Feed, ReadEffectNumbers, Effect, Vs, Damage, MaterialOf |
| Content.Waves.cs | ReadMapWaves, ReadNightRow, ReadNights, WaveRow |
| Content.Limits.cs, Content.Tech.cs, Content.Units.cs, Content.Hero.cs, Content.Seasons.cs, Content.Advice.cs | the small tables, one each (a file of 30 lines is fine) |
| Content.Json.cs | the small reading helpers (class J, Len) |

### tools/headless/BotTests.Fight.cs (1445 lines, 49 commits) and BotTests.Economy.cs (1357 lines, 41 commits; bots, fight, core) : split now, by the family written in each test's name

Every bot test's name starts with its family ("need:damage ...", "cover ...", "economy ..."). The family is the file. So everyone knows where a test lives, and a new family is a new file.

| family in the name (lines today) | file |
|---|---|
| need:damage (425 in Fight, 118 in Economy) | BotTests.Need.Damage.cs, in two files if it passes the max (bots choose the cut) |
| need:walls, need:rebuild, need:repair, need:reinforce (221) | BotTests.Need.Walls.cs |
| need:upgrade (58) | BotTests.Need.Upgrade.cs |
| need:planks, need:stone, need:supply, need:grow (209) | BotTests.Need.Supply.cs |
| need:income (121) | BotTests.Need.Income.cs |
| cover (256) | BotTests.Cover.cs |
| hero (203) | BotTests.Hero.Fight.cs (BotTests.Hero.cs exists and is near the max) |
| night (141) | BotTests.Night.cs |
| aim, fire, lines, gate, build, line (224) | BotTests.Aim.cs for aim, fire, lines, gate; BotTests.Build.cs for build and line |
| economy (468) | BotTests.Economy.cs keeps only these; cut in two if it passes the max |
| optimise (220) | BotTests.Optimise.cs |
| facts (94) | BotTests.Facts.cs |

The hot line that would remain: BotTests.cs line 163 joins the lists by hand (SharedTests.Concat(EconomyTests).Concat(FightTests)...). Replace it once with "every list in this class whose name ends in Tests, in name order", so a new file needs no line anywhere else. Proof: the same number of tests before and after.

The rules tests under sim-tests/ are already one class per topic and found by themselves. Their four big old files (TileTests, GuidedStartTests, Review2Tests, Nov4Tests) are not hot; they split when a card next works in them.

### unity/Assets/Hollowtide/World/Feel/MakerPass.cs (869 lines, 21 commits; world) : split now, by what the code does, never by machine

The rule "no kind name in code" holds for file names too: a file per behaviour word of the look row, not a file per machine. Four such files exist (Choreo, Gather, Lanes, Rod).

| lines today | what | goes to |
|---|---|---|
| 20 to 260 | the Piece and Maker classes, the start, Show, Clear | MakerPass.cs |
| 255 to 426 | tool motion from the row words (ToolParts, ToolSpins, ToolTip, ToolMotion) | MakerPass.Tools.cs |
| 427 to 461 | the step watch used by proof scenes | MakerPass.StepWatch.cs |
| 462 to 636, 795 to the end | pieces on their way (Set, Base, LaneOf, SideOf, NoteMade, AtWork) | MakerPass.Pieces.cs |
| 637 to 794 | the log halves (HalfLogMesh, LogWidth) | MakerPass.Logs.cs |

### unity/Assets/Hollowtide/World/Resources/World/Looks.json (33 KB, 36 commits; world) : may split by section, last, and only if two sessions need it at once

It is under the max for a table and has one writer, so the split frees someone only when the world session and its helper both need it. If done: one file per section in a folder Looks/, named as the content tables are (enemies, buildings, walls, units, items, shots, belts, effects), read by the one LookTable (it joins the files and refuses a section found twice). The eight Python tools that read Looks.json by its path (audit.py, things_check.py, health.py, data_model.py, pack.py, world_facts.py, build_elevator.py, build_gatherers.py) go through one shared loader in the same pass, never eight repairs. Skip it if the deadline presses.

### content/buildings.json (31 KB, 37 commits) and content/enemies.json (26 KB, 24 commits; map) : stay whole until the jam is sent

- One session writes them (map). The queue is that worker, so a split gives nothing today.
- Inside the table each thing already has its one row.
- About 50 Python tools, the rules, the game's content door, the live numbers file and the frozen test copy all take a table by its file name. Cutting it 4 days before the deadline risks the game.
- What helps instead: tiny number edits are done by the lead itself (already his rule); another session that needs a row sends it to map (rule 8); map gets a helper for its calculators and tests, which are other files.
- After the jam, if the game goes on: one file per thing (its rules row, its look row, its sounds and its words together, the folder that make thing-export already writes), with one loader for Python and one for C#. Then a new thing is a new file and nothing queues. Not before.

### content/maps/abbey.json (69 KB, 27 commits; map, sometimes fight) : stays whole; it is written by its maker

Nobody edits it by hand: content/safe_map.py builds it from the ground design, the wave design (content/maps/abbey-waves-design.json) and content/night_rows.py. It holds two things that change for different reasons, the ground and the nights. After the jam the nights can get their own file (the live numbers file already ships them apart). Until then: one writer at a time, and a session that only changes a night number sends it to map (rule 8).

## Max size per file (proposed, waits for his yes)

Counted in lines and in size, because this code often puts a lot on one line. The first limit reached counts.

| kind | max | today |
|---|---|---|
| C# code (rules, drawing, screens, tools) | 500 lines or 40 KB | half the files are under 100 lines; about 80 of 780 pass 500 |
| C# tests | 500 lines or 50 KB | 13 of 356 pass it |
| Python tools | 600 lines | 17 of 410 pass it |
| data tables written by hand (content/*.json, the look table) | 40 KB | sounds.json 49 KB, tutorial.json 43 KB |

How the check treats a file:
- A new file may not pass the max.
- A file that is over today is not an exception. Its size today is its ceiling: it may shrink, never grow. Until the jam is sent (1 Dec) growing one only prints a warning, so no urgent fix is refused; from 2 Dec it is refused, as the other health counts are. To add to such a file, first move a topic out of it.
- An exception is a line in ONE list (docs/tools/architecture/big-files.json: the file or folder, the reason, the day he agreed). The check refuses a line with no reason or no day.

Exceptions proposed, for him to agree:

1. **Files written by a tool, never by hand**: content/counters.json and counters-page.json, the built maps and the map design sheets under content/maps/, golden and frozen test files, the copy of the rules inside unity/. No max. The rule for them is another one: each names its maker and nobody edits it by hand.
2. **Blender model scripts** (build_*.py under docs/art/ and unity/Assets/Hollowtide/Art/Models/): one script builds one family of models and Blender runs it as one file. Written once by art, never hot.
3. **content/sounds.json and content/tutorial.json, until the jam is sent**: over the table max, one writer each, read by their file name. They are judged again after 1 Dec.

Nothing else. The big rules and screen files (Sim.cs, World.cs, Tutorial.cs, World.Bosses.cs, HollowtideUI.cs, PlacementTool.cs, Panels.cs, UiTestBoot.cs and the others over the max) get no exception: they are held at today's size and split when a card next works in them, hot ones first.

## Order of the work

1. FTT-411 core: World.Structures.cs, then Content.cs.
2. FTT-412 bots: the two bot test files and the one joining line.
3. FTT-413 world: MakerPass.cs; Looks.json last or not at all.
4. The small files check (shift-audit): the max, the ceilings, the one exception list.
5. The lead: touches of open cards name files, not folders.
