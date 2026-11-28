# The hot files: where cards queue behind each other, and how to split each (FTT-392, 28 Nov 2026)

His answer of 27 Nov on the card: "split". So this is the list and the plan, worst first. Nothing is split by this card; the lead cuts one card per file below, each a no behaviour change commit. The rules for every split are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/design/file-split-scheme.md (topic per file, new work is a new file, no list that every new file must be added to).

## Where the numbers come from

- Waits: the board's wait table (~/Library/Application Support/board/board.db, table waits, kind "file", project hollowtide). One wait is one span of a card held back because another running card already holds a file it needs. The history starts when the board began recording it (27 Nov), so it is about two days.
- Commits: git log since 14 Nov (4103 commits in all) and since 21 Nov, counted per file.
- Sizes: wc on 28 Nov.

## Step 1: the list, with counts

### What the board says (waits, 27 to 28 Nov)

The biggest queue is not a file. It is the folder a card names in its touches line, which holds back every card that wants any file inside it.

| What was held | Waits | Minutes lost | Cards held | Kind |
|---|---|---|---|---|
| unity/Assets/Hollowtide/World/** | 23 | 5379 | 3 | folder |
| tools/headless/** | 43 | 1669 | 7 | folder |
| sim/** | 34 | 1575 | 5 | folder |
| docs/tools/architecture/** | 4 | 948 | 1 | folder |
| sim-tests/** | 15 | 415 | 4 | folder |
| unity/Assets/Hollowtide/Art/** | 9 | 240 | 1 | folder |
| docs/tools/architecture/things.schema.json | 3 | 926 | 1 | one file (3 KB) |
| content/buildings.json | 16 | 548 | 7 | one file (32 KB) |
| content/night_rows.py | 5 | 387 | 1 | one file (22 KB) |
| tools/headless/BotTests.Fight.cs | 10 | 344 | 1 | one file (since split, the file is gone) |
| unity/Assets/Hollowtide/World/Core/BeltRenderer.cs | 4 | 111 | 1 | one file (646 lines) |
| unity/Assets/Hollowtide/World/Feel/MakerPass.cs | 1 | 107 | 1 | one file (920 lines) |

Folders are about 80 percent of the lost minutes (10491 of 13183). Among single files, content/buildings.json is the one that holds back the most different cards (7), and the one the card named first.

### What git says (commits touching the file)

| File | Lines | Commits since 14 Nov | Since 21 Nov | Why it is hot |
|---|---|---|---|---|
| unity/tools/parade.sh | 317 | 130 | 50 | one row per proof scene (147 rows), every new scene adds a row |
| unity/Assets/Hollowtide/World/Game/Parade.cs | 1542 | 361 | 145 | one switch line per proof scene (144) in Run, plus shared helpers; the scenes themselves are already one file each (the earlier FTT-392 commit) |
| content/buildings.json | 169 (32 KB) | 115 | not counted | every building row, every number change |
| sim/Game/Content.cs | 136 | 113 | 39 | already split into Content.*.cs files, hot only for the table of file names |
| Makefile | 709 | 79 | 40 | every target of every area |
| unity/Assets/Hollowtide/UI/Scripts/HollowtideUI.cs | 1338 | 142 | 21 | the screens' main file |
| unity/Assets/Hollowtide/World/Feel/MakerPass.cs | 920 | not counted | 33 | the maker's moving parts, one writer (world) |
| content/night_rows.py | 271 (22 KB) | not counted | 26 | the night rows maker, one writer (map) |
| unity/Assets/Hollowtide/World/Game/WorldGame.cs | 1039 | 87 | 13 | the drawing's start and wiring |
| unity/Assets/Hollowtide/UI/Scripts/UiModel.cs | 945 | not counted | 12 | what the screens read from the game |
| unity/Assets/Hollowtide/World/Core/BeltRenderer.cs | 646 | not counted | 12 | belt drawing |

Already done since the 27 Nov scheme: World.Structures.cs is gone (split by core), Content.cs went from 1209 to 136 lines, the two big bot test files are gone, each of the 144 proof scenes is its own Parade.<Name>.cs.

Files everyone appends to (DESIGN.md 400 commits, CHANGELOG.md 209, flow.d2 and its drawing, the golden files) are not split here: the changelog layout is his own convention, and they are append only, so a collision costs a retry, not a wait.

## Step 2: the split plan per file, worst first

### 0. Folders in touches (the biggest queue, no code)

Rule 7 of the scheme already says "a card's touches name files, not folders". The wait table shows it still happens: three cards were held 5379 minutes by one folder, World/**. This is a lead job, no split of any file: before a card is refined, its touches list the files it will write (a folder only when the card makes that folder). The board's refine command could refuse a touches entry that ends in /** when the folder holds more than, say, 20 files unless the card says why. Cost: nothing in the game. Safe before 1 Dec: yes, today.

### 1. content/buildings.json: one file per building (his answer is split), the first code card

- Shape: content/buildings/<id>.json for each of the 27 rows (arrow_tower, mine, belt, belt_elevator ...), content/buildings/walls.json for the "walls" section (8 wall kinds), and content/buildings/order.json, a plain list of ids. The list is needed because the rules and the menu use the row order today (Catalog.cs says "every row in file order"); a new building is then its own file plus one id in that list, so the list is the one place that needs a line (it is a deliberate exception to rule 4, the same as the order the content tables are read in).
- One door in, never eight repairs: one C# join (where the content tables are read, sim/Game/Content.cs and Bridge/ContentSource.cs, which already hand tables over by name) and one Python join (content/audit.py, content/economy.py and content/check.py each have their own load() today; they become one shared function). The join builds the exact same in memory table as the one file gives today, so the rules, the screens and the drawing see no difference.
- What it costs: 98 files mention buildings.json by name. Most only in messages and comments; the ones that open the file by its path (the three loaders above, tools/price_cut.py, tools/sweep/sweep.py, the Python files under docs/tools/architecture, unity/tools/icon_check.py, the learner and headless programs, the frozen test copy under sim-tests/fixtures/content-freeze, make thing-export and thing-import, the live numbers file content/live.json) each go through the join in the same pass. A check (new count) refuses any code that opens content/buildings.json by path after the split.
- The proof: a hash of the joined table equals the hash of today's file, the safety net's golden files do not change, make sim-test, make sim-on-live-content and the guided games stay green, the same number of tests.
- Held by: core's FTT-450 (content/ is held until it lands). A second hold to check before starting: any open card that edits a row (map's FTT-376 and FTT-382 style number edits), which then send their row to the one session doing the split, as rule 8 says.
- Safe before 1 Dec? Medium. The join design makes the game itself identical and the hash proves it in one run, so it can be done in a day. The risk is the 98 mentions: one reader missed means a tool fails on a missing file, not the game. My pick: do it right after FTT-450, behind the hash proof; if the hash or any golden moves, stop and put it after 1 Dec.

### 2. The proof scene tables: Parade.cs and parade.sh (130 and 361 commits)

- Why they are hot: every new scene adds one line in two shared files, the switch in Parade.Run and one row in parade.sh, so two new scenes always touch the same two files. The scenes themselves already live one per file.
- Shape: a scene registers itself. Each Parade.<Name>.cs carries its own one line header comment with what parade.sh needs today (name, map, mode, view, seconds, the same columns) and an attribute on its method naming the scene; Parade.Run finds the method by that name, and parade.sh builds its table by reading the header lines of every Parade.*.cs (takes_pictures.py and parade.sh already read every Parade*.cs). No line left in Parade.cs or parade.sh for a new scene (rule 4).
- The leftover helpers in Parade.cs (1542 lines: photo helpers, "his game" replay helpers, simulation questions, the sinking measuring code) split by topic into Parade.Photo.cs, Parade.HisGame.cs, Parade.Ask.cs and so on, whole methods moved, nothing renamed.
- The proof: the list of scenes and their columns before and after is the same (147 rows); make compile-light green; one cheap scene (a four second one) runs on a side build.
- What it costs: a side build by shift-audit to prove the reflection lookup works in the app the game ships (the exact app is IL2CPP, which can strip a method nobody calls by name); if that fails, a plain generated list written by one script is the fallback.
- Safe before 1 Dec? Yes for the helper split (pure moves). The self registering part needs one side build to prove; do it only when a build grant is free. Not urgent: nothing else is queued behind it, it costs retries, not waits.

### 3. unity/Assets/Hollowtide/World/Feel/MakerPass.cs (920 lines; the world session's)

The scheme of 27 Nov already cut this one in four more files: MakerPass.Tools.cs (tool motion from the look words), MakerPass.StepWatch.cs (the step watch for proof scenes), MakerPass.Pieces.cs (pieces on their way), MakerPass.Logs.cs (the log halves). Only Ore, Choreo, Gather, Lanes and Rod exist today, so that plan is still to do. One writer, so it frees nobody now; do it when world has a helper session, or the next card that works in it (FTT-367 and FTT-372 style). Safe before 1 Dec: yes, pure moves, make compile-check as the proof.

### 4. unity/Assets/Hollowtide/World/Core/BeltRenderer.cs (646 lines)

The elevator and rider hooks added on 27 and 28 Nov (FTT-384, FTT-410) are the part new cards keep touching. They go to BeltRenderer.Elevator.cs, the rest stays. Small and mechanical. Safe before 1 Dec: yes. One card of world.

### 5. Makefile (709 lines, 40 commits in the last 7 days)

One file per area, joined by include: make/sim.mk, make/unity.mk, make/health.mk, make/bots.mk, make/content.mk, and the Makefile keeps only the includes and the defaults. Every `make <target>` keeps working. Held by: shift-audit, who is editing the stamp lines now (FTT-448): start after that lands. Cost: the pre-commit hook and a few scripts grep the Makefile for target names (to check in the card). Safe before 1 Dec: yes after FTT-448, but low value for the jam, so after the more urgent ones.

## Not split on purpose (held at today's size by the small files check)

- content/night_rows.py (22 KB): one writer, 5 waits all by one card. Nothing to free.
- docs/tools/architecture/things.schema.json: a 3 KB file; the 926 minutes were a card waiting behind a hold on the whole folder docs/tools/architecture/**, so the fix is item 0, not a split.
- HollowtideUI.cs (1338), WorldGame.cs (1039), UiModel.cs (945): held at today's size, split when a card next works in them, by topic (one screen or one panel per file). No queue measured behind them.
- content/enemies.json (26 KB) and content/maps/abbey.json: after buildings.json shows the way, if the jam is sent. Same loader idea; abbey.json is written by its maker, not by hand.

## The order for the lead's cards

1. Touches narrowed to files (lead, now).
2. content/buildings.json to a folder (map writes it, core's FTT-450 first), hash proof, one card.
3. Parade helper split, then the self registering scenes and parade.sh rows (world, with a side build by shift-audit).
4. BeltRenderer.Elevator.cs and the MakerPass cut (world).
5. Makefile includes (shift-audit, after FTT-448).
